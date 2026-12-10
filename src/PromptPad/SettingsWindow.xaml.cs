using System.Windows;
using System.Windows.Input;

namespace PromptPad;

public partial class SettingsWindow : Window
{
    readonly AppSettings _original;
    string _hotkey;

    public AppSettings? Result { get; private set; }

    public SettingsWindow(AppSettings settings)
    {
        _original = settings;
        _hotkey = settings.Hotkey;
        InitializeComponent();
        HotkeyBox.Text = _hotkey;
        RetentionBox.Text = settings.RetentionDays.ToString();
        StorageBox.Text = settings.StorageLimitMB.ToString();
        LanguageBox.ItemsSource = new[] { Loc.Get("LangSystem"), "English", "日本語" };
        LanguageBox.SelectedIndex = Math.Max(0, Array.IndexOf(AppSettings.Languages, settings.Language));
    }

    void OnHotkeyKeyDown(object sender, KeyEventArgs e)
    {
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (key is Key.Tab) return;
        e.Handled = true;
        if (Shortcut.IsModifierKey(key) || key is Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin) return;
        var text = Shortcut.Format(Keyboard.Modifiers, key);
        if (Shortcut.TryParse(text, out _, out _))
        {
            _hotkey = text;
            HotkeyBox.Text = text;
        }
    }

    void OnSave(object sender, RoutedEventArgs e)
    {
        Result = (_original with
        {
            Hotkey = _hotkey,
            RetentionDays = int.TryParse(RetentionBox.Text, out var days) ? days : _original.RetentionDays,
            StorageLimitMB = int.TryParse(StorageBox.Text, out var mb) ? mb : _original.StorageLimitMB,
            Language = AppSettings.Languages[Math.Max(0, LanguageBox.SelectedIndex)],
        }).Normalize();
        DialogResult = true;
    }
}
