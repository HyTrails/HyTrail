using System.IO;
using System.Windows;
using HyTrail.Core.Settings;
using HyTrail.Native;
using HyTrail.Overlay;
using HyTrail.Ui.ViewModels;
using HyTrail.Ui.Views;

namespace HyTrail.Ui;

public partial class App : Application
{
    private const string MutexName = @"Local\HyTrail.SingleInstance";
    private const string ShowEventName = @"Local\HyTrail.ShowWindow";

    private Mutex? _mutex;
    private EventWaitHandle? _showEvent;
    private SettingsStore? _store;
    private OverlayController? _overlay;
    private ShellHost? _shell;
    private MainViewModel? _viewModel;
    private MainWindow? _window;
    private TrailSettings? _previous;
    private bool _quitting;

    public bool IsQuitting => _quitting;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        DispatcherUnhandledException += (_, args) =>
        {
            LogCrash(args.Exception);
            args.Handled = true;
        };

        // ---- single instance: a second launch just brings the first one to the front ----
        _mutex = new Mutex(true, MutexName, out bool isFirst);
        if (!isFirst)
        {
            try { EventWaitHandle.OpenExisting(ShowEventName).Set(); } catch { /* first instance is starting up */ }
            _quitting = true;
            Shutdown();
            return;
        }
        _showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName);
        var waiter = new Thread(() =>
        {
            while (_showEvent.WaitOne())
            {
                if (_quitting) break;
                Dispatcher.InvokeAsync(ShowMainWindow);
            }
        }) { IsBackground = true, Name = "HyTrail show-window waiter" };
        waiter.Start();

        // ---- core services ----
        ScreenInfo.BeginHighResTimer();
        _store = new SettingsStore();
        _previous = _store.Current;
        if (_store.Current.StartWithWindows) AutoStart.Set(true);   // keep the exe path fresh

        _overlay = new OverlayController(_store);
        _overlay.Start();

        string iconPath = Path.Combine(AppContext.BaseDirectory, "hytrail.ico");
        _shell = new ShellHost(iconPath);
        _shell.ToggleRequested += () => Dispatcher.InvokeAsync(ToggleTrail);
        _shell.OpenRequested += () => Dispatcher.InvokeAsync(ShowMainWindow);
        _shell.QuitRequested += () => Dispatcher.InvokeAsync(QuitApp);
        _shell.HotkeyRegistered += ok => Dispatcher.InvokeAsync(() =>
        {
            if (_viewModel != null)
                _viewModel.HotkeyWarning = ok ? "" : "That shortcut is already used by another app. Choose a different one.";
        });
        _shell.SetTrailEnabled(_store.Current.Enabled);
        _shell.SetHotkey(_store.Current.ToggleModifiers, _store.Current.ToggleKey);
        _shell.Start();

        _store.Changed += OnSettingsChanged;

        // ---- window ----
        _viewModel = new MainViewModel(_store);
        _window = new MainWindow(_viewModel, _store);

        bool startMinimized = e.Args.Any(a => string.Equals(a, "--minimized", StringComparison.OrdinalIgnoreCase));
        if (!startMinimized) ShowMainWindow();
    }

    private void OnSettingsChanged(TrailSettings s)
    {
        var prev = _previous;
        _previous = s;

        _shell?.SetTrailEnabled(s.Enabled);
        if (prev == null || prev.ToggleKey != s.ToggleKey || prev.ToggleModifiers != s.ToggleModifiers)
            _shell?.SetHotkey(s.ToggleModifiers, s.ToggleKey);
    }

    private void ToggleTrail() => _store?.Update(s => s with { Enabled = !s.Enabled });

    public void ShowMainWindow()
    {
        if (_window == null || _quitting) return;
        if (!_window.IsVisible) _window.Show();
        if (_window.WindowState == WindowState.Minimized) _window.WindowState = WindowState.Normal;
        _window.Activate();
        _window.Topmost = true;      // reliable "bring to front"
        _window.Topmost = false;
        _window.Focus();
    }

    public void QuitApp()
    {
        if (_quitting) return;
        _quitting = true;

        try { _showEvent?.Set(); } catch { }
        _store?.SaveNow();
        _overlay?.Dispose();
        _shell?.Dispose();
        _store?.Dispose();
        ScreenInfo.EndHighResTimer();
        try { _mutex?.ReleaseMutex(); } catch { }
        _window?.Close();
        Shutdown();
    }

    private static void LogCrash(Exception ex)
    {
        try
        {
            var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "HyTrail");
            Directory.CreateDirectory(dir);
            File.AppendAllText(Path.Combine(dir, "crash.log"), $"[{DateTime.Now:s}] {ex}\n\n");
        }
        catch { }
    }
}
