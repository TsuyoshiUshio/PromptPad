namespace PromptPad.Tests;

public class AttachmentTests
{
    static AttachmentRef Sized(long size) => new(Guid.NewGuid().ToString("N"), "f", size, "00", false);

    [Theory]
    [InlineData("..\\..\\Windows\\evil.exe", "evil.exe")]
    [InlineData("../../etc/passwd", "passwd")]
    [InlineData("C:\\Users\\me\\スクリーンショット 2026.png", "スクリーンショット 2026.png")]
    [InlineData("CON.txt", "_CON.txt")]
    [InlineData("nul", "_nul")]
    [InlineData("NUL.tar.gz", "_NUL.tar.gz")]
    [InlineData("com\u00B9.log", "_com\u00B9.log")]
    [InlineData("CON .txt", "_CON .txt")]
    [InlineData("a\u0001b?.txt", "a_b_.txt")]
    [InlineData("trailing...", "trailing")]
    [InlineData("..", "attachment")]
    [InlineData("", "attachment")]
    [InlineData(null, "attachment")]
    public void SafeName_cannot_escape_a_directory_or_name_a_device(string? raw, string expected) =>
        Assert.Equal(expected, Attachments.SafeName(raw));

    [Fact]
    public void SafeName_caps_length_and_keeps_the_extension()
    {
        var name = Attachments.SafeName(new string('長', 300) + ".png");
        Assert.Equal(120, name.Length);
        Assert.EndsWith(".png", name);
    }

    [Fact]
    public void Limits_reject_count_size_and_total()
    {
        Assert.Null(Attachments.CheckLimits([], 1));
        Assert.Equal("ErrTooManyAttachments", Attachments.CheckLimits([.. Enumerable.Range(0, Attachments.MaxCount).Select(_ => Sized(1))], 1));
        Assert.Equal("ErrFileTooLarge", Attachments.CheckLimits([], Attachments.MaxFileBytes + 1));
        Assert.Equal("ErrTotalTooLarge", Attachments.CheckLimits([Sized(Attachments.MaxTotalBytes - 10)], 11));
    }

    [Fact]
    public void Real_png_is_an_image()
    {
        var png = Images.Png();
        Sta.Run(() =>
        {
            Assert.True(Attachments.IsSupportedImage(png));
            Assert.NotNull(Attachments.Thumbnail(png, 32));
        });
    }

    [Fact]
    public void Header_claiming_huge_dimensions_is_rejected_without_decoding()
    {
        var bomb = Images.PngHeaderOnly(60_000, 60_000);
        var before = GC.GetTotalAllocatedBytes();
        Sta.Run(() => Assert.False(Attachments.IsSupportedImage(bomb)));
        Assert.True(GC.GetTotalAllocatedBytes() - before < 50_000_000);
    }

    [Theory]
    [InlineData(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3 })]
    [InlineData(new byte[] { 0xFF, 0xD8, 0xFF, 0, 0, 0 })]
    [InlineData(new byte[] { (byte)'M', (byte)'Z', 0x90, 0 })]
    [InlineData(new byte[] { })]
    public void Malformed_or_non_image_bytes_are_opaque_files(byte[] bytes) =>
        Sta.Run(() =>
        {
            Assert.False(Attachments.IsSupportedImage(bytes));
            Assert.False(Attachments.Create(Guid.NewGuid().ToString("N"), "x.png", bytes).IsImage);
        });

    [Fact]
    public void Exports_use_safe_unique_names_inside_the_export_root()
    {
        using var dir = new TempDir();
        var exports = new TempExports(dir.Path);

        var paths = exports.Export([("..\\a.txt", [1]), ("a.txt", [2]), ("A.TXT", [3])]);

        Assert.Equal(["a.txt", "a (2).txt", "A (3).TXT"], paths.Select(Path.GetFileName));
        Assert.All(paths, p => Assert.StartsWith(dir.Path + Path.DirectorySeparatorChar, Path.GetFullPath(p)));
        Assert.Equal([2], File.ReadAllBytes(paths[1]));
    }

    [Fact]
    public void Sweep_removes_only_expired_exports_and_DeleteAll_removes_everything()
    {
        using var dir = new TempDir();
        var exports = new TempExports(dir.Path);
        var old = exports.Export([("old.txt", [1])])[0];
        Directory.SetCreationTimeUtc(Path.GetDirectoryName(old)!, DateTime.UtcNow.AddHours(-1));
        var fresh = exports.Export([("fresh.txt", [1])])[0];

        Assert.False(File.Exists(old));
        Assert.True(File.Exists(fresh));
        exports.DeleteAll();
        Assert.False(exports.Any());
    }

    [Fact]
    public void Export_keeps_only_the_previous_export_so_a_pending_paste_survives()
    {
        using var dir = new TempDir();
        var exports = new TempExports(dir.Path);
        var first = exports.Export([("1.txt", [1])])[0];
        var second = exports.Export([("2.txt", [2])])[0];
        Directory.SetCreationTimeUtc(Path.GetDirectoryName(first)!, DateTime.UtcNow.AddMinutes(1));
        var third = exports.Export([("3.txt", [3])])[0];

        Assert.False(File.Exists(first));
        Assert.True(File.Exists(second));
        Assert.True(File.Exists(third));
    }

    [Fact]
    public void DeleteAll_spares_the_export_still_on_the_clipboard()
    {
        using var dir = new TempDir();
        var exports = new TempExports(dir.Path);
        var older = exports.Export([("a.txt", [1])])[0];
        var onClipboard = exports.Export([("b.txt", [2])]);

        exports.DeleteAll(keep: exports.Owning(onClipboard));

        Assert.False(File.Exists(older));
        Assert.True(File.Exists(onClipboard[0]));
        Assert.Null(exports.Owning([@"C:\Windows\notepad.exe"]));
    }

    [Theory]
    [InlineData(1920, 1080, true)]
    [InlineData(1920, -1080, true)]
    [InlineData(20_000, 10, false)]
    [InlineData(10_000, 10_000, false)]
    [InlineData(0, 10, false)]
    public void DibFits_checks_the_header_before_any_decode(int width, int height, bool fits)
    {
        var header = new byte[40];
        BitConverter.GetBytes(40).CopyTo(header, 0);
        BitConverter.GetBytes(width).CopyTo(header, 4);
        BitConverter.GetBytes(height).CopyTo(header, 8);
        Assert.Equal(fits, Attachments.DibFits(header));
        Assert.False(Attachments.DibFits(header.AsSpan(0, 39)));
    }

    [Fact]
    public void Network_paths_are_not_local()
    {
        using var dir = new TempDir();
        var file = Path.Combine(dir.Path, "a.txt");
        File.WriteAllText(file, "x");
        Assert.True(Attachments.IsLocalPath(file));
        Assert.False(Attachments.IsLocalPath(@"\\server\share\a.txt"));
        Assert.False(Attachments.IsLocalPath(@"\\?\UNC\server\share\a.txt"));
    }
}
