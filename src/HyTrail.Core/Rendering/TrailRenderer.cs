using HyTrail.Core.Engine;
using HyTrail.Core.Settings;
using SkiaSharp;

namespace HyTrail.Core.Rendering;

/// <summary>
/// Draws the live trail (glow layers, crisp core, white-hot inner line, sparks) with SkiaSharp.
/// The overlay and the settings preview both use this class, so what you see in the preview
/// is what appears on screen.
/// </summary>
public sealed class TrailRenderer : IDisposable
{
    private struct Seg
    {
        public float X0, Y0, X1, Y1, Width, Alpha;
        public Rgb Color;
    }

    private readonly List<Seg> _segs = new(256);

    // Per-segment strokes use Src blending, so overlapping round caps of neighbouring segments
    // replace each other instead of piling up alpha (which would make visible beads).
    private readonly SKPaint _stroke = new()
    {
        Style = SKPaintStyle.Stroke,
        StrokeCap = SKStrokeCap.Round,
        IsAntialias = true,
        BlendMode = SKBlendMode.Src
    };

    private readonly SKPaint _fill = new() { Style = SKPaintStyle.Fill, IsAntialias = true };

    public static float Margin(TrailSettings s) =>
        (float)(s.Width + s.Glow * 3.0 + 8.0 + (s.HighContrast ? 4.0 : 0.0));

    /// <summary>Region (in the same coordinates as the engine) that the trail and sparks may touch.</summary>
    public static bool TryGetBounds(TrailEngine e, TrailSettings s, out SKRect bounds)
    {
        bounds = SKRect.Empty;
        var pts = e.Points;
        var sparks = e.SparkList;
        if (pts.Count < 2 && sparks.Count == 0) return false;

        float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
        for (int i = 0; i < pts.Count; i++)
        {
            var p = pts[i];
            if (p.X < minX) minX = p.X;
            if (p.Y < minY) minY = p.Y;
            if (p.X > maxX) maxX = p.X;
            if (p.Y > maxY) maxY = p.Y;
        }
        for (int i = 0; i < sparks.Count; i++)
        {
            var p = sparks[i];
            if (p.X < minX) minX = p.X;
            if (p.Y < minY) minY = p.Y;
            if (p.X > maxX) maxX = p.X;
            if (p.Y > maxY) maxY = p.Y;
        }
        float m = Margin(s);
        bounds = new SKRect(minX - m, minY - m, maxX + m, maxY + m);
        return true;
    }

    public void Draw(SKCanvas canvas, TrailEngine e, TrailSettings s)
    {
        if (!TryGetBounds(e, s, out var bounds)) return;
        if (e.Points.Count >= 2) DrawTrail(canvas, e, s, bounds);
        if (e.SparkList.Count > 0) DrawSparks(canvas, e, s);
    }

    private void BuildSegments(TrailEngine e, TrailSettings s)
    {
        _segs.Clear();
        var pts = e.Points;
        int n = pts.Count;
        double total = 0;
        for (int i = 1; i < n; i++) total += Dist(pts[i - 1], pts[i]);
        if (total < 0.5) return;

        double now = e.Now;
        double maxAge = TrailEngine.MaxAge(s);
        double acc = 0;
        for (int i = n - 1; i > 0; i--)
        {
            var a = pts[i - 1];
            var b = pts[i];
            double d = Dist(a, b);
            double u = Math.Clamp((acc + d * 0.5) / total, 0, 1);
            acc += d;

            double age = now - (a.Time + b.Time) * 0.5;
            double alpha = 1.0 - Math.Clamp(age / maxAge, 0, 1);
            alpha *= 1.0 - Math.Pow(u, 1.5);
            alpha *= s.Opacity;

            _segs.Add(new Seg
            {
                X0 = a.X, Y0 = a.Y, X1 = b.X, Y1 = b.Y,
                Width = (float)Math.Max(0.6, s.Width * (1.0 - u * s.Taper)),
                Alpha = (float)Math.Clamp(alpha, 0, 1),
                Color = Palette.ColorAt(s, u, now)
            });
        }
    }

    private void DrawTrail(SKCanvas canvas, TrailEngine e, TrailSettings s, SKRect bounds)
    {
        BuildSegments(e, s);
        if (_segs.Count == 0) return;

        float glow = (float)s.Glow;
        if (glow > 0.2f)
        {
            Pass(canvas, bounds, 1.0f, glow * 1.6f, 0.0, 0.85f, glow * 0.9f, SKBlendMode.Plus, false);
            Pass(canvas, bounds, 1.5f, glow * 0.3f, 0.1, 0.9f, MathF.Max(0.8f, glow * 0.35f), SKBlendMode.Plus, false);
        }
        if (s.HighContrast)
            Pass(canvas, bounds, 1.0f, 4.0f, 0.0, 0.75f, 0f, SKBlendMode.SrcOver, true);

        Pass(canvas, bounds, 1.0f, 0f, 0.20, 1.0f, 0f, SKBlendMode.SrcOver, false);   // colored core
        Pass(canvas, bounds, 0.45f, 0f, 0.85, 1.0f, 0f, SKBlendMode.SrcOver, false);  // white-hot center
    }

    private void Pass(
        SKCanvas canvas, SKRect bounds, float widthMul, float widthAdd,
        double whiteMix, float alphaMul, float blur, SKBlendMode layerBlend, bool black)
    {
        using var layerPaint = new SKPaint { BlendMode = layerBlend, IsAntialias = true };
        SKImageFilter? filter = null;
        if (blur > 0.1f)
        {
            filter = SKImageFilter.CreateBlur(blur, blur);
            layerPaint.ImageFilter = filter;
        }

        canvas.SaveLayer(bounds, layerPaint);
        // Draw from the tail to the head so the head wins where caps overlap.
        for (int i = _segs.Count - 1; i >= 0; i--)
        {
            var sg = _segs[i];
            var c = black ? Rgb.Black : sg.Color.MixWhite(whiteMix);
            byte a = (byte)Math.Clamp((int)Math.Round(sg.Alpha * alphaMul * 255f), 0, 255);
            if (a == 0) continue;
            _stroke.Color = new SKColor(c.R, c.G, c.B, a);
            _stroke.StrokeWidth = sg.Width * widthMul + widthAdd;
            canvas.DrawLine(sg.X0, sg.Y0, sg.X1, sg.Y1, _stroke);
        }
        canvas.Restore();
        filter?.Dispose();
    }

    private void DrawSparks(SKCanvas canvas, TrailEngine e, TrailSettings s)
    {
        _fill.BlendMode = SKBlendMode.Plus;
        var sparks = e.SparkList;
        for (int i = 0; i < sparks.Count; i++)
        {
            var sp = sparks[i];
            float f = sp.Age / sp.Life;
            float fade = (1f - f) * (float)s.Opacity;
            var c = Palette.ColorAt(s, sp.U, e.Now).MixWhite(0.5);
            float r = sp.Size * (1f - f * 0.4f);

            _fill.Color = new SKColor(c.R, c.G, c.B, (byte)(fade * 70));
            canvas.DrawCircle(sp.X, sp.Y, r * 3f, _fill);
            _fill.Color = new SKColor(c.R, c.G, c.B, (byte)(fade * 255));
            canvas.DrawCircle(sp.X, sp.Y, r, _fill);
        }
    }

    private static double Dist(TrailPoint a, TrailPoint b)
    {
        double dx = a.X - b.X, dy = a.Y - b.Y;
        return Math.Sqrt(dx * dx + dy * dy);
    }

    public void Dispose()
    {
        _stroke.Dispose();
        _fill.Dispose();
    }
}
