namespace PromptPad.Tests;

public class HistoryTests
{
    static readonly DateTimeOffset Now = new(2026, 12, 9, 12, 0, 0, TimeSpan.Zero);

    static AttachmentRef Ref(string sha, string name = "a.png") => new(Guid.NewGuid().ToString("N"), name, 10, sha, true);

    [Fact]
    public void Copying_an_unchanged_prompt_moves_it_to_the_top_instead_of_duplicating()
    {
        var history = new List<HistoryEntry>();
        var img = Ref("AA");
        History.Add(history, new Draft("first", [img]), Now);
        History.Add(history, new Draft("second", []), Now.AddMinutes(1));
        History.Add(history, new Draft("first", [img with { Id = Guid.NewGuid().ToString("N") }]), Now.AddMinutes(2));

        Assert.Equal(["first", "second"], history.Select(h => h.Text));
        Assert.Equal(Now.AddMinutes(2), history[0].Created);
    }

    [Fact]
    public void Different_attachments_make_a_different_entry()
    {
        var history = new List<HistoryEntry>();
        History.Add(history, new Draft("same", [Ref("AA")]), Now);
        History.Add(history, new Draft("same", [Ref("BB")]), Now);
        Assert.Equal(2, history.Count);
    }

    [Fact]
    public void Empty_drafts_are_not_recorded()
    {
        var history = new List<HistoryEntry>();
        History.Add(history, Draft.Empty, Now);
        Assert.Empty(history);
    }

    [Fact]
    public void Search_matches_japanese_anywhere_in_the_body()
    {
        var history = new List<HistoryEntry>();
        History.Add(history, new Draft("タイトル行\n本文に認証トークンの話", []), Now);
        History.Add(history, new Draft("Fix the Login bug", []), Now);

        Assert.Single(History.Search(history, "認証トークン"));
        Assert.Single(History.Search(history, "login"));
        Assert.Equal(2, History.Search(history, "  ").Count());
        Assert.Empty(History.Search(history, "存在しない"));
    }

    [Theory]
    [InlineData("\n\n  最初の行  \n二行目", "最初の行")]
    [InlineData("", "")]
    public void Title_is_the_first_non_empty_line(string text, string title) =>
        Assert.Equal(title, History.Title(text));

    [Fact]
    public void Expired_entries_are_removed()
    {
        var history = new List<HistoryEntry>();
        History.Add(history, new Draft("old", []), Now.AddDays(-31));
        History.Add(history, new Draft("new", []), Now.AddDays(-1));
        History.RemoveExpired(history, TimeSpan.FromDays(30), Now);
        Assert.Equal("new", Assert.Single(history).Text);
    }

    [Fact]
    public void Quota_drops_oldest_history_but_never_the_draft()
    {
        using var dir = new TempDir();
        var store = new AppStore(dir.Path);
        AttachmentRef Blob(int size)
        {
            var bytes = new byte[size];
            Random.Shared.NextBytes(bytes);
            var r = Attachments.Create(Guid.NewGuid().ToString("N"), "f.bin", bytes);
            store.WriteBlob(r.Id, bytes);
            return r;
        }
        var history = new List<HistoryEntry>();
        var oldest = Blob(200_000);
        History.Add(history, new Draft("oldest", [oldest]), Now.AddHours(-2));
        History.Add(history, new Draft("newer", [Blob(200_000)]), Now.AddHours(-1));
        var draftBlob = Blob(200_000);
        var draft = new Draft("draft", [draftBlob]);

        var fits = History.EnforceLimits(store, history, draft, [], TimeSpan.FromDays(30), 500_000, Now);

        Assert.True(fits);
        Assert.Equal("newer", Assert.Single(history).Text);
        Assert.Null(store.ReadBlob(oldest.Id));
        Assert.NotNull(store.ReadBlob(draftBlob.Id));
    }

    [Fact]
    public void Quota_smaller_than_the_draft_reports_failure_and_keeps_the_draft()
    {
        using var dir = new TempDir();
        var store = new AppStore(dir.Path);
        var bytes = new byte[100_000];
        var r = Attachments.Create(Guid.NewGuid().ToString("N"), "big.bin", bytes);
        store.WriteBlob(r.Id, bytes);
        var history = new List<HistoryEntry>();
        History.Add(history, new Draft("h", []), Now);

        var fits = History.EnforceLimits(store, history, new Draft("d", [r]), [], TimeSpan.FromDays(30), 1_000, Now);

        Assert.False(fits);
        Assert.Empty(history);
        Assert.NotNull(store.ReadBlob(r.Id));
    }

    [Fact]
    public void Blobs_shared_by_history_and_pending_imports_survive_cleanup()
    {
        using var dir = new TempDir();
        var store = new AppStore(dir.Path);
        var shared = Attachments.Create(Guid.NewGuid().ToString("N"), "s.png", [1]);
        store.WriteBlob(shared.Id, [1]);
        var pending = Guid.NewGuid().ToString("N");
        store.WriteBlob(pending, [2]);
        var history = new List<HistoryEntry>();
        History.Add(history, new Draft("x", [shared]), Now);

        History.EnforceLimits(store, history, Draft.Empty, [pending], TimeSpan.FromDays(30), long.MaxValue, Now);

        Assert.NotNull(store.ReadBlob(shared.Id));
        Assert.NotNull(store.ReadBlob(pending));
        Assert.Equal(history.Count, new AppStore(dir.Path).LoadHistory(out _).Count);
    }

    [Fact]
    public void Temporary_exports_never_evict_history()
    {
        using var dir = new TempDir();
        var store = new AppStore(dir.Path);
        new TempExports(store.ExportDir).Export([("big.bin", new byte[300_000])]);
        var history = new List<HistoryEntry>();
        History.Add(history, new Draft("keep me", []), Now);

        History.EnforceLimits(store, history, Draft.Empty, [], TimeSpan.FromDays(30), 100_000, Now);

        Assert.Single(history);
    }

    [Fact]
    public void Blob_collection_can_be_disabled_after_a_corrupt_load()
    {
        using var dir = new TempDir();
        var store = new AppStore(dir.Path);
        var orphan = Guid.NewGuid().ToString("N");
        store.WriteBlob(orphan, [1]);

        History.EnforceLimits(store, [], Draft.Empty, [], TimeSpan.FromDays(30), long.MaxValue, Now, collectBlobs: false);

        Assert.NotNull(store.ReadBlob(orphan));
    }
}
