using System.Collections;
using System.Globalization;
using System.Resources;
using System.Windows;
using System.Windows.Input;

namespace PromptPad.Tests;

public class SettingsAndLocalizationTests
{
    [Theory]
    [InlineData("Ctrl+Alt+P", ModifierKeys.Control | ModifierKeys.Alt, Key.P)]
    [InlineData("win+shift+F12", ModifierKeys.Windows | ModifierKeys.Shift, Key.F12)]
    public void Shortcut_round_trips(string text, ModifierKeys mods, Key key)
    {
        Assert.True(Shortcut.TryParse(text, out var m, out var k));
        Assert.Equal((mods, key), (m, k));
        Assert.True(Shortcut.TryParse(Shortcut.Format(m, k), out var m2, out var k2));
        Assert.Equal((mods, key), (m2, k2));
    }

    [Theory]
    [InlineData("P")]
    [InlineData("Shift+P")]
    [InlineData("Ctrl+LeftCtrl")]
    [InlineData("Hyper+P")]
    [InlineData("Ctrl+NotAKey")]
    [InlineData(null)]
    public void Invalid_shortcuts_are_rejected(string? text) => Assert.False(Shortcut.TryParse(text, out _, out _));

    [Fact]
    public void Out_of_range_settings_are_clamped_to_safe_values()
    {
        var s = new AppSettings("garbage", -5, 1, "fr").Normalize();
        Assert.Equal(new AppSettings(AppSettings.DefaultHotkey, 1, 200, ""), s);
    }

    [Fact]
    public void Corrupt_or_missing_settings_file_yields_defaults()
    {
        using var dir = new TempDir();
        var path = Path.Combine(dir.Path, "settings.json");
        Assert.Equal(new AppSettings(), AppSettings.Load(path));
        File.WriteAllText(path, "{ not json");
        Assert.Equal(new AppSettings(), AppSettings.Load(path));
        new AppSettings(Language: "ja", RetentionDays: 7).Save(path);
        Assert.Equal(new AppSettings(Language: "ja", RetentionDays: 7), AppSettings.Load(path));
    }

    static Dictionary<string, string> ResourceSet(CultureInfo culture)
    {
        var rm = new ResourceManager("PromptPad.Strings", typeof(Loc).Assembly);
        var set = rm.GetResourceSet(culture, createIfNotExists: true, tryParents: false)!;
        return set.Cast<DictionaryEntry>().ToDictionary(e => (string)e.Key, e => (string)e.Value!);
    }

    [Fact]
    public void Every_english_string_has_a_japanese_translation_with_matching_placeholders()
    {
        var en = ResourceSet(CultureInfo.InvariantCulture);
        var ja = ResourceSet(CultureInfo.GetCultureInfo("ja"));
        Assert.NotEmpty(en);
        Assert.Empty(en.Keys.Except(ja.Keys));
        Assert.Empty(ja.Keys.Except(en.Keys));
        foreach (var (key, value) in en)
        {
            Assert.False(string.IsNullOrWhiteSpace(ja[key]), key);
            var holes = System.Text.RegularExpressions.Regex.Matches(value, @"\{\d+").Select(m => m.Value).Order();
            var jaHoles = System.Text.RegularExpressions.Regex.Matches(ja[key], @"\{\d+").Select(m => m.Value).Order();
            Assert.True(holes.SequenceEqual(jaHoles), key);
        }
    }

    [Fact]
    public void Unsupported_language_falls_back_to_english()
    {
        var en = ResourceSet(CultureInfo.InvariantCulture);
        Assert.Equal(en["Copy"], Loc.Get("Copy", CultureInfo.GetCultureInfo("fr-FR")));
        Assert.Equal(ResourceSet(CultureInfo.GetCultureInfo("ja"))["Copy"], Loc.Get("Copy", CultureInfo.GetCultureInfo("ja-JP")));
        Assert.NotEqual(en["Copy"], Loc.Get("Copy", CultureInfo.GetCultureInfo("ja-JP")));
    }
}

public class WindowsIntegrationTests
{
    static void AssertPrivate(System.Windows.IDataObject data)
    {
        foreach (var f in Transfer.PrivacyFormats) Assert.Contains(f, data.GetFormats());
    }

    [Fact]
    public void Japanese_text_and_image_round_trip_through_the_clipboard_with_privacy_formats()
    {
        var png = Images.Png(10, 7);
        Sta.Run(() =>
        {
            const string text = "一行目\r\n二行目 🍣 ｶﾞ";
            Transfer.SetClipboard(Transfer.TextAndImage(text, png));
            var data = Clipboard.GetDataObject()!;
            Assert.Equal(text, Clipboard.GetText());
            Assert.Equal(10, Clipboard.GetImage()!.PixelWidth);
            Assert.Contains("PNG", data.GetFormats());
            AssertPrivate(data);
        });
    }

    [Fact]
    public void Multiple_files_round_trip_through_the_clipboard_with_privacy_formats()
    {
        using var dir = new TempDir();
        var paths = new TempExports(dir.Path).Export([("仕様書.md", [1]), ("shot.png", [2])]);
        Sta.Run(() =>
        {
            Transfer.SetClipboard(Transfer.Files(paths));
            Assert.Equal(paths, Clipboard.GetFileDropList().Cast<string>());
            AssertPrivate(Clipboard.GetDataObject()!);
        });
    }

    [Fact]
    public void Second_instance_is_refused_and_activates_the_first()
    {
        var name = "PromptPadTest." + Guid.NewGuid().ToString("N");
        using var activated = new ManualResetEventSlim();
        using var first = SingleInstance.TryAcquire(activated.Set, out _, name);
        Assert.NotNull(first);

        Assert.Null(SingleInstance.TryAcquire(() => { }, out var otherSession, name));
        Assert.False(otherSession);
        Assert.True(activated.Wait(TimeSpan.FromSeconds(5)));
    }

    [Fact]
    public void Global_hotkey_registration_reports_conflicts()
    {
        Sta.Run(() =>
        {
            var a = new System.Windows.Interop.HwndSource(new System.Windows.Interop.HwndSourceParameters("a"));
            var b = new System.Windows.Interop.HwndSource(new System.Windows.Interop.HwndSourceParameters("b"));
            const string rare = "Ctrl+Alt+Shift+F24";
            try
            {
                Assert.True(NativeHotkey.Register(a.Handle, 1, rare));
                Assert.False(NativeHotkey.Register(b.Handle, 1, rare));
                Assert.False(NativeHotkey.Register(b.Handle, 2, "not a shortcut"));
            }
            finally
            {
                NativeHotkey.Unregister(a.Handle, 1);
                a.Dispose();
                b.Dispose();
            }
        });
    }
}
