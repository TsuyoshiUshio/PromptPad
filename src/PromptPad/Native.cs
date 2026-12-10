using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Windows.Input;

namespace PromptPad;

internal static class PackageIdentity
{
    const int NoPackage = 15700;
    const int FamilyNameCapacity = 65;

    public static string? FamilyName { get; } = ReadFamilyName();

    [DllImport("kernel32.dll", ExactSpelling = true, CharSet = CharSet.Unicode)]
    static extern int GetCurrentPackageFamilyName(ref uint length, StringBuilder name);

    static string? ReadFamilyName()
    {
        uint length = FamilyNameCapacity;
        var name = new StringBuilder(FamilyNameCapacity);
        return GetCurrentPackageFamilyName(ref length, name) switch
        {
            0 => name.ToString(),
            NoPackage => null,
            var error => throw new Win32Exception(error)
        };
    }
}

/// <summary>RegisterHotKey-based global shortcut (no keyboard hook). Delivers WM_HOTKEY to the owning window.</summary>
public static class NativeHotkey
{
    public const int WM_HOTKEY = 0x0312;
    const uint MOD_ALT = 0x1, MOD_CONTROL = 0x2, MOD_SHIFT = 0x4, MOD_WIN = 0x8, MOD_NOREPEAT = 0x4000;

    [DllImport("user32.dll", SetLastError = true)]
    static extern bool RegisterHotKey(nint hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll", SetLastError = true)]
    static extern bool UnregisterHotKey(nint hWnd, int id);

    public static bool Register(nint hwnd, int id, string shortcut)
    {
        if (!Shortcut.TryParse(shortcut, out var mods, out var key)) return false;
        uint m = MOD_NOREPEAT;
        if (mods.HasFlag(ModifierKeys.Alt)) m |= MOD_ALT;
        if (mods.HasFlag(ModifierKeys.Control)) m |= MOD_CONTROL;
        if (mods.HasFlag(ModifierKeys.Shift)) m |= MOD_SHIFT;
        if (mods.HasFlag(ModifierKeys.Windows)) m |= MOD_WIN;
        return RegisterHotKey(hwnd, id, m, (uint)KeyInterop.VirtualKeyFromKey(key));
    }

    public static void Unregister(nint hwnd, int id) => UnregisterHotKey(hwnd, id);
}

/// <summary>
/// One instance per user and store across all sessions.
/// A second launch in the same session signals the first to come forward, then exits.
/// </summary>
public sealed class SingleInstance : IDisposable
{
    readonly Mutex _mutex;
    readonly EventWaitHandle _activate;
    readonly RegisteredWaitHandle _wait;

    [DllImport("user32.dll")]
    static extern bool AllowSetForegroundWindow(int dwProcessId);

    SingleInstance(Mutex mutex, EventWaitHandle activate, Action onActivate)
    {
        _mutex = mutex;
        _activate = activate;
        _wait = ThreadPool.RegisterWaitForSingleObject(activate, (_, _) => onActivate(), null, Timeout.Infinite, executeOnlyOnce: false);
    }

    /// <summary>Returns null when another instance runs. <paramref name="otherSession"/> is true when it runs in another Windows session.</summary>
    public static SingleInstance? TryAcquire(Action onActivate, out bool otherSession, string name = "PromptPad")
    {
        var id = $"{name}.{WindowsIdentity.GetCurrent().User?.Value}";
        var mutex = new Mutex(initiallyOwned: false, $@"Global\{id}.mutex", out var createdNew);
        var activate = new EventWaitHandle(false, EventResetMode.AutoReset, $@"Local\{id}.activate", out var eventCreated);
        otherSession = false;
        if (createdNew) return new SingleInstance(mutex, activate, onActivate);

        otherSession = eventCreated;
        AllowSetForegroundWindow(-1);
        activate.Set();
        activate.Dispose();
        mutex.Dispose();
        return null;
    }

    public void Dispose()
    {
        _wait.Unregister(null);
        _activate.Dispose();
        _mutex.Dispose();
    }
}
