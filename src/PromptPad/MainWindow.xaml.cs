using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;

namespace PromptPad;

public sealed class AttachmentItem(AttachmentRef r) : INotifyPropertyChanged
{
    BitmapSource? _thumb;
    public AttachmentRef Ref { get; } = r;
    public string SizeText => Attachments.FormatSize(Ref.Size);
    public BitmapSource? Thumb
    {
        get => _thumb;
        set { _thumb = value; Changed(); Changed(nameof(IconVisibility)); }
    }
    public Visibility IconVisibility => _thumb is null ? Visibility.Visible : Visibility.Collapsed;
    public event PropertyChangedEventHandler? PropertyChanged;
    void Changed([CallerMemberName] string? name = null) => PropertyChanged?.Invoke(this, new(name));
}

public sealed record HistoryRow(HistoryEntry Entry)
{
    public string Title => History.Title(Entry.Text) is { Length: > 0 } t ? t : $"({Loc.Format("AttachmentCount", Entry.Attachments.Count)})";
    public string Meta => Entry.Attachments.Count == 0
        ? Entry.Created.ToLocalTime().ToString("g")
        : $"{Entry.Created.ToLocalTime():g} · {Loc.Format("AttachmentCount", Entry.Attachments.Count)}";
}

public partial class MainWindow : Window
{
    const int HotkeyId = 0x5050;
    const int ThumbHeight = 88;

    readonly AppStore _store;
    readonly TempExports _exports;
    readonly ObservableCollection<AttachmentItem> _attachments = [];
    readonly HashSet<string> _pendingBlobs = [];
    readonly SemaphoreSlim _importGate = new(1, 1);
    readonly DispatcherTimer _saveTimer, _statusTimer, _sweepTimer;
    AppSettings _settings;
    List<HistoryEntry> _history;
    bool _draggingOut, _saveFailed, _blobGcDisabled;
    volatile bool _closing;
    Task _writes = Task.CompletedTask;
    nint _hwnd;
    Point _dragStart;

    public MainWindow(AppStore store, AppSettings settings)
    {
        _store = store;
        _settings = settings;
        _exports = new TempExports(store.ExportDir);
        InitializeComponent();

        AttachmentList.ItemsSource = _attachments;
        _attachments.CollectionChanged += (_, _) => OnAttachmentsChanged();
        _saveTimer = new(TimeSpan.FromMilliseconds(500), DispatcherPriority.Background, (_, _) => { _saveTimer!.Stop(); QueueDraftSave(); }, Dispatcher) { IsEnabled = false };
        _statusTimer = new(TimeSpan.FromSeconds(5), DispatcherPriority.Background, (_, _) => { _statusTimer!.Stop(); ShowCount(); }, Dispatcher) { IsEnabled = false };
        _sweepTimer = new(TimeSpan.FromMinutes(5), DispatcherPriority.Background, (_, _) => SweepExports(), Dispatcher) { IsEnabled = false };

        CommandManager.AddPreviewCanExecuteHandler(Editor, OnPasteCanExecute);
        CommandManager.AddPreviewExecutedHandler(Editor, OnPasteExecuted);

        var draft = _store.LoadDraft(out var draftCorrupted);
        _history = _store.LoadHistory(out var historyCorrupted);
        _blobGcDisabled = draftCorrupted || historyCorrupted;
        Editor.Text = draft.Text;
        Editor.CaretIndex = Editor.Text.Length;
        SetAttachments(draft.Attachments);
        _saveTimer.Stop();
        if (_blobGcDisabled) ShowError(Loc.Format("ErrCorrupted", _store.Root));
        else ShowCount();

        Activated += (_, _) => Editor.Focus();
        ContentRendered += (_, _) => Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, StartupMaintenance);
    }


    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        _hwnd = new WindowInteropHelper(this).Handle;
        HwndSource.FromHwnd(_hwnd).AddHook(WndProc);
        RegisterHotkey();
    }

    void RegisterHotkey()
    {
        if (!NativeHotkey.Register(_hwnd, HotkeyId, _settings.Hotkey))
            ShowError(Loc.Format("ErrHotkey", _settings.Hotkey));
    }

    nint WndProc(nint hwnd, int msg, nint wParam, nint lParam, ref bool handled)
    {
        if (msg == NativeHotkey.WM_HOTKEY && wParam == HotkeyId)
        {
            if (IsActive && WindowState != WindowState.Minimized) WindowState = WindowState.Minimized;
            else BringToFront();
            handled = true;
        }
        return 0;
    }

    public void BringToFront()
    {
        Show();
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Activate();
        Topmost = true;
        Topmost = false;
        Editor.Focus();
    }

    void StartupMaintenance()
    {
        _exports.Sweep(TempExports.MaxAge);
        if (_exports.Any()) _sweepTimer.Start();
        RunLimits();
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        _saveTimer.Stop();
        _closing = true;
        try
        {
            _writes.Wait(TimeSpan.FromSeconds(3));
            _store.SaveDraft(CurrentDraft());
        }
        catch (Exception ex) when (IsStorageError(ex))
        {
            var r = MessageBox.Show(this, Loc.Get("ErrSaveFailed") + "\n\n" + ex.Message, "PromptPad", MessageBoxButton.OKCancel, MessageBoxImage.Warning);
            if (r != MessageBoxResult.OK)
            {
                _closing = false;
                e.Cancel = true;
                return;
            }
        }
        NativeHotkey.Unregister(_hwnd, HotkeyId);
        try { _exports.DeleteAll(keep: Clipboard.ContainsFileDropList() ? _exports.Owning(Clipboard.GetFileDropList().Cast<string>()) : null); }
        catch (ExternalException) { }
        base.OnClosing(e);
    }

    void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.ImeProcessed) return;
        var mods = Keyboard.Modifiers;
        if (mods == (ModifierKeys.Control | ModifierKeys.Shift) && e.Key == Key.C) { CopyPrompt(CurrentDraft()); e.Handled = true; }
        else if (mods == ModifierKeys.Control && e.Key == Key.N) { NewPrompt(); e.Handled = true; }
        else if (mods == ModifierKeys.Control && e.Key == Key.O) { PickFiles(); e.Handled = true; }
        else if (mods == ModifierKeys.Control && e.Key == Key.H) { HistoryToggle.IsChecked = HistoryToggle.IsChecked != true; e.Handled = true; }
        else if (e.Key == Key.Escape && HistoryToggle.IsChecked == true) { HistoryToggle.IsChecked = false; e.Handled = true; }
    }


    Draft CurrentDraft() => new(Editor.Text, [.. _attachments.Select(a => a.Ref)]);

    void OnTextChanged(object sender, TextChangedEventArgs e)
    {
        Placeholder.Visibility = Editor.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        _saveTimer.Stop();
        _saveTimer.Start();
        if (!_statusTimer.IsEnabled && !_saveFailed) ShowCount();
    }

    void QueueDraftSave()
    {
        var draft = CurrentDraft();
        _writes = _writes.ContinueWith(_ =>
        {
            if (_closing) return;
            try
            {
                _store.SaveDraft(draft);
                if (_saveFailed) Dispatcher.BeginInvoke(() => { _saveFailed = false; ShowCount(); });
            }
            catch (Exception ex) when (IsStorageError(ex))
            {
                Dispatcher.BeginInvoke(() => { _saveFailed = true; ShowError(Loc.Get("ErrSaveFailed")); });
            }
        }, TaskScheduler.Default);
    }

    void SetDraft(string text, IReadOnlyList<AttachmentRef> attachments)
    {
        Editor.Text = text;
        Editor.CaretIndex = text.Length;
        SetAttachments(attachments);
        QueueDraftSave();
    }

    void SetAttachments(IReadOnlyList<AttachmentRef> refs)
    {
        _attachments.Clear();
        foreach (var r in refs) _attachments.Add(new AttachmentItem(r));
        foreach (var item in _attachments.ToList()) _ = LoadThumbAsync(item);
    }

    async Task LoadThumbAsync(AttachmentItem item)
    {
        var (exists, thumb) = await Task.Run(() =>
        {
            try
            {
                if (!item.Ref.IsImage) return (File.Exists(_store.BlobPath(item.Ref.Id)), (BitmapSource?)null);
                var bytes = _store.ReadBlob(item.Ref.Id);
                return bytes is null ? (false, null) : (true, Attachments.Thumbnail(bytes, ThumbHeight));
            }
            catch (Exception ex) when (IsStorageError(ex)) { return (true, null); }
        });
        if (!exists)
        {
            if (_attachments.Remove(item))
            {
                QueueDraftSave();
                ShowError(Loc.Get("ErrAttachmentMissing"));
            }
            return;
        }
        item.Thumb = thumb;
    }

    void OnAttachmentsChanged()
    {
        var any = _attachments.Count > 0;
        AttachmentScroller.Visibility = any ? Visibility.Visible : Visibility.Collapsed;
        CopyAttachmentsButton.Visibility = any ? Visibility.Visible : Visibility.Collapsed;
    }

    void NewPrompt()
    {
        if (!Archive(CurrentDraft())) return;
        SetDraft("", []);
        RunLimits();
        RefreshHistory();
        Editor.Focus();
    }

    /// <summary>Adds the draft to history and saves it before the caller replaces the editor. On failure the history is unchanged.</summary>
    bool Archive(Draft draft)
    {
        if (draft.IsEmpty) return true;
        var before = _history.ToList();
        History.Add(_history, draft, DateTimeOffset.Now);
        try
        {
            _store.SaveHistory(_history);
            return true;
        }
        catch (Exception ex) when (IsStorageError(ex))
        {
            _history = before;
            ShowError(Loc.Get("ErrSaveFailed"));
            return false;
        }
    }

    void OnNew(object sender, RoutedEventArgs e) => NewPrompt();


    void OnAttach(object sender, RoutedEventArgs e) => PickFiles();

    void PickFiles()
    {
        var dialog = new OpenFileDialog { Multiselect = true, Filter = $"{Loc.Get("AllFiles")}|*.*", DereferenceLinks = true };
        if (dialog.ShowDialog(this) == true) _ = ImportFilesAsync(dialog.FileNames);
    }

    async Task ImportFilesAsync(IEnumerable<string> paths)
    {
        await _importGate.WaitAsync();
        try
        {
            foreach (var path in paths)
            {
                var name = Attachments.SafeName(path);
                byte[] bytes;
                try
                {
                    if (!Attachments.IsLocalPath(path)) { ShowError(Loc.Format("ErrRemoteFile", name)); continue; }
                    if (Directory.Exists(path)) { ShowError(Loc.Format("ErrFolder", name)); continue; }
                    var size = new FileInfo(path).Length;
                    if (Attachments.CheckLimits(CurrentDraft().Attachments, size) is { } err) { ShowError(Loc.Format(err, name)); continue; }
                    bytes = await Task.Run(() => ReadBounded(path));
                }
                catch (Exception ex) when (IsStorageError(ex)) { ShowError(Loc.Format("ErrReadFile", name)); continue; }
                await AddAttachmentCoreAsync(name, bytes);
            }
        }
        finally { _importGate.Release(); }
    }

    static byte[] ReadBounded(string path)
    {
        using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        var buffer = new MemoryStream();
        var chunk = new byte[81920];
        int n;
        while ((n = fs.Read(chunk)) > 0)
        {
            if (buffer.Length + n > Attachments.MaxFileBytes) throw new IOException("File grew beyond the attachment limit.");
            buffer.Write(chunk, 0, n);
        }
        return buffer.ToArray();
    }

    async Task AddAttachmentAsync(string name, byte[] bytes)
    {
        await _importGate.WaitAsync();
        try { await AddAttachmentCoreAsync(name, bytes); }
        finally { _importGate.Release(); }
    }

    async Task AddAttachmentCoreAsync(string name, byte[] bytes)
    {
        var id = Guid.NewGuid().ToString("N");
        try
        {
            if (Attachments.CheckLimits(CurrentDraft().Attachments, bytes.LongLength) is { } err) { ShowError(Loc.Format(err, name)); return; }
            _pendingBlobs.Add(id);
            var (r, thumb) = await Task.Run(() =>
            {
                var r = Attachments.Create(id, name, bytes);
                _store.WriteBlob(id, bytes);
                return (r, r.IsImage ? Attachments.Thumbnail(bytes, ThumbHeight) : null);
            });
            _attachments.Add(new AttachmentItem(r) { Thumb = thumb });
            QueueDraftSave();
        }
        catch (Exception ex) when (IsStorageError(ex)) { ShowError(Loc.Get("ErrSaveFailed")); }
        finally { _pendingBlobs.Remove(id); }
    }

    void OnRemoveAttachment(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is not AttachmentItem item) return;
        _attachments.Remove(item);
        QueueDraftSave();
        RunLimits();
    }

    static bool ClipboardHasAttachment(IDataObject data) =>
        data.GetDataPresent(DataFormats.FileDrop)
        || (!data.GetDataPresent(DataFormats.UnicodeText) && (data.GetDataPresent("PNG") || data.GetDataPresent(DataFormats.Bitmap)));

    void OnPasteCanExecute(object sender, CanExecuteRoutedEventArgs e)
    {
        if (e.Command != ApplicationCommands.Paste) return;
        try
        {
            if (Clipboard.GetDataObject() is { } data && ClipboardHasAttachment(data)) { e.CanExecute = true; e.Handled = true; }
        }
        catch (ExternalException) { }
    }

    void OnPasteExecuted(object sender, ExecutedRoutedEventArgs e)
    {
        if (e.Command != ApplicationCommands.Paste) return;
        try
        {
            if (Clipboard.GetDataObject() is not { } data || !ClipboardHasAttachment(data)) return;
            e.Handled = true;
            if (data.GetData(DataFormats.FileDrop) is string[] paths) { _ = ImportFilesAsync(paths); return; }

            byte[]? png = null;
            if (data.GetData("PNG") is MemoryStream ms)
            {
                if (ms.Length <= Attachments.MaxFileBytes) png = ms.ToArray();
            }
            else if (data.GetData(DataFormats.Dib) is MemoryStream dib)
            {
                var header = new byte[40];
                if (dib.Read(header) == header.Length && Attachments.DibFits(header) && Clipboard.GetImage() is { } image)
                    png = Attachments.EncodePng(image);
            }
            if (png is null || !Attachments.IsSupportedImage(png)) { ShowError(Loc.Get("ErrImageTooLarge")); return; }
            _ = AddAttachmentAsync($"screenshot-{DateTime.Now:yyyyMMdd-HHmmss}.png", png);
        }
        catch (ExternalException) { ShowError(Loc.Get("ErrClipboardBusy")); }
    }

    void OnDragOver(object sender, DragEventArgs e)
    {
        if (_draggingOut || !e.Data.GetDataPresent(DataFormats.FileDrop)) return;
        e.Effects = DragDropEffects.Copy;
        e.Handled = true;
        EditorCard.SetResourceReference(Border.BorderBrushProperty, "AccentFillColorDefaultBrush");
    }

    void OnDragLeave(object sender, DragEventArgs e) => EditorCard.SetResourceReference(Border.BorderBrushProperty, "CardStrokeColorDefaultBrush");

    void OnDrop(object sender, DragEventArgs e)
    {
        OnDragLeave(sender, e);
        if (_draggingOut || e.Data.GetData(DataFormats.FileDrop) is not string[] paths) return;
        e.Handled = true;
        _ = ImportFilesAsync(paths);
    }


    void OnChipMouseDown(object sender, MouseButtonEventArgs e) => _dragStart = e.GetPosition(this);

    void OnChipMouseMove(object sender, MouseEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed || e.OriginalSource is not DependencyObject src || IsInsideButton(src)) return;
        var delta = e.GetPosition(this) - _dragStart;
        if (Math.Abs(delta.X) < SystemParameters.MinimumHorizontalDragDistance && Math.Abs(delta.Y) < SystemParameters.MinimumVerticalDragDistance) return;
        if ((sender as FrameworkElement)?.DataContext is not AttachmentItem item) return;
        var paths = ExportFiles([item.Ref]);
        if (paths is null) return;
        _draggingOut = true;
        try { DragDrop.DoDragDrop((DependencyObject)sender, Transfer.Files(paths), DragDropEffects.Copy); }
        finally { _draggingOut = false; }
    }

    static bool IsInsideButton(DependencyObject d)
    {
        for (; d is not null; d = System.Windows.Media.VisualTreeHelper.GetParent(d) ?? LogicalTreeHelper.GetParent(d))
            if (d is Button) return true;
        return false;
    }

    IReadOnlyList<string>? ExportFiles(IReadOnlyList<AttachmentRef> refs)
    {
        try
        {
            var files = new List<(string, byte[])>();
            foreach (var r in refs)
            {
                if (_store.ReadBlob(r.Id) is not { } bytes) { ShowError(Loc.Get("ErrAttachmentMissing")); return null; }
                files.Add((r.Name, bytes));
            }
            var paths = _exports.Export(files);
            _sweepTimer.Start();
            return paths;
        }
        catch (Exception ex) when (IsStorageError(ex)) { ShowError(Loc.Get("ErrSaveFailed")); return null; }
    }

    void SweepExports()
    {
        _exports.Sweep(TempExports.MaxAge);
        if (!_exports.Any()) _sweepTimer.Stop();
    }


    void OnCopy(object sender, RoutedEventArgs e) => CopyPrompt(CurrentDraft());

    void OnCopyAttachments(object sender, RoutedEventArgs e) => CopyAttachments(CurrentDraft().Attachments);

    void CopyPrompt(Draft draft)
    {
        if (draft.IsEmpty) return;
        var single = draft.Attachments is [{ IsImage: true } only] ? only : null;
        var filesOnly = draft.Text.Length == 0 && single is null;
        bool ok;
        if (filesOnly) ok = CopyAttachments(draft.Attachments);
        else
        {
            byte[]? image = null;
            if (single is not null)
            {
                try { image = _store.ReadBlob(single.Id); }
                catch (Exception ex) when (IsStorageError(ex)) { }
                if (image is null) { ShowError(Loc.Get("ErrAttachmentMissing")); return; }
            }
            ok = SetClipboard(Transfer.TextAndImage(draft.Text, image));
            if (ok && draft.Attachments.Count > 0 && single is null) ShowInfo(Loc.Get("CopiedThenAttachments"));
        }
        if (!ok) return;
        FlashCopied();
        History.Add(_history, draft, DateTimeOffset.Now);
        RunLimits();
        RefreshHistory();
    }

    bool CopyAttachments(IReadOnlyList<AttachmentRef> refs)
    {
        if (refs.Count == 0 || ExportFiles(refs) is not { } paths) return false;
        if (!SetClipboard(Transfer.Files(paths))) return false;
        ShowInfo(Loc.Get("CopiedAttachments"));
        return true;
    }

    bool SetClipboard(DataObject data)
    {
        try
        {
            Transfer.SetClipboard(data);
            return true;
        }
        catch (ExternalException) { ShowError(Loc.Get("ErrClipboardBusy")); return false; }
    }

    void FlashCopied()
    {
        CopyGlyph.Text = "\uE73E";
        CopyLabel.Text = Loc.Get("Copied");
        var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.5) };
        t.Tick += (_, _) => { t.Stop(); CopyGlyph.Text = "\uE8C8"; CopyLabel.Text = Loc.Get("Copy"); };
        t.Start();
    }


    void RunLimits()
    {
        try
        {
            var fits = History.EnforceLimits(_store, _history, CurrentDraft(), _pendingBlobs, TimeSpan.FromDays(_settings.RetentionDays),
                _settings.StorageLimitMB * 1024L * 1024, DateTimeOffset.Now, collectBlobs: !_blobGcDisabled);
            if (!fits) ShowError(Loc.Get("WarnQuota"));
        }
        catch (Exception ex) when (IsStorageError(ex)) { ShowError(Loc.Get("ErrSaveFailed")); }
    }

    void OnHistoryToggled(object sender, RoutedEventArgs e)
    {
        var open = HistoryToggle.IsChecked == true;
        HistoryPanel.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
        if (open)
        {
            RefreshHistory();
            SearchBox.Focus();
        }
        else Editor.Focus();
    }

    void RefreshHistory()
    {
        if (HistoryPanel.Visibility != Visibility.Visible) return;
        var rows = History.Search(_history, SearchBox.Text).Select(h => new HistoryRow(h)).ToList();
        HistoryList.ItemsSource = rows;
        HistoryEmpty.Visibility = rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        PreviewPanel.Visibility = Visibility.Collapsed;
    }

    void OnSearchChanged(object sender, TextChangedEventArgs e)
    {
        SearchPlaceholder.Visibility = SearchBox.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        RefreshHistory();
    }

    HistoryEntry? Selected => (HistoryList.SelectedItem as HistoryRow)?.Entry;

    void OnHistorySelected(object sender, SelectionChangedEventArgs e)
    {
        PreviewPanel.Visibility = Selected is null ? Visibility.Collapsed : Visibility.Visible;
        PreviewBox.Text = Selected?.Text ?? "";
    }

    void OnRestore(object sender, RoutedEventArgs e)
    {
        if (Selected is not { } entry) return;
        var current = CurrentDraft();
        if (!current.IsEmpty && History.Fingerprint(current.Text, current.Attachments) != History.Fingerprint(entry.Text, entry.Attachments))
        {
            if (MessageBox.Show(this, Loc.Get("ConfirmRestore"), "PromptPad", MessageBoxButton.OKCancel, MessageBoxImage.Question) != MessageBoxResult.OK) return;
            if (!Archive(current)) return;
        }
        SetDraft(entry.Text, entry.Attachments);
        RunLimits();
        RefreshHistory();
        Editor.Focus();
    }

    void OnCopyHistory(object sender, RoutedEventArgs e)
    {
        if (Selected is { } entry) CopyPrompt(new Draft(entry.Text, entry.Attachments));
    }

    void OnDeleteHistory(object sender, RoutedEventArgs e)
    {
        if (Selected is not { } entry) return;
        _history.Remove(entry);
        RunLimits();
        RefreshHistory();
    }

    void OnClearHistory(object sender, RoutedEventArgs e)
    {
        if (_history.Count == 0) return;
        if (MessageBox.Show(this, Loc.Get("ConfirmClearAll"), "PromptPad", MessageBoxButton.OKCancel, MessageBoxImage.Warning) != MessageBoxResult.OK) return;
        _history.Clear();
        RunLimits();
        RefreshHistory();
    }


    void OnSettings(object sender, RoutedEventArgs e)
    {
        NativeHotkey.Unregister(_hwnd, HotkeyId);
        var dialog = new SettingsWindow(_settings) { Owner = this };
        if (dialog.ShowDialog() == true && dialog.Result is { } updated)
        {
            _settings = updated;
            try { _settings.Save(_store.SettingsPath); }
            catch (Exception ex) when (IsStorageError(ex)) { ShowError(Loc.Get("ErrSaveFailed")); }
            RunLimits();
        }
        RegisterHotkey();
    }


    Uri? LinkUnderMouse(MouseEventArgs e) =>
        Keyboard.Modifiers == ModifierKeys.Control
            ? Links.At(Editor.Text, Editor.GetCharacterIndexFromPoint(e.GetPosition(Editor), snapToText: false))
            : null;

    void OnEditorMouseMove(object sender, MouseEventArgs e) =>
        Editor.Cursor = LinkUnderMouse(e) is null ? null : Cursors.Hand;

    void OnEditorMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (LinkUnderMouse(e) is not { } uri) return;
        e.Handled = true;
        try { Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true }); }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException) { ShowError(Loc.Get("ErrOpenLink")); }
    }

    void ShowCount()
    {
        StatusText.ClearValue(TextBlock.ForegroundProperty);
        StatusText.Text = Loc.Format("CharCount", Editor.Text.Length);
    }

    void ShowInfo(string message)
    {
        StatusText.ClearValue(TextBlock.ForegroundProperty);
        StatusText.Text = message;
        _statusTimer.Stop();
        _statusTimer.Interval = TimeSpan.FromSeconds(5);
        _statusTimer.Start();
    }

    void ShowError(string message)
    {
        StatusText.SetResourceReference(TextBlock.ForegroundProperty, "SystemFillColorCriticalBrush");
        StatusText.Text = message;
        _statusTimer.Stop();
        _statusTimer.Interval = TimeSpan.FromSeconds(8);
        _statusTimer.Start();
    }

    static bool IsStorageError(Exception e) => e is IOException or UnauthorizedAccessException or CryptographicException;
}
