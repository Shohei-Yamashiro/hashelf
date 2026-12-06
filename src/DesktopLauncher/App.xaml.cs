using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using DesktopLauncher.Models;
using DesktopLauncher.Services;

namespace DesktopLauncher;

public partial class App : Application
{
    private const string InstanceName = "DesktopLauncher-6b1f0d52";

    private SingleInstance? _instance;
    private TrayIcon? _tray;
    private HotKey? _hotKey;
    private DesktopLauncher.MainWindow? _window;
    private MiniWindow? _mini;
    private IntPtr _miniHandle;
    private AppSettings? _settings;
    private DispatcherTimer? _fullScreenTimer;
    private bool _trayHintShown;
    private bool _exiting;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _instance = SingleInstance.TryAcquire(InstanceName);
        if (_instance is null)
        {
            SingleInstance.SignalExisting(InstanceName);
            Shutdown();
            return;
        }

        try
        {
            StartupRegistration.MigrateLegacy();
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or System.IO.IOException)
        {
            // Startup still works under the old name; the user can turn it off and on again in the settings.
        }

        var settingsStore = new SettingsStore();
        var settings = settingsStore.Load();

        _window = new DesktopLauncher.MainWindow(settingsStore, settings);
        MainWindow = _window;
        _window.ClosedToTray += OnClosedToTray;

        _hotKey = new HotKey(_window, HotKeyGesture.Parse(settings.HotKey) ?? HotKeyGesture.Default);
        _hotKey.Pressed += _window.ToggleLauncher;
        _window.HotKey = _hotKey;

        _tray = new TrayIcon(_hotKey.DisplayText, _window.ShowLauncher, ExitApp);
        _instance.ShowRequested += () => Dispatcher.BeginInvoke(_window.ShowLauncher);

        _mini = new MiniWindow(settingsStore, settings, _hotKey.DisplayText);
        _mini.OpenRequested += _window.ShowLauncher;
        _mini.ExitRequested += ExitApp;
        _window.Anchor = () => _mini.Bounds;
        _hotKey.Changed += () =>
        {
            _tray.SetHotKeyText(_hotKey.DisplayText);
            _mini.SetHotKeyText(_hotKey.DisplayText);
        };
        _settings = settings;
        _miniHandle = new WindowInteropHelper(_mini).EnsureHandle();
        _window.IsVisibleChanged += (_, _) => UpdateMini();
        _fullScreenTimer = new DispatcherTimer(TimeSpan.FromMilliseconds(500), DispatcherPriority.Background,
            (_, _) => UpdateMini(), Dispatcher);

        if (!_hotKey.Register())
        {
            _tray.ShowBalloon($"{_hotKey.DisplayText} は他のアプリで使われているため登録できませんでした。トレイのアイコンから呼び出し、設定で別のキーを選んでください。",
                System.Windows.Forms.ToolTipIcon.Warning);
        }

        if (e.Args.Contains(StartupRegistration.BackgroundArg)) UpdateMini();
        else _window.ShowLauncher();
    }

    /// <summary>
    /// The mini icon stands in for the launcher while it is closed, except over another app's full screen
    /// on the same monitor. The hotkey and the tray icon still open the launcher then.
    /// </summary>
    private void UpdateMini()
    {
        if (_mini is null || _window is null || _settings is null) return;
        var show = !_exiting && !_window.IsVisible
            && !(_settings.HideOverFullScreen && FullScreen.IsActiveOnMonitorOf(_miniHandle));
        if (show && !_mini.IsVisible) _mini.Show();
        else if (!show && _mini.IsVisible) _mini.Hide();
    }

    private void OnClosedToTray()
    {
        if (_trayHintShown || _tray is null || _hotKey is null) return;
        _trayHintShown = true;
        _tray.ShowBalloon($"小さくして画面に残しました。クリックか {_hotKey.DisplayText} で元に戻ります。終了するときは、小さいアイコンを右クリックして「終了」を選んでください。");
    }

    private void ExitApp()
    {
        _exiting = true;
        _fullScreenTimer?.Stop();
        _window?.PrepareExit();
        Shutdown();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _hotKey?.Dispose();
        _tray?.Dispose();
        _instance?.Dispose();
        base.OnExit(e);
    }
}
