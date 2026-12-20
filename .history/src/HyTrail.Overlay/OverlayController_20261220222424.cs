using System.Diagnostics;
using HyTrail.Core.Engine;
using HyTrail.Core.Rendering;
using HyTrail.Core.Settings;
using HyTrail.Native;
using SkiaSharp;

namespace HyTrail.Overlay;

/// <summary>
/// Owns the overlay window and the render thread.
/// Per frame: read cursor -> update engine / draw session -> render only the dirty region -> present it.
/// When nothing is visible and nothing moves, the loop sleeps, so idle CPU stays near zero.
/// </summary>
public sealed class OverlayController : IDisposable
{
    private const int ActiveFrameMs = 8;     // ~120 fps while something is visible
    private const int IdleFrameMs = 25;      // polling rate while idle
    private const double MonitorPollSeconds = 1.0;
   // private const double TopmostRefreshSeconds = 2.0;

    private readonly SettingsStore _store;
    private readonly InputMonitor _input = new();
    private readonly TrailEngine _engine = new();
    private readonly DrawSession _draw = new();
    private readonly TrailRenderer _renderer = new();
    private readonly StrokeLayer _strokes = new();
    private readonly List<StrokeSegment> _segments = new(64);

    private LayeredSurface? _surface;
    private SKSurface? _skSurface;
    private Thread? _thread;
    private volatile bool _running;

    // Dirty-rect bookkeeping, in screen coordinates.
    private SKRect _prevTrailRect = SKRect.Empty;
    private bool _hadFrame;

    public OverlayController(SettingsStore store)
    {
        _store = store;
    }

    public void Start()
    {
        if (_thread != null) return;
        _input.Configure(_store.Current);
        _store.Changed += OnSettingsChanged;
        _input.Start();
        _running = true;
        _thread = new Thread(Run)
        {
            IsBackground = true,
            Name = "HyTrail render",
            Priority = ThreadPriority.AboveNormal
        };
        _thread.SetApartmentState(ApartmentState.STA);
        _thread.Start();
    }

    private void OnSettingsChanged(TrailSettings s) => _input.Configure(s);

    private void Run()
    {
        var sw = Stopwatch.StartNew();
        double lastMonitorCheck = -10;
        _surface = new LayeredSurface();
        var vs = ScreenInfo.VirtualScreen();
        _surface.Create(vs.X, vs.Y, vs.Width, vs.Height);
        RebuildSkiaSurface();
        _strokes.Configure(vs.X, vs.Y, vs.Width, vs.Height);

        while (_running)
        {
            double now = sw.Elapsed.TotalSeconds;
            var s = _store.Current;

            if (now - lastMonitorCheck >= MonitorPollSeconds)
            {
                lastMonitorCheck = now;
                var v = ScreenInfo.VirtualScreen();
                if (v.X != _surface.X || v.Y != _surface.Y || v.Width != _surface.Width || v.Height != _surface.Height)
                {
                    _surface.Resize(v.X, v.Y, v.Width, v.Height);
                    RebuildSkiaSurface();
                    _strokes.Configure(v.X, v.Y, v.Width, v.Height);   // drops strokes (screen layout changed)
                    _engine.Reset();
                    _prevTrailRect = SKRect.Empty;
                }
            }

            bool busy = Frame(now, s);
            MaintainTopmost(now);
            Thread.Sleep(busy ? ActiveFrameMs : IdleFrameMs);
        }

        _surface?.Hide();
        _skSurface?.Dispose();
        _surface?.Dispose();
        _surface = null;
    }

    private void RebuildSkiaSurface()
    {
        _skSurface?.Dispose();
        var info = new SKImageInfo(_surface!.Width, _surface.Height, SKColorType.Bgra8888, SKAlphaType.Premul);
        _skSurface = SKSurface.Create(info, _surface.BitmapPointer, _surface.Stride);
        _skSurface.Canvas.Clear(SKColors.Transparent);
        _hadFrame = false;
    }

    /// <returns>true if something is (or just was) visible, so the loop should keep its fast cadence.</returns>
    private bool Frame(double now, TrailSettings s)
    {
        var surface = _surface!;
        var (cx, cy) = ScreenInfo.CursorPosition();

        bool armed = _input.Armed && s.DrawEnabled;
        bool pen = armed && _input.RightDown;
        bool clearKey = _input.ConsumeClear();

        // ---- draw mode ----
        _segments.Clear();
        bool hadStrokes = _strokes.TryGetBounds(out var strokeBoundsBefore);
        bool clearLayer = _draw.Update(now, armed, pen, clearKey, cx, cy, s, _segments);

        SKRect dirty = SKRect.Empty;
        float segMargin = (float)(s.DrawWidth + s.Glow * 3.0 + 10.0);

        if (clearLayer && hadStrokes)
        {
            dirty = Union(dirty, strokeBoundsBefore);
            _strokes.Clear();
        }
        foreach (var seg in _segments)
        {
            _strokes.AddSegment(seg, s, now);
            dirty = Union(dirty, new SKRect(
                MathF.Min(seg.X0, seg.X1) - segMargin, MathF.Min(seg.Y0, seg.Y1) - segMargin,
                MathF.Max(seg.X0, seg.X1) + segMargin, MathF.Max(seg.Y0, seg.Y1) + segMargin));
        }

        bool strokesVisible = _strokes.TryGetBounds(out var strokeBounds);
        float strokeAlpha = (float)_draw.Alpha(now, s);
        if (_draw.State == DrawPhase.Fading && strokesVisible)
            dirty = Union(dirty, strokeBounds);   // whole drawing changes opacity each frame

        // ---- trail ----
        bool trailOn = s.Enabled;
        if (trailOn)
        {
            bool emit = !(armed && s.HideTrailWhileArmed);
            _engine.Update(now, cx, cy, s, emit);
        }
        else if (_engine.HasContent || !_prevTrailRect.IsEmpty)
        {
            _engine.Reset();
        }

        SKRect newTrailRect = SKRect.Empty;
        bool hasTrail = trailOn && TrailRenderer.TryGetBounds(_engine, s, out newTrailRect);
        if (!hasTrail) newTrailRect = SKRect.Empty;

        dirty = Union(dirty, _prevTrailRect);
        dirty = Union(dirty, newTrailRect);

        bool anythingVisible = hasTrail || strokesVisible || !_prevTrailRect.IsEmpty;

        // Keep the (fully transparent) window shown while the trail is on or strokes exist.
        // Hiding and re-showing it on every cursor stop/start re-raised it each time,
        // which fights other topmost windows (Task Manager) and makes them flicker.
        bool wantWindow = trailOn || strokesVisible || armed;
        if (wantWindow && !surface.Visible) surface.Show();
        else if (!wantWindow && surface.Visible && !hasTrail && _prevTrailRect.IsEmpty) surface.Hide();

        if (dirty.IsEmpty && _hadFrame)
        {
            _prevTrailRect = newTrailRect;
            return anythingVisible || armed;
        }

        // ---- render into the DIB ----
        var canvas = _skSurface!.Canvas;
        var local = ToSurfaceRect(dirty, surface);
        if (local.Width > 0 && local.Height > 0)
        {
            canvas.Save();
            canvas.ClipRect(SKRect.Create(local.Left, local.Top, local.Width, local.Height));
            canvas.Clear(SKColors.Transparent);
            canvas.Translate(-surface.X, -surface.Y);

            if (strokesVisible) _strokes.DrawTo(canvas, strokeAlpha);
            if (hasTrail) _renderer.Draw(canvas, _engine, s);

            canvas.Restore();
            canvas.Flush();

            if (surface.Visible)
                surface.Present(local.Left, local.Top, local.Right, local.Bottom);
        }

        _prevTrailRect = newTrailRect;
        _hadFrame = true;
        return anythingVisible || armed;
    }

    // ---- keeping the overlay above other windows, without fighting them ----
    private IntPtr _lastForeground;
    private double _raiseAt = -1, _raiseBlockedUntil;
    private readonly Queue<double> _raiseTimes = new();

    /// <summary>
    /// Raise the overlay ONCE shortly after the focused window changes. Never on a timer: constant
    /// re-raising fights other topmost windows such as Task Manager. If a fight starts anyway, back off.
    /// </summary>
    private void MaintainTopmost(double now)
    {
        if (_surface is not { Visible: true }) return;

        var fg = ScreenInfo.ForegroundWindow();
        if (fg != _lastForeground)
        {
            _lastForeground = fg;
            _raiseAt = now + 0.15;
        }

        if (_raiseAt < 0 || now < _raiseAt) return;
        _raiseAt = -1;
        if (now < _raiseBlockedUntil) return;

        while (_raiseTimes.Count > 0 && now - _raiseTimes.Peek() > 10) _raiseTimes.Dequeue();
        if (_raiseTimes.Count >= 3)            // 3 raises in 10 s: something keeps taking the top spot back
        {
            _raiseBlockedUntil = now + 30;
            _raiseTimes.Clear();
            return;
        }

        _raiseTimes.Enqueue(now);
        _surface.BringToTop();
    }

    private static SKRect Union(SKRect a, SKRect b)
    {
        if (a.IsEmpty) return b;
        if (b.IsEmpty) return a;
        return SKRect.Union(a, b);
    }

    private static SKRectI ToSurfaceRect(SKRect screenRect, LayeredSurface surface)
    {
        if (screenRect.IsEmpty) return SKRectI.Empty;
        int l = (int)MathF.Floor(screenRect.Left) - surface.X - 1;
        int t = (int)MathF.Floor(screenRect.Top) - surface.Y - 1;
        int r = (int)MathF.Ceiling(screenRect.Right) - surface.X + 1;
        int b = (int)MathF.Ceiling(screenRect.Bottom) - surface.Y + 1;
        l = Math.Clamp(l, 0, surface.Width); r = Math.Clamp(r, 0, surface.Width);
        t = Math.Clamp(t, 0, surface.Height); b = Math.Clamp(b, 0, surface.Height);
        return new SKRectI(l, t, r, b);
    }

    public void Dispose()
    {
        _store.Changed -= OnSettingsChanged;
        _running = false;
        _thread?.Join(1500);
        _thread = null;
        _input.Dispose();
        _renderer.Dispose();
        _strokes.Dispose();
    }
}
