using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using HyTrail.Core.Settings;
using HyTrail.Ui.ViewModels;

namespace HyTrail.Ui.Views;

public partial class MainWindow : Window
{
    private readonly MainViewModel _vm;

    public MainWindow(MainViewModel vm, SettingsStore store)
    {
        InitializeComponent();
        _vm = vm;
        DataContext = vm;
        Preview.Store = store;
        SourceInitialized += (_, _) => ApplyDarkTitleBar();
        Icon = TryLoadIcon();
    }

    // ---- tabs ----------------------------------------------------------------------
    private void OnTabChanged(object sender, RoutedEventArgs e)
    {
        // Checked fires once during InitializeComponent, before the panels exist.
        if (TrailPanel == null || DrawPanel == null) return;
        bool trail = TabTrail.IsChecked == true;
        TrailPanel.Visibility = trail ? Visibility.Visible : Visibility.Collapsed;
        DrawPanel.Visibility = trail ? Visibility.Collapsed : Visibility.Visible;
    }

    // ---- hotkey recording -------------------------------------------------------------
    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        if (_vm.IsRecording)
        {
            var key = e.Key == Key.System ? e.SystemKey : e.Key;

            if (key == Key.Escape)
            {
                _vm.IsRecording = false;
                e.Handled = true;
                return;
            }

            bool modifierOnly = key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt
                or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin or Key.None;
            if (!modifierOnly)
            {
                var mods = Mods.None;
                var km = Keyboard.Modifiers;
                if (km.HasFlag(ModifierKeys.Control)) mods |= Mods.Ctrl;
                if (km.HasFlag(ModifierKeys.Alt)) mods |= Mods.Alt;
                if (km.HasFlag(ModifierKeys.Shift)) mods |= Mods.Shift;
                if (km.HasFlag(ModifierKeys.Windows)) mods |= Mods.Win;

                // A global shortcut needs at least one modifier, or it would steal a normal key.
                if (mods != Mods.None)
                    _vm.SetToggleHotkey(mods, KeyInterop.VirtualKeyFromKey(key));
            }
            e.Handled = true;
            return;
        }
        base.OnPreviewKeyDown(e);
    }

    // ---- close = hide to tray -----------------------------------------------------------
    protected override void OnClosing(CancelEventArgs e)
    {
        if (Application.Current is App app && !app.IsQuitting)
        {
            e.Cancel = true;
            _vm.IsRecording = false;
            Hide();
            return;
        }
        base.OnClosing(e);
    }

    private void OnQuitClicked(object sender, RoutedEventArgs e) => (Application.Current as App)?.QuitApp();

    // ---- window chrome ------------------------------------------------------------------
    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

    private void ApplyDarkTitleBar()
    {
        try
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            int on = 1;
            // 20 = DWMWA_USE_IMMERSIVE_DARK_MODE (Win10 20H1+ / Win11); 19 = same on older Win10 builds.
            if (DwmSetWindowAttribute(hwnd, 20, ref on, sizeof(int)) != 0)
                DwmSetWindowAttribute(hwnd, 19, ref on, sizeof(int));

            // 35 = DWMWA_CAPTION_COLOR (Win11): match the page background. COLORREF is 0x00BBGGRR.
            int caption = 0x001A1412;
            DwmSetWindowAttribute(hwnd, 35, ref caption, sizeof(int));
        }
        catch
        {
            // Cosmetic only.
        }
    }

    private static System.Windows.Media.ImageSource? TryLoadIcon()
    {
        try
        {
            return System.Windows.Media.Imaging.BitmapFrame.Create(
                new Uri("pack://application:,,,/Assets/hytrail.ico", UriKind.Absolute));
        }
        catch
        {
            return null;
        }
    }
}
