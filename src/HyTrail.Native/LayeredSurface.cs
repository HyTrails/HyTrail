using System.Runtime.InteropServices;

namespace HyTrail.Native;

/// <summary>
/// A click-through, always-on-top, per-pixel-alpha window covering the virtual screen.
/// Content is a 32-bit premultiplied BGRA DIB section that the renderer draws into
/// (BitmapPointer), then Present() pushes it to the screen with UpdateLayeredWindow.
/// </summary>
public sealed class LayeredSurface : IDisposable
{
    private const string ClassName = "HyTrailOverlayWindow";
    // WM_NCHITTEST (0x0084) -> HTTRANSPARENT (-1): mouse input always falls through to the window below.
    private static readonly NativeMethods.WndProc StaticProc = (h, m, w, l) =>
        m == 0x0084 ? (IntPtr)(-1) : NativeMethods.DefWindowProc(h, m, w, l);
    private static bool _classRegistered;

    private IntPtr _hwnd, _memDc, _dib, _oldBitmap;
    private int _x, _y, _w, _h;
    private bool _visible;

    public int X => _x;
    public int Y => _y;
    public int Width => _w;
    public int Height => _h;
    public IntPtr BitmapPointer { get; private set; }
    public int Stride => _w * 4;
    public bool Visible => _visible;

    public void Create(int x, int y, int width, int height)
    {
        EnsureClass();
        _hwnd = NativeMethods.CreateWindowEx(
            NativeMethods.WS_EX_LAYERED | NativeMethods.WS_EX_TRANSPARENT | NativeMethods.WS_EX_TOPMOST |
            NativeMethods.WS_EX_TOOLWINDOW | NativeMethods.WS_EX_NOACTIVATE,
            ClassName, "HyTrail Overlay", NativeMethods.WS_POPUP,
            x, y, width, height, IntPtr.Zero, IntPtr.Zero, NativeMethods.GetModuleHandle(null), IntPtr.Zero);
        if (_hwnd == IntPtr.Zero)
            throw new InvalidOperationException("Could not create the overlay window (error " + Marshal.GetLastWin32Error() + ").");
        Resize(x, y, width, height);
    }

    private static void EnsureClass()
    {
        if (_classRegistered) return;
        var wc = new NativeMethods.WNDCLASSEX
        {
            cbSize = (uint)Marshal.SizeOf<NativeMethods.WNDCLASSEX>(),
            lpfnWndProc = Marshal.GetFunctionPointerForDelegate(StaticProc),
            hInstance = NativeMethods.GetModuleHandle(null),
            lpszClassName = ClassName
        };
        NativeMethods.RegisterClassEx(ref wc);
        _classRegistered = true;
    }

    /// <summary>(Re)allocate the backing bitmap. Clears it to fully transparent.</summary>
    public void Resize(int x, int y, int width, int height)
    {
        _x = x; _y = y; _w = Math.Max(1, width); _h = Math.Max(1, height);
        FreeBitmap();

        var screenDc = NativeMethods.GetDC(IntPtr.Zero);
        try
        {
            _memDc = NativeMethods.CreateCompatibleDC(screenDc);
            var bmi = new NativeMethods.BITMAPINFOHEADER
            {
                biSize = (uint)Marshal.SizeOf<NativeMethods.BITMAPINFOHEADER>(),
                biWidth = _w,
                biHeight = -_h,            // top-down
                biPlanes = 1,
                biBitCount = 32,
                biCompression = 0          // BI_RGB
            };
            _dib = NativeMethods.CreateDIBSection(screenDc, ref bmi, 0, out var bits, IntPtr.Zero, 0);
            if (_dib == IntPtr.Zero) throw new InvalidOperationException("CreateDIBSection failed.");
            BitmapPointer = bits;
            _oldBitmap = NativeMethods.SelectObject(_memDc, _dib);
        }
        finally
        {
            NativeMethods.ReleaseDC(IntPtr.Zero, screenDc);
        }

        NativeMethods.SetWindowPos(_hwnd, NativeMethods.HWND_TOPMOST, _x, _y, _w, _h,
            NativeMethods.SWP_NOACTIVATE | (_visible ? NativeMethods.SWP_SHOWWINDOW : 0));
    }

    /// <summary>
    /// Process this window's pending Windows messages. The overlay window belongs to the thread that created it,
    /// so that thread MUST keep pumping messages, or Windows flags it "Not responding" and ghosts it white.
    /// </summary>
    public void PumpMessages()
    {
        while (NativeMethods.PeekMessage(out var msg, IntPtr.Zero, 0, 0, NativeMethods.PM_REMOVE))
        {
            NativeMethods.TranslateMessage(ref msg);
            NativeMethods.DispatchMessage(ref msg);
        }
    }

    public void Clear()
    {
        if (BitmapPointer == IntPtr.Zero) return;
        unsafe { new Span<byte>((void*)BitmapPointer, _w * _h * 4).Clear(); }
    }

    public void Show()
    {
        if (_visible || _hwnd == IntPtr.Zero) return;
        NativeMethods.ShowWindow(_hwnd, NativeMethods.SW_SHOWNOACTIVATE);
        NativeMethods.SetWindowPos(_hwnd, NativeMethods.HWND_TOPMOST, _x, _y, _w, _h,
            NativeMethods.SWP_NOACTIVATE | NativeMethods.SWP_SHOWWINDOW);
        _visible = true;
    }

    public void Hide()
    {
        if (!_visible || _hwnd == IntPtr.Zero) return;
        NativeMethods.ShowWindow(_hwnd, NativeMethods.SW_HIDE);
        _visible = false;
    }

    /// <summary>Re-assert the topmost position (full-screen apps and the taskbar can steal it).</summary>
    public void BringToTop()
    {
        if (!_visible || _hwnd == IntPtr.Zero) return;
        NativeMethods.SetWindowPos(_hwnd, NativeMethods.HWND_TOPMOST, 0, 0, 0, 0,
            NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOACTIVATE);
    }

    /// <summary>Push the whole bitmap to the screen. The bitmap must contain PREMULTIPLIED alpha.</summary>
    public void Present() => Present(0, 0, _w, _h);

    /// <summary>Push only a dirty rectangle (surface coordinates) to the screen.</summary>
    public unsafe void Present(int left, int top, int right, int bottom)
    {
        if (!_visible || _hwnd == IntPtr.Zero || _memDc == IntPtr.Zero) return;

        left = Math.Clamp(left, 0, _w); right = Math.Clamp(right, 0, _w);
        top = Math.Clamp(top, 0, _h); bottom = Math.Clamp(bottom, 0, _h);
        if (right <= left || bottom <= top) return;

        var dst = new NativeMethods.POINT { X = _x, Y = _y };
        var size = new NativeMethods.SIZE { CX = _w, CY = _h };
        var src = new NativeMethods.POINT { X = 0, Y = 0 };
        var blend = new NativeMethods.BLENDFUNCTION
        {
            BlendOp = NativeMethods.AC_SRC_OVER,
            SourceConstantAlpha = 255,
            AlphaFormat = NativeMethods.AC_SRC_ALPHA
        };
        var dirty = new NativeMethods.RECT { Left = left, Top = top, Right = right, Bottom = bottom };

        var info = new NativeMethods.UPDATELAYEREDWINDOWINFO
        {
            cbSize = (uint)sizeof(NativeMethods.UPDATELAYEREDWINDOWINFO),
            hdcDst = IntPtr.Zero,
            pptDst = &dst,
            psize = &size,
            hdcSrc = _memDc,
            pptSrc = &src,
            crKey = 0,
            pblend = &blend,
            dwFlags = NativeMethods.ULW_ALPHA,
            prcDirty = &dirty
        };
        NativeMethods.UpdateLayeredWindowIndirect(_hwnd, &info);
    }

    private void FreeBitmap()
    {
        if (_memDc != IntPtr.Zero)
        {
            if (_oldBitmap != IntPtr.Zero) NativeMethods.SelectObject(_memDc, _oldBitmap);
            NativeMethods.DeleteDC(_memDc);
            _memDc = IntPtr.Zero;
        }
        if (_dib != IntPtr.Zero)
        {
            NativeMethods.DeleteObject(_dib);
            _dib = IntPtr.Zero;
        }
        _oldBitmap = IntPtr.Zero;
        BitmapPointer = IntPtr.Zero;
    }

    public void Dispose()
    {
        FreeBitmap();
        if (_hwnd != IntPtr.Zero)
        {
            NativeMethods.DestroyWindow(_hwnd);
            _hwnd = IntPtr.Zero;
        }
    }
}
