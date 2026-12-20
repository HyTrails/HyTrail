using HyTrail.Core.Settings;

namespace HyTrail.Core.Engine;

public readonly record struct TrailPoint(float X, float Y, double Time);

public struct Spark
{
    public float X, Y, VX, VY;
    public float Age, Life, Size;
    public float U; // 0..1 position used to pick a color
}

/// <summary>
/// Pure trail logic: smoothing, aging, length trimming and sparks.
/// No UI and no Win32; the overlay and the preview both feed it a cursor position.
/// </summary>
public sealed class TrailEngine
{
    private const int MaxSparks = 120;

    private readonly List<TrailPoint> _points = new(256);
    private readonly List<Spark> _sparks = new(128);

    private bool _hasHead;
    private double _hx, _hy;
    private double _lastTime;
    private float _lastAddX, _lastAddY;
    private double _sparkCarry;

    public IReadOnlyList<TrailPoint> Points => _points;
    public IReadOnlyList<Spark> SparkList => _sparks;
    public double Now { get; private set; }
    public double HeadX => _hx;
    public double HeadY => _hy;
    public bool HasContent => _points.Count >= 2 || _sparks.Count > 0;

    public void Reset()
    {
        _points.Clear();
        _sparks.Clear();
        _hasHead = false;
        _sparkCarry = 0;
    }

    /// <param name="emit">When false the trail keeps aging but no new points are added (draw mode armed).</param>
    public void Update(double now, double cx, double cy, TrailSettings s, bool emit = true)
    {
        double dt = _hasHead ? Math.Clamp(now - _lastTime, 0.001, 0.1) : 0.016;
        _lastTime = now;
        Now = now;

        if (!_hasHead)
        {
            _hx = cx; _hy = cy;
            _lastAddX = (float)cx; _lastAddY = (float)cy;
            _hasHead = true;
        }

        double jump = Math.Sqrt((cx - _hx) * (cx - _hx) + (cy - _hy) * (cy - _hy));
        if (jump > 2500)
        {
            // Teleport (monitor change, remote desktop...): snap instead of drawing a huge streak.
            _hx = cx; _hy = cy;
            _lastAddX = (float)cx; _lastAddY = (float)cy;
            _points.Clear();
        }
        else if (emit)
        {
            double rate = 6 + 114 * s.Follow * s.Follow;
            double k = 1 - Math.Exp(-dt * rate);
            _hx += (cx - _hx) * k;
            _hy += (cy - _hy) * k;

            float dx = (float)_hx - _lastAddX;
            float dy = (float)_hy - _lastAddY;
            float d = MathF.Sqrt(dx * dx + dy * dy);
            if (d >= 0.75f)
            {
                if (_points.Count == 0)
                    _points.Add(new TrailPoint(_lastAddX, _lastAddY, now));
                _points.Add(new TrailPoint((float)_hx, (float)_hy, now));
                _lastAddX = (float)_hx;
                _lastAddY = (float)_hy;
                if (s.Sparks) SpawnSparks(d);
            }
        }
        else
        {
            _hx = cx; _hy = cy;
            _lastAddX = (float)cx; _lastAddY = (float)cy;
        }

        Trim(now, s);
        UpdateSparks((float)dt);
    }

    private void Trim(double now, TrailSettings s)
    {
        double maxAge = MaxAge(s);
        int cut = 0;
        while (cut < _points.Count && now - _points[cut].Time > maxAge) cut++;
        if (cut > 0) _points.RemoveRange(0, cut);

        double maxLen = MaxLength(s);
        double acc = 0;
        for (int i = _points.Count - 1; i > 0; i--)
        {
            double dx = _points[i].X - _points[i - 1].X;
            double dy = _points[i].Y - _points[i - 1].Y;
            acc += Math.Sqrt(dx * dx + dy * dy);
            if (acc > maxLen)
            {
                _points.RemoveRange(0, i);
                break;
            }
        }
        if (_points.Count == 1) _points.Clear();
    }

    public static double MaxAge(TrailSettings s) => 0.1 + s.Linger;
    public static double MaxLength(TrailSettings s) => s.Length * 8.0;

    private void SpawnSparks(float distance)
    {
        _sparkCarry += distance / 9.0;
        var rnd = Random.Shared;
        while (_sparkCarry >= 1.0)
        {
            _sparkCarry -= 1.0;
            if (_sparks.Count >= MaxSparks) { _sparkCarry = 0; break; }
            _sparks.Add(new Spark
            {
                X = _lastAddX + (rnd.NextSingle() - 0.5f) * 4f,
                Y = _lastAddY + (rnd.NextSingle() - 0.5f) * 4f,
                VX = (rnd.NextSingle() - 0.5f) * 140f,
                VY = (rnd.NextSingle() - 0.5f) * 140f - 20f,
                Age = 0,
                Life = 0.35f + rnd.NextSingle() * 0.4f,
                Size = 0.8f + rnd.NextSingle() * 1.6f,
                U = rnd.NextSingle()
            });
        }
    }

    private void UpdateSparks(float dt)
    {
        float damp = MathF.Max(0f, 1f - 2.2f * dt);
        for (int i = _sparks.Count - 1; i >= 0; i--)
        {
            var sp = _sparks[i];
            sp.Age += dt;
            if (sp.Age >= sp.Life)
            {
                _sparks.RemoveAt(i);
                continue;
            }
            sp.X += sp.VX * dt;
            sp.Y += sp.VY * dt;
            sp.VX *= damp;
            sp.VY *= damp;
            _sparks[i] = sp;
        }
    }
}
