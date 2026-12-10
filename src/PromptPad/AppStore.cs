using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace PromptPad;

public sealed class AppStore
{
    static readonly byte[] Entropy = "PromptPad.v1"u8.ToArray();
    readonly Lock _gate = new();

    public string Root { get; }
    public string BlobDir { get; }
    public string ExportDir { get; }
    public string SettingsPath => Path.Combine(Root, "settings.json");
    string DraftPath => Path.Combine(Root, "draft.dat");
    string HistoryPath => Path.Combine(Root, "history.dat");

    public static string DefaultRoot
    {
        get
        {
            var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            return PackageIdentity.FamilyName is { } family
                ? Path.Combine(local, "Packages", family, "LocalCache", "PromptPad")
                : Path.Combine(local, "PromptPad");
        }
    }

    public AppStore(string root)
    {
        Root = Path.GetFullPath(root);
        BlobDir = Path.Combine(Root, "blobs");
        ExportDir = Path.Combine(Root, "exports");
        foreach (var dir in new[] { Root, BlobDir, ExportDir })
        {
            Directory.CreateDirectory(dir);
            RejectReparsePoint(dir);
        }
        foreach (var tmp in Directory.EnumerateFiles(Root, "*.tmp").Concat(Directory.EnumerateFiles(BlobDir, "*.tmp")))
            TryDelete(tmp);
    }

    public static byte[] Protect(byte[] plain) => ProtectedData.Protect(plain, Entropy, DataProtectionScope.CurrentUser);
    public static byte[] Unprotect(byte[] cipher) => ProtectedData.Unprotect(cipher, Entropy, DataProtectionScope.CurrentUser);

    /// <summary>Returns the stored draft. A file that cannot be decrypted or parsed is quarantined and reported via <paramref name="corrupted"/>.</summary>
    public Draft LoadDraft(out bool corrupted) => Load(DraftPath, Json.Default.Draft, out corrupted) ?? Draft.Empty;

    public void SaveDraft(Draft draft) => Save(DraftPath, draft, Json.Default.Draft);

    public List<HistoryEntry> LoadHistory(out bool corrupted) => Load(HistoryPath, Json.Default.ListHistoryEntry, out corrupted) ?? [];

    public void SaveHistory(List<HistoryEntry> history) => Save(HistoryPath, history, Json.Default.ListHistoryEntry);

    public void WriteBlob(string id, byte[] plain)
    {
        lock (_gate) WriteAtomic(BlobPath(id), Protect(plain));
    }

    public byte[]? ReadBlob(string id)
    {
        var path = BlobPath(id);
        lock (_gate)
        {
            if (!File.Exists(path)) return null;
            RejectReparsePoint(path);
            try { return Unprotect(File.ReadAllBytes(path)); }
            catch (CryptographicException) { return null; }
        }
    }

    /// <summary>Deletes every blob whose id is not in <paramref name="referenced"/>. Blobs may be shared by the draft and several history entries.</summary>
    public void DeleteUnreferencedBlobs(IReadOnlySet<string> referenced)
    {
        lock (_gate)
        {
            foreach (var file in Directory.EnumerateFiles(BlobDir, "*.dat"))
            {
                if (!referenced.Contains(Path.GetFileNameWithoutExtension(file)))
                    TryDelete(file);
            }
        }
    }

    public long UsageBytes(bool includeExports = true)
    {
        lock (_gate)
            return new DirectoryInfo(Root).EnumerateFiles("*", SearchOption.AllDirectories)
                .Where(f => includeExports || !f.FullName.StartsWith(ExportDir + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                .Sum(f => f.Length);
    }

    internal string BlobPath(string id)
    {
        if (!Guid.TryParseExact(id, "N", out _))
            throw new IOException("Invalid blob id.");
        var path = Path.GetFullPath(Path.Combine(BlobDir, id + ".dat"));
        if (!path.StartsWith(BlobDir + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new IOException("Blob path escapes the store.");
        return path;
    }

    T? Load<T>(string path, JsonTypeInfo<T> type, out bool corrupted) where T : class
    {
        corrupted = false;
        lock (_gate)
        {
            if (!File.Exists(path)) return null;
            RejectReparsePoint(path);
            try
            {
                return JsonSerializer.Deserialize(Unprotect(File.ReadAllBytes(path)), type)
                    ?? throw new JsonException("Empty document.");
            }
            catch (Exception e) when (e is CryptographicException or JsonException or NotSupportedException)
            {
                corrupted = true;
                File.Move(path, $"{path}.corrupt-{DateTime.UtcNow:yyyyMMddHHmmss}", overwrite: true);
                return null;
            }
        }
    }

    void Save<T>(string path, T value, JsonTypeInfo<T> type)
    {
        var bytes = Protect(JsonSerializer.SerializeToUtf8Bytes(value, type));
        lock (_gate) WriteAtomic(path, bytes);
    }

    /// <summary>Write-to-temp, flush to disk, then rename over the target, so readers see either the old or the new file.</summary>
    internal static void WriteAtomic(string path, byte[] bytes)
    {
        if (File.Exists(path)) RejectReparsePoint(path);
        var tmp = $"{path}.{Guid.NewGuid():N}.tmp";
        try
        {
            using (var fs = new FileStream(tmp, FileMode.CreateNew, FileAccess.Write, FileShare.None, 4096, FileOptions.WriteThrough))
            {
                fs.Write(bytes);
                fs.Flush(flushToDisk: true);
            }
            File.Move(tmp, path, overwrite: true);
        }
        catch
        {
            TryDelete(tmp);
            throw;
        }
    }

    internal static void RejectReparsePoint(string path)
    {
        if (File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint))
            throw new IOException($"Refusing to use reparse point: {path}");
    }

    internal static void TryDelete(string path)
    {
        try { File.Delete(path); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }
}
