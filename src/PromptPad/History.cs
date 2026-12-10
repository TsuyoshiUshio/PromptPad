using System.Security.Cryptography;
using System.Text;

namespace PromptPad;

/// <summary>History rules. The list is newest-first.</summary>
public static class History
{
    public static string Fingerprint(string text, IEnumerable<AttachmentRef> attachments)
    {
        var sb = new StringBuilder(text).Append('\0');
        foreach (var a in attachments) sb.Append(a.Sha256).Append('|').Append(a.Name).Append('\0');
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(sb.ToString())));
    }

    public static void Add(List<HistoryEntry> history, Draft draft, DateTimeOffset now)
    {
        if (draft.IsEmpty) return;
        var fingerprint = Fingerprint(draft.Text, draft.Attachments);
        history.RemoveAll(e => Fingerprint(e.Text, e.Attachments) == fingerprint);
        history.Insert(0, new HistoryEntry(now, draft.Text, draft.Attachments));
    }

    public static IEnumerable<HistoryEntry> Search(IEnumerable<HistoryEntry> history, string query) =>
        string.IsNullOrWhiteSpace(query)
            ? history
            : history.Where(e => e.Text.Contains(query.Trim(), StringComparison.OrdinalIgnoreCase));

    public static string Title(string text)
    {
        foreach (var line in text.AsSpan().EnumerateLines())
        {
            var t = line.Trim();
            if (!t.IsEmpty) return t.Length > 80 ? string.Concat(t[..80], "…") : t.ToString();
        }
        return "";
    }

    public static int RemoveExpired(List<HistoryEntry> history, TimeSpan retention, DateTimeOffset now) =>
        history.RemoveAll(e => now - e.Created > retention);

    static HashSet<string> ReferencedBlobs(Draft draft, IEnumerable<HistoryEntry> history, IEnumerable<string> pending) =>
        [.. draft.Attachments.Select(a => a.Id), .. history.SelectMany(e => e.Attachments).Select(a => a.Id), .. pending];

    /// <summary>
    /// Expires old entries, then drops the oldest entries until the store fits the quota.
    /// The draft is never touched. Temporary exports count toward the quota but never evict history,
    /// because they expire on their own. Returns false when the store still exceeds the quota.
    /// </summary>
    public static bool EnforceLimits(AppStore store, List<HistoryEntry> history, Draft draft, IEnumerable<string> pending,
        TimeSpan retention, long quotaBytes, DateTimeOffset now, bool collectBlobs = true)
    {
        var pendingIds = pending.ToList();
        void Commit()
        {
            store.SaveHistory(history);
            if (collectBlobs) store.DeleteUnreferencedBlobs(ReferencedBlobs(draft, history, pendingIds));
        }
        RemoveExpired(history, retention, now);
        Commit();
        while (collectBlobs && store.UsageBytes(includeExports: false) > quotaBytes && history.Count > 0)
        {
            history.RemoveAt(history.Count - 1);
            Commit();
        }
        return store.UsageBytes() <= quotaBytes;
    }
}
