using HyTrail.Core.Settings;

namespace HyTrail.Core.Engine;

public readonly record struct StrokeSegment(float X0, float Y0, float X1, float Y1, double Distance);

public enum DrawPhase
{
    Idle,
    Armed,
    Fading
}

/// <summary>
/// Draw-mode state machine.
/// Armed = draw hotkey held. Pen down = right mouse button held while armed.
/// Releasing the hotkey fades the strokes out (or clears them instantly, per settings).
/// </summary>
public sealed class DrawSession
{
    private bool _penWasDown;
    private float _lastX, _lastY;
    private double _strokeDistance;
    private double _fadeStart;

    public DrawPhase State { get; private set; } = DrawPhase.Idle;
    public bool HasStrokes { get; private set; }

    public static double FadeDuration(TrailSettings s) => 0.35 + s.Linger;

    /// <summary>1 while armed, fading to 0 after release.</summary>
    public double Alpha(double now, TrailSettings s)
    {
        if (State != DrawPhase.Fading) return 1.0;
        double t = (now - _fadeStart) / FadeDuration(s);
        return Math.Clamp(1.0 - t, 0.0, 1.0);
    }

    /// <summary>
    /// Advances the state machine. New segments are appended to <paramref name="segments"/>.
    /// Returns true when the stroke layer must be cleared BEFORE drawing those segments.
    /// </summary>
    public bool Update(
        double now, bool armed, bool penDown, bool clearPressed,
        double cx, double cy, TrailSettings s, List<StrokeSegment> segments)
    {
        bool clear = false;
        armed &= s.DrawEnabled;

        if (armed)
        {
            if (State == DrawPhase.Fading) clear = true;          // a new session replaces fading strokes
            if (clearPressed && HasStrokes) clear = true;
            State = DrawPhase.Armed;
            if (clear) HasStrokes = false;

            if (penDown)
            {
                float x = (float)cx, y = (float)cy;
                if (!_penWasDown)
                {
                    _lastX = x; _lastY = y; _strokeDistance = 0;
                    segments.Add(new StrokeSegment(x, y, x, y, 0));   // a dot, so a click draws something
                    HasStrokes = true;
                }
                else
                {
                    float dx = x - _lastX, dy = y - _lastY;
                    float d = MathF.Sqrt(dx * dx + dy * dy);
                    if (d >= 1.0f)
                    {
                        _strokeDistance += d;
                        segments.Add(new StrokeSegment(_lastX, _lastY, x, y, _strokeDistance));
                        _lastX = x; _lastY = y;
                        HasStrokes = true;
                    }
                }
            }
            _penWasDown = penDown;
        }
        else
        {
            _penWasDown = false;
            if (State == DrawPhase.Armed)
            {
                if (HasStrokes && s.DrawFadeOnRelease)
                {
                    State = DrawPhase.Fading;
                    _fadeStart = now;
                }
                else
                {
                    if (HasStrokes) clear = true;
                    HasStrokes = false;
                    State = DrawPhase.Idle;
                }
            }
            else if (State == DrawPhase.Fading && now - _fadeStart >= FadeDuration(s))
            {
                clear = true;
                HasStrokes = false;
                State = DrawPhase.Idle;
            }
        }
        return clear;
    }
}
