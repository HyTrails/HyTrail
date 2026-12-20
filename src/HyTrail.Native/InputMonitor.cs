using System.Diagnostics;
using HyTrail.Core.Settings;

namespace HyTrail.Native;

/// <summary>
/// Low-level keyboard + mouse hooks on a dedicated thread with its own message loop.
///  - Tracks whether the draw hotkey (modifiers) is held ("armed").
///  - Tracks the right mouse button.
///  - While armed, swallows right-button events so the app underneath never sees them.
///  - Reports the "clear" key while armed (and swallows it).
/// Hooks are removed by Windows if the process dies; Dispose also removes them cleanly.
/// </summary>
public sealed class InputMonitor : IDisposable
{
    private readonly NativeMethods.LowLevelProc _kbProc;
    private readonly NativeMethods.LowLevelProc _mouseProc;
    private Thread? _thread;
    private uint _threadId;
    private IntPtr _kbHook, _mouseHook;
    private readonly ManualResetEventSlim _ready = new(false);

    // Written by the hook thread, read by the render thread.
    private volatile bool _armed;
    private volatile bool _rightDown;
    private volatile bool _clearPending;
    private volatile bool _swallowedDown;      // we swallowed the matching button-down
    private long _armedSinceTicks;

    private volatile int _drawMods = (int)(Mods.Ctrl | Mods.Alt);
    private volatile int _clearKey = 0x43;
    private volatile bool _drawEnabled = true;

    // Safety: never keep swallowing the right button for more than this long.
    private const double MaxArmedSeconds = 600;

    public InputMonitor()
    {
        _kbProc = KeyboardProc;
        _mouseProc = MouseProc;
    }

    public bool Armed => _armed;
    public bool RightDown => _rightDown;

    /// <summary>True once per clear-key press.</summary>
    public bool ConsumeClear()
    {
        if (!_clearPending) return false;
        _clearPending = false;
        return true;
    }

    public void Configure(TrailSettings s)
    {
        _drawMods = (int)s.DrawModifiers;
        _clearKey = s.ClearKey;
        _drawEnabled = s.DrawEnabled;
        if (!s.DrawEnabled) { _armed = false; _clearPending = false; }
    }

    public void Start()
    {
        if (_thread != null) return;
        _thread = new Thread(Run) { IsBackground = true, Name = "HyTrail input hooks" };
        _thread.SetApartmentState(ApartmentState.STA);
        _thread.Start();
        _ready.Wait(2000);
    }

    private void Run()
    {
        _threadId = NativeMethods.GetCurrentThreadId();
        var module = NativeMethods.GetModuleHandle(null);
        _kbHook = NativeMethods.SetWindowsHookEx(NativeMethods.WH_KEYBOARD_LL, _kbProc, module, 0);
        _mouseHook = NativeMethods.SetWindowsHookEx(NativeMethods.WH_MOUSE_LL, _mouseProc, module, 0);
        _ready.Set();

        while (NativeMethods.GetMessage(out var msg, IntPtr.Zero, 0, 0) > 0)
        {
            NativeMethods.TranslateMessage(ref msg);
            NativeMethods.DispatchMessage(ref msg);
        }

        if (_kbHook != IntPtr.Zero) NativeMethods.UnhookWindowsHookEx(_kbHook);
        if (_mouseHook != IntPtr.Zero) NativeMethods.UnhookWindowsHookEx(_mouseHook);
        _kbHook = _mouseHook = IntPtr.Zero;
    }

    private static bool Raw(int vk) => (NativeMethods.GetAsyncKeyState(vk) & 0x8000) != 0;

    private static bool IsModifierVk(int vk) =>
        vk is NativeMethods.VK_LSHIFT or NativeMethods.VK_RSHIFT
            or NativeMethods.VK_LCONTROL or NativeMethods.VK_RCONTROL
            or NativeMethods.VK_LMENU or NativeMethods.VK_RMENU
            or NativeMethods.VK_LWIN or NativeMethods.VK_RWIN;

    /// <summary>
    /// True when exactly the configured modifiers are held. Inside a low-level hook the async key state
    /// has not yet been updated for the key being processed, so that key is overridden with its new state.
    /// </summary>
    private bool ModifiersHeld(int eventVk, bool eventIsDown)
    {
        var want = (Mods)_drawMods;
        if (want == Mods.None) return false;

        bool State(int vk) => vk == eventVk ? eventIsDown : Raw(vk);

        bool ctrl = State(NativeMethods.VK_LCONTROL) || State(NativeMethods.VK_RCONTROL);
        bool alt = State(NativeMethods.VK_LMENU) || State(NativeMethods.VK_RMENU);
        bool shift = State(NativeMethods.VK_LSHIFT) || State(NativeMethods.VK_RSHIFT);
        bool win = State(NativeMethods.VK_LWIN) || State(NativeMethods.VK_RWIN);

        return ctrl == want.HasFlag(Mods.Ctrl)
               && alt == want.HasFlag(Mods.Alt)
               && shift == want.HasFlag(Mods.Shift)
               && win == want.HasFlag(Mods.Win);
    }

    private IntPtr KeyboardProc(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0)
        {
            try
            {
                int msg = wParam.ToInt32();
                var kb = System.Runtime.InteropServices.Marshal.PtrToStructure<NativeMethods.KBDLLHOOKSTRUCT>(lParam);
                bool injected = (kb.flags & NativeMethods.LLKHF_INJECTED) != 0;

                if (!injected && _drawEnabled)
                {
                    bool isDown = msg == NativeMethods.WM_KEYDOWN || msg == NativeMethods.WM_SYSKEYDOWN;
                    bool isUp = msg == NativeMethods.WM_KEYUP || msg == NativeMethods.WM_SYSKEYUP;

                    if (isDown || isUp)
                    {
                        int vk = (int)kb.vkCode;
                        bool wasArmed = _armed;
                        bool nowArmed = ModifiersHeld(IsModifierVk(vk) ? vk : -1, isDown);

                        if (nowArmed != wasArmed)
                        {
                            _armed = nowArmed;
                            if (nowArmed) Interlocked.Exchange(ref _armedSinceTicks, Stopwatch.GetTimestamp());
                        }

                        if (isDown && _armed && vk == _clearKey)
                        {
                            _clearPending = true;
                            return (IntPtr)1;   // swallow so the key does not type into the app
                        }
                    }
                }
            }
            catch
            {
                // Never let an exception escape a hook callback.
            }
        }
        return NativeMethods.CallNextHookEx(_kbHook, nCode, wParam, lParam);
    }

    private IntPtr MouseProc(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0)
        {
            try
            {
                int msg = wParam.ToInt32();
                if (msg == NativeMethods.WM_RBUTTONDOWN || msg == NativeMethods.WM_RBUTTONUP)
                {
                    var ms = System.Runtime.InteropServices.Marshal.PtrToStructure<NativeMethods.MSLLHOOKSTRUCT>(lParam);
                    bool injected = (ms.flags & 0x1) != 0;   // LLMHF_INJECTED
                    if (!injected)
                    {
                        // Safety timeout: if we have been "armed" for ages something went wrong.
                        if (_armed)
                        {
                            long since = Interlocked.Read(ref _armedSinceTicks);
                            if (since != 0 && (Stopwatch.GetTimestamp() - since) / (double)Stopwatch.Frequency > MaxArmedSeconds)
                                _armed = false;
                        }

                        if (msg == NativeMethods.WM_RBUTTONDOWN)
                        {
                            if (_armed && _drawEnabled)
                            {
                                _rightDown = true;
                                _swallowedDown = true;
                                return (IntPtr)1;     // swallow: no context menu in the app below
                            }
                        }
                        else // button up
                        {
                            _rightDown = false;
                            if (_swallowedDown)
                            {
                                _swallowedDown = false;
                                return (IntPtr)1;     // swallow the matching up, so the app never sees a lone "up"
                            }
                        }
                    }
                }
            }
            catch
            {
                // Never let an exception escape a hook callback.
            }
        }
        return NativeMethods.CallNextHookEx(_mouseHook, nCode, wParam, lParam);
    }

    public void Dispose()
    {
        if (_thread == null) return;
        // WM_QUIT must be posted to the hook thread specifically.
        PostQuitToThread(_threadId);
        _thread.Join(1000);
        _thread = null;
        _armed = false;
        _rightDown = false;
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool PostThreadMessage(uint threadId, uint msg, IntPtr wParam, IntPtr lParam);

    private static void PostQuitToThread(uint threadId)
    {
        if (threadId != 0) PostThreadMessage(threadId, 0x0012 /* WM_QUIT */, IntPtr.Zero, IntPtr.Zero);
    }
}
