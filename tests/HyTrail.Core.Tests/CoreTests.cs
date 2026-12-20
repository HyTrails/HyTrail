using HyTrail.Core.Engine;
using HyTrail.Core.Settings;
using Xunit;

namespace HyTrail.Core.Tests;

public class RgbTests
{
    [Fact]
    public void Hex_round_trips()
    {
        var c = Rgb.Parse("#5B4BFF");
        Assert.Equal(new Rgb(0x5B, 0x4B, 0xFF), c);
        Assert.Equal("#5B4BFF", c.ToHex());
    }

    [Fact]
    public void Bad_hex_is_rejected()
    {
        Assert.False(Rgb.TryParse("nope", out _));
        Assert.False(Rgb.TryParse("#12345", out _));
    }

    [Fact]
    public void Hsv_primaries()
    {
        Assert.Equal(new Rgb(255, 0, 0), Rgb.FromHsv(0, 1, 1));
        Assert.Equal(new Rgb(0, 255, 0), Rgb.FromHsv(1.0 / 3, 1, 1));
    }
}

public class SettingsTests
{
    [Fact]
    public void Sanitize_clamps_values()
    {
        var s = new TrailSettings { Width = 999, Length = -4, Follow = 7 }.Sanitized();
        Assert.Equal(30, s.Width);
        Assert.Equal(5, s.Length);
        Assert.Equal(1, s.Follow);
    }

    [Fact]
    public void Store_saves_and_loads()
    {
        var path = Path.Combine(Path.GetTempPath(), "hytrail-test-" + Guid.NewGuid() + ".json");
        try
        {
            using (var store = new SettingsStore(path))
                store.Update(s => s with { Width = 12, Preset = "Ember" });
            using var again = new SettingsStore(path);
            Assert.Equal(12, again.Current.Width);
            Assert.Equal("Ember", again.Current.Preset);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void Corrupt_file_falls_back_to_defaults()
    {
        var path = Path.Combine(Path.GetTempPath(), "hytrail-test-" + Guid.NewGuid() + ".json");
        File.WriteAllText(path, "{ not json");
        try
        {
            using var store = new SettingsStore(path);
            Assert.Equal(new TrailSettings().Width, store.Current.Width);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void All_presets_have_unique_names()
    {
        var names = Presets.All.Select(p => p.Name).ToList();
        Assert.Equal(names.Count, names.Distinct().Count());
    }
}

public class TrailEngineTests
{
    private static readonly TrailSettings S = new() { Follow = 1.0, Linger = 0.1, Sparks = false };

    [Fact]
    public void Moving_cursor_builds_a_trail()
    {
        var e = new TrailEngine();
        for (int i = 0; i < 20; i++) e.Update(i * 0.016, 100 + i * 10, 100, S);
        Assert.True(e.Points.Count >= 2);
    }

    [Fact]
    public void Trail_fades_when_cursor_stops()
    {
        var e = new TrailEngine();
        for (int i = 0; i < 20; i++) e.Update(i * 0.016, 100 + i * 10, 100, S);
        for (int i = 20; i < 60; i++) e.Update(i * 0.016, 290, 100, S);
        Assert.Empty(e.Points);
    }

    [Fact]
    public void Length_limits_the_trail()
    {
        var e = new TrailEngine();
        var s = S with { Length = 5, Linger = 3 };   // 5 * 8 = 40 px
        for (int i = 0; i < 100; i++) e.Update(i * 0.016, 100 + i * 10, 100, s);
        double total = 0;
        for (int i = 1; i < e.Points.Count; i++)
            total += Math.Abs(e.Points[i].X - e.Points[i - 1].X);
        Assert.True(total <= 40 + 12, $"trail too long: {total}");
    }

    [Fact]
    public void Teleport_does_not_draw_a_streak()
    {
        var e = new TrailEngine();
        for (int i = 0; i < 10; i++) e.Update(i * 0.016, 100 + i * 10, 100, S);
        e.Update(10 * 0.016, 9000, 100, S);
        Assert.True(e.Points.Count < 2);
    }

    [Fact]
    public void Sparks_spawn_only_when_enabled()
    {
        var off = new TrailEngine();
        var on = new TrailEngine();
        var s = S with { Sparks = true };
        for (int i = 0; i < 30; i++)
        {
            off.Update(i * 0.016, 100 + i * 12, 100, S);
            on.Update(i * 0.016, 100 + i * 12, 100, s);
        }
        Assert.Empty(off.SparkList);
        Assert.NotEmpty(on.SparkList);
    }

    [Fact]
    public void Emit_false_adds_no_points()
    {
        var e = new TrailEngine();
        for (int i = 0; i < 20; i++) e.Update(i * 0.016, 100 + i * 10, 100, S, emit: false);
        Assert.Empty(e.Points);
    }
}

public class DrawSessionTests
{
    private static readonly TrailSettings S = new() { DrawFadeOnRelease = true, Linger = 0.1 };

    [Fact]
    public void Moving_without_pen_draws_nothing()
    {
        var d = new DrawSession();
        var segs = new List<StrokeSegment>();
        for (int i = 0; i < 10; i++)
            d.Update(i * 0.016, armed: true, penDown: false, clearPressed: false, 10 + i * 5, 10, S, segs);
        Assert.Empty(segs);
        Assert.Equal(DrawPhase.Armed, d.State);
    }

    [Fact]
    public void Pen_down_draws_segments_and_new_press_starts_new_stroke()
    {
        var d = new DrawSession();
        var segs = new List<StrokeSegment>();
        d.Update(0.00, true, true, false, 10, 10, S, segs);   // dot
        d.Update(0.01, true, true, false, 30, 10, S, segs);   // line
        d.Update(0.02, true, false, false, 60, 40, S, segs);  // pen up, moving: nothing
        d.Update(0.03, true, true, false, 100, 100, S, segs); // new stroke: dot only, no joining line
        Assert.Equal(3, segs.Count);
        Assert.Equal(100, segs[2].X0);
        Assert.Equal(100, segs[2].X1);
    }

    [Fact]
    public void Releasing_hotkey_fades_then_clears()
    {
        var d = new DrawSession();
        var segs = new List<StrokeSegment>();
        d.Update(0.0, true, true, false, 10, 10, S, segs);
        d.Update(0.1, true, true, false, 50, 10, S, segs);

        d.Update(0.2, false, false, false, 50, 10, S, segs);
        Assert.Equal(DrawPhase.Fading, d.State);
        Assert.InRange(d.Alpha(0.3, S), 0.01, 0.99);

        bool cleared = d.Update(5.0, false, false, false, 50, 10, S, segs);
        Assert.True(cleared);
        Assert.Equal(DrawPhase.Idle, d.State);
    }

    [Fact]
    public void Fade_disabled_clears_instantly()
    {
        var d = new DrawSession();
        var s = S with { DrawFadeOnRelease = false };
        var segs = new List<StrokeSegment>();
        d.Update(0.0, true, true, false, 10, 10, s, segs);
        bool cleared = d.Update(0.1, false, false, false, 10, 10, s, segs);
        Assert.True(cleared);
        Assert.Equal(DrawPhase.Idle, d.State);
    }

    [Fact]
    public void Clear_key_wipes_while_armed()
    {
        var d = new DrawSession();
        var segs = new List<StrokeSegment>();
        d.Update(0.0, true, true, false, 10, 10, S, segs);
        bool cleared = d.Update(0.1, true, false, true, 10, 10, S, segs);
        Assert.True(cleared);
        Assert.Equal(DrawPhase.Armed, d.State);
    }

    [Fact]
    public void Disabled_draw_mode_never_arms()
    {
        var d = new DrawSession();
        var s = S with { DrawEnabled = false };
        var segs = new List<StrokeSegment>();
        d.Update(0.0, true, true, false, 10, 10, s, segs);
        Assert.Empty(segs);
        Assert.Equal(DrawPhase.Idle, d.State);
    }
}
