using HyTrail.Core.Settings;

namespace HyTrail.Core.Engine;

public static class Palette
{
    /// <summary>Color along the live trail. u = 0 at the head, 1 at the tail.</summary>
    public static Rgb ColorAt(TrailSettings s, double u, double time)
    {
        u = Math.Clamp(u, 0, 1);
        switch (s.ColorMode)
        {
            case ColorMode.Solid:
                return s.Color1;
            case ColorMode.Gradient:
                return u < 0.5
                    ? Rgb.Lerp(s.Color1, s.Color2, u * 2)
                    : Rgb.Lerp(s.Color2, s.Color3, (u - 0.5) * 2);
            default:
                return Rgb.FromHsv(time * s.RainbowSpeed + u * 0.35, 0.85, 1.0);
        }
    }

    /// <summary>Color of a drawn stroke, based on the distance drawn so far.</summary>
    public static Rgb StrokeColor(TrailSettings s, double distance, double time)
    {
        switch (s.ColorMode)
        {
            case ColorMode.Solid:
                return s.Color1;
            case ColorMode.Gradient:
            {
                double tri = Math.Abs((distance / 500.0) % 2.0 - 1.0); // 1..0..1 ping-pong
                return ColorAt(s, tri, time);
            }
            default:
                return Rgb.FromHsv(distance / 800.0 + time * s.RainbowSpeed * 0.2, 0.85, 1.0);
        }
    }
}
