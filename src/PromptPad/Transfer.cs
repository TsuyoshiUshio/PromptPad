using System.IO;
using System.Runtime.InteropServices;
using System.Windows;

namespace PromptPad;

/// <summary>Builds outgoing clipboard / drag payloads. See docs/SPIKE.md for why text and file lists are never combined.</summary>
public static class Transfer
{
    // https://learn.microsoft.com/windows/win32/dataxchg/clipboard-formats#cloud-clipboard-and-clipboard-history-formats
    public static readonly string[] PrivacyFormats =
        ["ExcludeClipboardContentFromMonitorProcessing", "CanIncludeInClipboardHistory", "CanUploadToCloudClipboard"];

    public static void AddPrivacyFormats(IDataObject data)
    {
        foreach (var format in PrivacyFormats) data.SetData(format, new MemoryStream(new byte[4]));
    }

    /// <summary>Unicode text plus, optionally, one image as PNG and DIB. Chromium-based targets accept both in a single paste.</summary>
    public static DataObject TextAndImage(string text, byte[]? imageBytes)
    {
        var data = new DataObject();
        if (text.Length > 0) data.SetData(DataFormats.UnicodeText, text);
        if (imageBytes is not null)
        {
            var image = Attachments.Decode(imageBytes);
            data.SetImage(image);
            data.SetData("PNG", new MemoryStream(Attachments.IsPng(imageBytes) ? imageBytes : Attachments.EncodePng(image)));
        }
        AddPrivacyFormats(data);
        return data;
    }

    public static DataObject Files(IReadOnlyList<string> paths)
    {
        var data = new DataObject();
        data.SetFileDropList([.. paths]);
        AddPrivacyFormats(data);
        return data;
    }

    /// <summary>Places data on the clipboard, retrying briefly while another process holds it open.</summary>
    public static void SetClipboard(DataObject data)
    {
        const int attempts = 6;
        for (var i = 1; ; i++)
        {
            try
            {
                Clipboard.SetDataObject(data, copy: true);
                return;
            }
            catch (ExternalException) when (i < attempts)
            {
                Thread.Sleep(25 * i);
            }
        }
    }
}

/// <summary>
/// Plaintext copies of attachments for file-based clipboard and drag-and-drop transfers.
/// Each export lives in exports/{guid}/. A new export deletes every earlier one except the previous export,
/// and exports are swept after <see cref="MaxAge"/> and on exit unless the clipboard still holds them.
/// </summary>
public sealed class TempExports(string root)
{
    public static readonly TimeSpan MaxAge = TimeSpan.FromMinutes(30);

    string? _previous;

    public IReadOnlyList<string> Export(IEnumerable<(string Name, byte[] Bytes)> files)
    {
        Sweep(MaxAge);
        if (Directory.Exists(root))
        {
            var dirs = Directory.EnumerateDirectories(root).Select(Path.GetFullPath).ToList();
            _previous ??= dirs.OrderByDescending(Directory.GetCreationTimeUtc).FirstOrDefault();
            foreach (var old in dirs.Where(d => !string.Equals(d, _previous, StringComparison.OrdinalIgnoreCase)))
                TryDeleteDir(old);
        }
        var dir = Path.GetFullPath(Path.Combine(root, Guid.NewGuid().ToString("N")));
        Directory.CreateDirectory(dir);
        var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var paths = new List<string>();
        try
        {
            foreach (var (name, bytes) in files)
            {
                var safe = UniqueName(Attachments.SafeName(name), used);
                var path = Path.Combine(dir, safe);
                using (var fs = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    fs.Write(bytes);
                paths.Add(path);
            }
        }
        catch
        {
            TryDeleteDir(dir);
            throw;
        }
        _previous = dir;
        return paths;
    }

    public bool Any() => Directory.Exists(root) && Directory.EnumerateDirectories(root).Any();

    /// <summary>The export folder that contains any of <paramref name="paths"/>, or null.</summary>
    public string? Owning(IEnumerable<string> paths)
    {
        var prefix = Path.GetFullPath(root) + Path.DirectorySeparatorChar;
        return paths.Select(Path.GetFullPath).Where(p => p.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            .Select(Path.GetDirectoryName).FirstOrDefault();
    }

    public void Sweep(TimeSpan maxAge, string? keep = null)
    {
        if (!Directory.Exists(root)) return;
        foreach (var dir in Directory.EnumerateDirectories(root))
        {
            if (!string.Equals(Path.GetFullPath(dir), keep, StringComparison.OrdinalIgnoreCase) && DateTime.UtcNow - Directory.GetCreationTimeUtc(dir) >= maxAge)
                TryDeleteDir(dir);
        }
    }

    public void DeleteAll(string? keep = null) => Sweep(TimeSpan.Zero, keep);

    static string UniqueName(string name, HashSet<string> used)
    {
        var candidate = name;
        for (var n = 2; !used.Add(candidate); n++)
            candidate = $"{Path.GetFileNameWithoutExtension(name)} ({n}){Path.GetExtension(name)}";
        return candidate;
    }

    static void TryDeleteDir(string dir)
    {
        try
        {
            if (File.GetAttributes(dir).HasFlag(FileAttributes.ReparsePoint)) Directory.Delete(dir);
            else Directory.Delete(dir, recursive: true);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}
