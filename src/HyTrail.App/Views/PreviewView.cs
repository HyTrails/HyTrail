using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using HyTrail.Core.Engine;
using HyTrail.Core.Rendering;
using HyTrail.Core.Settings;
using SkiaSharp;

namespace HyTrail.Ui.Views;

/// <summary>
/// Live preview. Uses the same TrailEngine + TrailRenderer as the real overlay, driven by an
/// animated fake cursor. Skia draws straight into a WPF WriteableBitmap (no extra packages).
/// Only runs while visible, so a window hidden to the tray costs nothing.
/// </summary>
public sealed class PreviewView : FrameworkElement
{
    private readonly TrailEngine _engine = new();
    private readonly TrailRenderer _renderer = new();
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private WriteableBitmap? _bitmap;
    private long _lastCycle = -1;

    public SettingsStore? Store { get; set; }

    public PreviewView()
    {
        IsVisibleChanged += (_, e) =>
        {
            CompositionTarget.Rendering -= OnRendering;
            if (e.NewValue is true) CompositionTarget.Rendering += OnRendering;
        };
        Unloaded += (_, _) => CompositionTarget.Rendering -= OnRendering;
    }

    private void OnRendering(object? sender, EventArgs e)
    {
        var store = Store;
        double w = ActualWidth, h = ActualHeight;
        if (store == null || w < 2 || h < 2) return;

        var dpi = VisualTreeHelper.GetDpi(this);
        int pw = Math.Max(1, (int)Math.Round(w * dpi.DpiScaleX));
        int ph = Math.Max(1, (int)Math.Round(h * dpi.DpiScaleY));

        if (_bitmap == null || _bitmap.PixelWidth != pw || _bitmap.PixelHeight != ph)
        {
            _bitmap = new WriteableBitmap(pw, ph, 96 * dpi.DpiScaleX, 96 * dpi.DpiScaleY, PixelFormats.Pbgra32, null);
            InvalidateVisual();   // OnRender must pick up the new bitmap
        }

        _bitmap.Lock();
        try
        {
            var info = new SKImageInfo(pw, ph, SKColorType.Bgra8888, SKAlphaType.Premul);
            using var surface = SKSurface.Create(info, _bitmap.BackBuffer, _bitmap.BackBufferStride);
            DrawScene(surface.Canvas, pw, ph, store.Current);
            surface.Canvas.Flush();
            _bitmap.AddDirtyRect(new Int32Rect(0, 0, pw, ph));
        }
        finally
        {
            _bitmap.Unlock();
        }
    }

    protected override void OnRender(DrawingContext dc)
    {
        if (_bitmap != null)
            dc.DrawImage(_bitmap, new Rect(0, 0, ActualWidth, ActualHeight));
    }

    private void DrawScene(SKCanvas canvas, int pw, int ph, TrailSettings s)
    {
        canvas.Clear(new SKColor(0x0B, 0x0D, 0x12));
        float w = pw, h = ph;
        double t = _clock.Elapsed.TotalSeconds;

        // Fake cursor: sweeps along an arc, then rests so the trail can fade out.
        const double period = 2.8;
        long cycle = (long)(t / period);
        double u = (t % period) / period;
        if (cycle != _lastCycle)
        {
            _lastCycle = cycle;
            _engine.Reset();
        }
        double v = Math.Min(u / 0.72, 1.0);
        v = v * v * (3 - 2 * v);                         // smoothstep

        // Quadratic Bezier from lower-left, over the top, to the right.
        double p0x = 0.12 * w, p0y = 0.82 * h;
        double p1x = 0.50 * w, p1y = -0.10 * h;
        double p2x = 0.88 * w, p2y = 0.28 * h;
        double x = (1 - v) * (1 - v) * p0x + 2 * (1 - v) * v * p1x + v * v * p2x;
        double y = (1 - v) * (1 - v) * p0y + 2 * (1 - v) * v * p1y + v * v * p2y;

        // Preview always shows the trail, even if the master switch is off.
        _engine.Update(t, x, y, s);
        _renderer.Draw(canvas, _engine, s);
        DrawArrow(canvas, (float)x, (float)y);
    }

    private static void DrawArrow(SKCanvas canvas, float x, float y)
    {
        using var path = new SKPath();
        path.MoveTo(x, y);
        path.LineTo(x, y + 17);
        path.LineTo(x + 4.5f, y + 13);
        path.LineTo(x + 7.5f, y + 19.5f);
        path.LineTo(x + 10f, y + 18.4f);
        path.LineTo(x + 7f, y + 12f);
        path.LineTo(x + 12.5f, y + 12f);
        path.Close();

        using var fill = new SKPaint { Color = SKColors.White, IsAntialias = true, Style = SKPaintStyle.Fill };
        using var edge = new SKPaint
        {
            Color = new SKColor(0, 0, 0, 220), IsAntialias = true,
            Style = SKPaintStyle.Stroke, StrokeWidth = 1.4f, StrokeJoin = SKStrokeJoin.Round
        };
        canvas.DrawPath(path, edge);
        canvas.DrawPath(path, fill);
    }
}
