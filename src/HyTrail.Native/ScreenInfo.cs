namespace HyTrail.Native;

public static class ScreenInfo
{
    /// <summary>Virtual screen (all monitors) in physical pixels. Requires per-monitor DPI awareness.</summary>
    public static (int X, int Y, int Width, int Height) VirtualScreen()
    {
        int x = NativeMethods.GetSystemMetrics(NativeMethods.SM_XVIRTUALSCREEN);
        int y = NativeMethods.GetSystemMetrics(NativeMethods.SM_YVIRTUALSCREEN);
        int w = NativeMethods.GetSystemMetrics(NativeMethods.SM_CXVIRTUALSCREEN);
        int h = NativeMethods.GetSystemMetrics(NativeMethods.SM_CYVIRTUALSCREEN);
        return (x, y, Math.Max(1, w), Math.Max(1, h));
    }

    public static (int X, int Y) CursorPosition()
    {
        NativeMethods.GetCursorPos(out var p);
        return (p.X, p.Y);
    }

    /// <summary>Call once at startup, before any window is created.</summary>
    public static void EnablePerMonitorDpi() =>
        NativeMethods.SetProcessDpiAwarenessContext(NativeMethods.DPI_PER_MONITOR_AWARE_V2);

    public static void BeginHighResTimer() => NativeMethods.timeBeginPeriod(1);
    public static void EndHighResTimer() => NativeMethods.timeEndPeriod(1);
}
