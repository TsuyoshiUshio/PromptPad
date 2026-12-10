using System.IO;
using System.Security.Cryptography;
using System.Windows.Media.Imaging;

namespace PromptPad;

public static class Attachments
{
    public const int MaxCount = 20;
    public const long MaxFileBytes = 25L * 1024 * 1024;
    public const long MaxTotalBytes = 100L * 1024 * 1024;
    public const long MaxImagePixels = 50_000_000;
    public const int MaxImageSide = 16_384;

    static readonly string[] ReservedNames =
        ["CON", "PRN", "AUX", "NUL", "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
         "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9",
         "COM\u00B9", "COM\u00B2", "COM\u00B3", "LPT\u00B9", "LPT\u00B2", "LPT\u00B3"];

    /// <summary>Returns a resource key describing why the attachment is rejected, or null when it fits.</summary>
    public static string? CheckLimits(IReadOnlyCollection<AttachmentRef> current, long newSize)
    {
        if (current.Count >= MaxCount) return "ErrTooManyAttachments";
        if (newSize > MaxFileBytes) return "ErrFileTooLarge";
        if (current.Sum(a => a.Size) + newSize > MaxTotalBytes) return "ErrTotalTooLarge";
        return null;
    }

    public static string SafeName(string? raw)
    {
        var name = Path.GetFileName((raw ?? "").Replace('/', '\\'));
        var invalid = Path.GetInvalidFileNameChars();
        name = new string([.. name.Select(c => char.IsControl(c) || invalid.Contains(c) ? '_' : c)]).Trim().TrimEnd('.');
        if (name.Length > 120)
        {
            var ext = Path.GetExtension(name);
            name = ext.Length is > 0 and <= 16 ? name[..(120 - ext.Length)] + ext : name[..120];
        }
        if (name.Length == 0 || name.All(c => c == '.')) return "attachment";
        var stem = name.Split('.')[0].TrimEnd(' ');
        return ReservedNames.Contains(stem, StringComparer.OrdinalIgnoreCase) ? "_" + name : name;
    }

    public static AttachmentRef Create(string id, string name, byte[] bytes) =>
        new(id, SafeName(name), bytes.LongLength,
            Convert.ToHexString(SHA256.HashData(bytes)), IsSupportedImage(bytes));

    /// <summary>Recognizes common image formats from their signature, then reads only the header to bound decoded size.</summary>
    public static bool IsSupportedImage(byte[] bytes)
    {
        if (!HasImageSignature(bytes)) return false;
        try
        {
            using var ms = new MemoryStream(bytes, writable: false);
            var decoder = BitmapDecoder.Create(ms, BitmapCreateOptions.DelayCreation | BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.None);
            if (decoder.Frames.Count == 0) return false;
            var f = decoder.Frames[0];
            return f.PixelWidth > 0 && f.PixelHeight > 0 && f.PixelWidth <= MaxImageSide && f.PixelHeight <= MaxImageSide
                && (long)f.PixelWidth * f.PixelHeight <= MaxImagePixels;
        }
        catch (Exception e) when (e is NotSupportedException or FileFormatException or InvalidOperationException or ArgumentException or OverflowException or IOException or System.Runtime.InteropServices.COMException)
        {
            return false;
        }
    }

    static ReadOnlySpan<byte> PngSignature => [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    static bool HasImageSignature(ReadOnlySpan<byte> b) =>
        b.StartsWith(PngSignature)
        || b.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xD8, 0xFF])                       // JPEG
        || b.StartsWith("GIF8"u8)
        || b.StartsWith("BM"u8)
        || (b.Length >= 12 && b.StartsWith("RIFF"u8) && b[8..12].SequenceEqual("WEBP"u8));

    /// <summary>Checks a clipboard CF_DIB header (BITMAPINFOHEADER or later) against the image limits before anything decodes it.</summary>
    public static bool DibFits(ReadOnlySpan<byte> dib)
    {
        if (dib.Length < 40 || BitConverter.ToInt32(dib) < 40) return false;
        long w = BitConverter.ToInt32(dib[4..]), h = Math.Abs((long)BitConverter.ToInt32(dib[8..]));
        return w > 0 && h > 0 && w <= MaxImageSide && h <= MaxImageSide && w * h <= MaxImagePixels;
    }

    /// <summary>
    /// False for UNC paths, network drives, and symbolic links that lead to either,
    /// so importing never makes the app reach out to another machine.
    /// </summary>
    public static bool IsLocalPath(string path)
    {
        for (var hops = 0; hops < 8; hops++)
        {
            var full = Path.GetFullPath(path);
            if (full.StartsWith(@"\\", StringComparison.Ordinal)) return false;
            if (Path.GetPathRoot(full) is not { Length: > 0 } root || new DriveInfo(root).DriveType is DriveType.Network or DriveType.NoRootDirectory) return false;
            if (new FileInfo(full).LinkTarget is not { } target) return true;
            path = Path.Combine(Path.GetDirectoryName(full) ?? root, target);
        }
        return false;
    }

    /// <summary>Decodes a small frozen thumbnail. Call only for attachments that passed <see cref="IsSupportedImage"/>.</summary>
    public static BitmapSource? Thumbnail(byte[] bytes, int height)
    {
        try
        {
            var img = new BitmapImage();
            img.BeginInit();
            img.CacheOption = BitmapCacheOption.OnLoad;
            img.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
            img.DecodePixelHeight = height;
            img.StreamSource = new MemoryStream(bytes, writable: false);
            img.EndInit();
            img.Freeze();
            return img;
        }
        catch (Exception e) when (e is NotSupportedException or FileFormatException or InvalidOperationException or ArgumentException or IOException or System.Runtime.InteropServices.COMException)
        {
            return null;
        }
    }

    public static BitmapSource Decode(byte[] bytes)
    {
        var frame = BitmapDecoder.Create(new MemoryStream(bytes, writable: false), BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.OnLoad).Frames[0];
        frame.Freeze();
        return frame;
    }

    public static byte[] EncodePng(BitmapSource image)
    {
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(image));
        using var ms = new MemoryStream();
        encoder.Save(ms);
        return ms.ToArray();
    }

    public static bool IsPng(byte[] bytes) => bytes.AsSpan().StartsWith(PngSignature);

    public static string FormatSize(long bytes) => bytes switch
    {
        < 1024 => $"{bytes} B",
        < 1024 * 1024 => $"{bytes / 1024.0:0.#} KB",
        _ => $"{bytes / (1024.0 * 1024):0.#} MB",
    };
}
