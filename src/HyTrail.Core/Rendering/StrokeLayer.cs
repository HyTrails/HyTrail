using HyTrail.Core.Engine;
using HyTrail.Core.Settings;
using SkiaSharp;

namespace HyTrail.Core.Rendering;

/// <summary>
/// Cached bitmap that holds finished draw-mode strokes (virtual-screen sized).
/// New segments are baked in incrementally, so a long drawing costs the same per frame as a short one.
/// The bitmap is released when the strokes are cleared.
/// </summary>
public sealed class StrokeLayer : IDisposable
{
    private SKBitmap? _bmp;
    private SKCanvas? _canvas;
    private int _originX, _originY, _w, _h;
    private float _minX, _minY, _maxX, _maxY;
    private bool _has;

    private readonly SKPaint _core = new()
    {
        Style = SKPaintStyle.Stroke,
        StrokeCap = SKStrokeCap.Round,
        IsAntialias = true
    };

    public bool HasContent => _has;

    /// <summary>Set the virtual-screen rectangle (pixels). Drops existing strokes if it changed.</summary>
    public void Configure(int originX, int originY, int width, int height)
    {
        if (originX == _originX && originY == _originY && width == _w && height == _h) return;
        Clear();
        _originX = originX; _originY = originY; _w = width; _h = height;
    }

    public void Clear()
    {
        _canvas?.Dispose();
        _bmp?.Dispose();
        _canvas = null;
        _bmp = null;
        _has = false;
    }

    private void EnsureBitmap()
    {
        if (_bmp != null || _w <= 0 || _h <= 0) return;
        _bmp = new SKBitmap(new SKImageInfo(_w, _h, SKColorType.Bgra8888, SKAlphaType.Premul));
        _bmp.Erase(SKColors.Transparent);
        _canvas = new SKCanvas(_bmp);
    }

    public void AddSegment(StrokeSegment seg, TrailSettings s, double time)
    {
        EnsureBitmap();
        if (_canvas == null) return;

        float x0 = seg.X0 - _originX, y0 = seg.Y0 - _originY;
        float x1 = seg.X1 - _originX, y1 = seg.Y1 - _originY;
        float width = (float)s.DrawWidth;
        float glow = (float)s.Glow;
        var color = Palette.StrokeColor(s, seg.Distance, time);

        float m = width + glow * 3f + 6f;
        var region = new SKRect(
            MathF.Min(x0, x1) - m, MathF.Min(y0, y1) - m,
            MathF.Max(x0, x1) + m, MathF.Max(y0, y1) + m);

        // 1) Glow goes UNDER everything already drawn (DstOver), so it never tints earlier cores.
        if (glow > 0.2f)
        {
            using var filter = SKImageFilter.CreateBlur(glow * 0.8f, glow * 0.8f);
            using var layer = new SKPaint { BlendMode = SKBlendMode.DstOver, ImageFilter = filter };
            _canvas.SaveLayer(region, layer);
            _core.Color = new SKColor(color.R, color.G, color.B, 150);
            _core.StrokeWidth = width + glow * 1.4f;
            _canvas.DrawLine(x0, y0, x1, y1, _core);
            _canvas.Restore();
        }

        // 2) Opaque core on top.
        var c = color.MixWhite(0.35);
        _core.Color = new SKColor(c.R, c.G, c.B, 255);
        _core.StrokeWidth = width;
        _canvas.DrawLine(x0, y0, x1, y1, _core);

        // Track bounds in screen coordinates.
        float sx0 = MathF.Min(seg.X0, seg.X1) - m, sy0 = MathF.Min(seg.Y0, seg.Y1) - m;
        float sx1 = MathF.Max(seg.X0, seg.X1) + m, sy1 = MathF.Max(seg.Y0, seg.Y1) + m;
        if (!_has)
        {
            _minX = sx0; _minY = sy0; _maxX = sx1; _maxY = sy1;
            _has = true;
        }
        else
        {
            _minX = MathF.Min(_minX, sx0); _minY = MathF.Min(_minY, sy0);
            _maxX = MathF.Max(_maxX, sx1); _maxY = MathF.Max(_maxY, sy1);
        }
    }

    /// <summary>Union of everything drawn so far, in screen coordinates.</summary>
    public bool TryGetBounds(out SKRect bounds)
    {
        bounds = _has ? new SKRect(_minX, _minY, _maxX, _maxY) : SKRect.Empty;
        return _has;
    }

    /// <summary>Composite onto a canvas that uses screen coordinates (already translated by the caller).</summary>
    public void DrawTo(SKCanvas canvas, float alpha)
    {
        if (_bmp == null || !_has) return;
        if (alpha >= 0.999f)
        {
            canvas.DrawBitmap(_bmp, _originX, _originY);
            return;
        }
        using var p = new SKPaint { Color = new SKColor(255, 255, 255, (byte)Math.Clamp(alpha * 255f, 0f, 255f)) };
        canvas.DrawBitmap(_bmp, _originX, _originY, p);
    }

    public void Dispose()
    {
        Clear();
        _core.Dispose();
    }
}
