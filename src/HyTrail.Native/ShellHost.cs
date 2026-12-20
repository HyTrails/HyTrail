using System.Runtime.InteropServices;
using HyTrail.Core.Settings;

namespace HyTrail.Native;

/// <summary>
/// A hidden message-only-style window that hosts (a) the global toggle hotkey and (b) the tray icon
/// with its right-click menu. Runs on its own thread so the tray works even if the UI thread is busy.
/// Everything is reported through events; the owner decides what they do.
/// </summary>
public sealed class ShellHost : IDisposable
{
    private const string ClassName = "HyTrailShellWindow";
    private const int HotkeyId = 0x4854;
    private const int MenuToggle = 1, MenuOpen = 2, MenuQuit = 3;
    private const uint TrayMessage = NativeMethods.WM_USER + 1;
    private const uint CmdRegister = NativeMethods.WM_USER + 10;   // re-register hotkey
    private const uint CmdRefresh = NativeMethods.WM_USER + 11;    // refresh tray tooltip/icon state
    private const uint CmdShutdown = NativeMethods.WM_USER + 12;

    private readonly NativeMethods.WndProc _proc;
    private readonly string _iconPath;
    private Thread? _thread;
    private IntPtr _hwnd, _icon;
    private uint _taskbarCreated;
    private readonly ManualResetEventSlim _ready = new(false);

    private volatile bool _trailEnabled = true;
    private int _hotMods;
    private int _hotKey;

    public event Action? ToggleRequested;
    public event Action? OpenRequested;
    public event Action? QuitRequested;
    /// <summary>Raised with false when the hotkey could not be registered (already taken by another app).</summary>
    public event Action<bool>? HotkeyRegistered;

    public ShellHost(string iconPath)
    {
        _iconPath = iconPath;
        _proc = WndProcImpl;
    }

    public void Start()
    {
        if (_thread != null) return;
        _thread = new Thread(Run) { IsBackground = true, Name = "HyTrail shell" };
        _thread.SetApartmentState(ApartmentState.STA);
        _thread.Start();
        _ready.Wait(3000);
    }

    public void SetTrailEnabled(bool enabled)
    {
        _trailEnabled = enabled;
        if (_hwnd != IntPtr.Zero) NativeMethods.PostMessage(_hwnd, CmdRefresh, IntPtr.Zero, IntPtr.Zero);
    }

    public void SetHotkey(Mods mods, int vk)
    {
        _hotMods = (int)mods;
        _hotKey = vk;
        if (_hwnd != IntPtr.Zero) NativeMethods.PostMessage(_hwnd, CmdRegister, IntPtr.Zero, IntPtr.Zero);
    }

    private void Run()
    {
        var wc = new NativeMethods.WNDCLASSEX
        {
            cbSize = (uint)Marshal.SizeOf<NativeMethods.WNDCLASSEX>(),
            lpfnWndProc = Marshal.GetFunctionPointerForDelegate(_proc),
            hInstance = NativeMethods.GetModuleHandle(null),
            lpszClassName = ClassName
        };
        NativeMethods.RegisterClassEx(ref wc);
        _hwnd = NativeMethods.CreateWindowEx(0, ClassName, "HyTrail Shell", 0, 0, 0, 0, 0,
            IntPtr.Zero, IntPtr.Zero, wc.hInstance, IntPtr.Zero);

        _taskbarCreated = NativeMethods.RegisterWindowMessage("TaskbarCreated");
        _icon = NativeMethods.LoadImage(IntPtr.Zero, _iconPath, 1 /*IMAGE_ICON*/, 16, 16, 0x10 /*LR_LOADFROMFILE*/);
        if (_icon == IntPtr.Zero)
            _icon = NativeMethods.LoadIcon(IntPtr.Zero, (IntPtr)32512 /*IDI_APPLICATION*/);   // never show a blank tray slot

        AddTrayIcon();
        RegisterHotkey();
        _ready.Set();

        while (NativeMethods.GetMessage(out var msg, IntPtr.Zero, 0, 0) > 0)
        {
            NativeMethods.TranslateMessage(ref msg);
            NativeMethods.DispatchMessage(ref msg);
        }

        NativeMethods.UnregisterHotKey(_hwnd, HotkeyId);
        RemoveTrayIcon();
        if (_icon != IntPtr.Zero) NativeMethods.DestroyIcon(_icon);
        NativeMethods.DestroyWindow(_hwnd);
        _hwnd = IntPtr.Zero;
    }

    private NativeMethods.NOTIFYICONDATA BuildData(uint flags)
    {
        return new NativeMethods.NOTIFYICONDATA
        {
            cbSize = (uint)Marshal.SizeOf<NativeMethods.NOTIFYICONDATA>(),
            hWnd = _hwnd,
            uID = 1,
            uFlags = flags,
            uCallbackMessage = TrayMessage,
            hIcon = _icon,
            szTip = _trailEnabled ? "HyTrail \u2014 on" : "HyTrail \u2014 off",
            szInfo = "",
            szInfoTitle = ""
        };
    }

    private void AddTrayIcon()
    {
        var d = BuildData(NativeMethods.NIF_MESSAGE | NativeMethods.NIF_ICON | NativeMethods.NIF_TIP);
        NativeMethods.Shell_NotifyIcon(NativeMethods.NIM_ADD, ref d);
        d.uVersion = NativeMethods.NOTIFYICON_VERSION_4;
        NativeMethods.Shell_NotifyIcon(NativeMethods.NIM_SETVERSION, ref d);
    }

    private void UpdateTrayIcon()
    {
        var d = BuildData(NativeMethods.NIF_TIP | NativeMethods.NIF_ICON);
        NativeMethods.Shell_NotifyIcon(NativeMethods.NIM_MODIFY, ref d);
    }

    private void RemoveTrayIcon()
    {
        var d = BuildData(0);
        NativeMethods.Shell_NotifyIcon(NativeMethods.NIM_DELETE, ref d);
    }

    private void RegisterHotkey()
    {
        NativeMethods.UnregisterHotKey(_hwnd, HotkeyId);
        if (_hotKey == 0 || _hotMods == 0) { HotkeyRegistered?.Invoke(true); return; }
        bool ok = NativeMethods.RegisterHotKey(_hwnd, HotkeyId, (uint)_hotMods | NativeMethods.MOD_NOREPEAT, (uint)_hotKey);
        HotkeyRegistered?.Invoke(ok);
    }

    private void ShowMenu()
    {
        var menu = NativeMethods.CreatePopupMenu();
        NativeMethods.AppendMenu(menu, NativeMethods.MF_STRING | (_trailEnabled ? NativeMethods.MF_CHECKED : 0),
            (UIntPtr)MenuToggle, "Trail on");
        NativeMethods.AppendMenu(menu, NativeMethods.MF_STRING, (UIntPtr)MenuOpen, "Open HyTrail");
        NativeMethods.AppendMenu(menu, NativeMethods.MF_SEPARATOR, UIntPtr.Zero, null);
        NativeMethods.AppendMenu(menu, NativeMethods.MF_STRING, (UIntPtr)MenuQuit, "Quit");

        NativeMethods.GetCursorPos(out var pt);
        NativeMethods.SetForegroundWindow(_hwnd);   // required so the menu closes when clicking elsewhere
        uint cmd = NativeMethods.TrackPopupMenu(menu,
            NativeMethods.TPM_RETURNCMD | NativeMethods.TPM_RIGHTBUTTON | NativeMethods.TPM_BOTTOMALIGN,
            pt.X, pt.Y, 0, _hwnd, IntPtr.Zero);
        NativeMethods.DestroyMenu(menu);
        NativeMethods.PostMessage(_hwnd, 0, IntPtr.Zero, IntPtr.Zero);   // WM_NULL, per TrackPopupMenu docs

        switch (cmd)
        {
            case MenuToggle: ToggleRequested?.Invoke(); break;
            case MenuOpen: OpenRequested?.Invoke(); break;
            case MenuQuit: QuitRequested?.Invoke(); break;
        }
    }

    private IntPtr WndProcImpl(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
    {
        if (msg == NativeMethods.WM_HOTKEY && wParam.ToInt32() == HotkeyId)
        {
            ToggleRequested?.Invoke();
            return IntPtr.Zero;
        }
        if (msg == TrayMessage)
        {
            // With NOTIFYICON_VERSION_4 the event is in the low word of lParam.
            uint ev = (uint)(lParam.ToInt64() & 0xFFFF);
            if (ev == NativeMethods.WM_LBUTTONUP || ev == NativeMethods.NIN_SELECT)
                OpenRequested?.Invoke();
            else if (ev == NativeMethods.WM_RBUTTONUP || ev == 0x007B /* WM_CONTEXTMENU */)
                ShowMenu();
            return IntPtr.Zero;
        }
        if (msg == CmdRegister) { RegisterHotkey(); return IntPtr.Zero; }
        if (msg == CmdRefresh) { UpdateTrayIcon(); return IntPtr.Zero; }
        if (msg == CmdShutdown) { NativeMethods.PostQuitMessage(0); return IntPtr.Zero; }
        if (_taskbarCreated != 0 && msg == _taskbarCreated)
        {
            AddTrayIcon();   // Explorer restarted
            return IntPtr.Zero;
        }
        return NativeMethods.DefWindowProc(hWnd, msg, wParam, lParam);
    }

    public void Dispose()
    {
        if (_thread == null) return;
        if (_hwnd != IntPtr.Zero) NativeMethods.PostMessage(_hwnd, CmdShutdown, IntPtr.Zero, IntPtr.Zero);
        _thread.Join(1500);
        _thread = null;
    }
}
