using System.IO;
using System.Windows;
using System.Windows.Controls.Primitives;

namespace PromptPad;

public partial class App : Application
{
    SingleInstance? _instance;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        _instance = SingleInstance.TryAcquire(() => Dispatcher.BeginInvoke(() => (MainWindow as MainWindow)?.BringToFront()),
            out var otherSession, PackageIdentity.FamilyName ?? "PromptPad");
        if (_instance is null)
        {
            if (otherSession) MessageBox.Show(Loc.Get("ErrOtherSession"), "PromptPad", MessageBoxButton.OK, MessageBoxImage.Information);
            Shutdown();
            return;
        }

        AppStore store;
        try
        {
            store = new AppStore(AppStore.DefaultRoot);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(ex.Message, "PromptPad", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
            return;
        }

        var settings = AppSettings.Load(store.SettingsPath);
        Loc.Apply(settings.Language);

        EventManager.RegisterClassHandler(typeof(TextBoxBase), DataObject.CopyingEvent,
            new DataObjectCopyingEventHandler((_, args) =>
            {
                if (!args.IsDragDrop) Transfer.AddPrivacyFormats(args.DataObject);
            }));

        MainWindow window;
        try
        {
            window = new MainWindow(store, settings);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(ex.Message, "PromptPad", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
            return;
        }
        MainWindow = window;
        window.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _instance?.Dispose();
        base.OnExit(e);
    }
}
