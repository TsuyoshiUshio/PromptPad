using System.IO;
using System.Text.Json;
using System.Windows.Input;

namespace PromptPad;

public sealed record AppSettings(string Hotkey = AppSettings.DefaultHotkey, int RetentionDays = 30, int StorageLimitMB = 500, string Language = "")
{
    public const string DefaultHotkey = "Ctrl+Alt+P";
    public static readonly string[] Languages = ["", "en", "ja"];

    public AppSettings Normalize() => this with
    {
        Hotkey = Shortcut.TryParse(Hotkey, out _, out _) ? Hotkey : DefaultHotkey,
        RetentionDays = Math.Clamp(RetentionDays, 1, 365),
        StorageLimitMB = Math.Clamp(StorageLimitMB, 200, 20_000),
        Language = Languages.Contains(Language) ? Language : "",
    };

    public static AppSettings Load(string path)
    {
        try
        {
            if (File.Exists(path))
                return (JsonSerializer.Deserialize(File.ReadAllBytes(path), Json.Default.AppSettings) ?? new()).Normalize();
        }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException) { }
        return new AppSettings();
    }

    public void Save(string path) => AppStore.WriteAtomic(path, JsonSerializer.SerializeToUtf8Bytes(this, Json.Default.AppSettings));
}

public static class Shortcut
{
    public static bool TryParse(string? text, out ModifierKeys modifiers, out Key key)
    {
        modifiers = ModifierKeys.None;
        key = Key.None;
        var parts = (text ?? "").Split('+', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 2) return false;
        foreach (var p in parts[..^1])
        {
            switch (p.ToLowerInvariant())
            {
                case "ctrl": modifiers |= ModifierKeys.Control; break;
                case "alt": modifiers |= ModifierKeys.Alt; break;
                case "shift": modifiers |= ModifierKeys.Shift; break;
                case "win": modifiers |= ModifierKeys.Windows; break;
                default: return false;
            }
        }
        return Enum.TryParse(parts[^1], ignoreCase: true, out key) && !IsModifierKey(key) && key != Key.None
            && (modifiers & ~ModifierKeys.Shift) != ModifierKeys.None;
    }

    public static string Format(ModifierKeys modifiers, Key key)
    {
        var parts = new List<string>();
        if (modifiers.HasFlag(ModifierKeys.Control)) parts.Add("Ctrl");
        if (modifiers.HasFlag(ModifierKeys.Alt)) parts.Add("Alt");
        if (modifiers.HasFlag(ModifierKeys.Shift)) parts.Add("Shift");
        if (modifiers.HasFlag(ModifierKeys.Windows)) parts.Add("Win");
        parts.Add(key.ToString());
        return string.Join("+", parts);
    }

    public static bool IsModifierKey(Key key) => key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt
        or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin or Key.System;
}
