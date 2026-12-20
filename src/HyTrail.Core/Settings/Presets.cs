namespace HyTrail.Core.Settings;

public sealed record TrailPreset(
    string Name,
    ColorMode Mode,
    Rgb Color1,
    Rgb Color2,
    Rgb Color3,
    double Width = 5,
    double Length = 43,
    double Glow = 7,
    double Linger = 0.10,
    double Taper = 0.70,
    double Follow = 0.65,
    bool Sparks = false);

public static class Presets
{
    private static Rgb C(string hex) => Rgb.Parse(hex);

    public static IReadOnlyList<TrailPreset> All { get; } = new[]
    {
        new TrailPreset("Prism",   ColorMode.Rainbow,  C("#5B4BFF"), C("#3DB8FF"), C("#FF4FD8")),
        new TrailPreset("Ember",   ColorMode.Gradient, C("#FFD23D"), C("#FF7A1A"), C("#E0201B"), Sparks: true),
        new TrailPreset("Aurora",  ColorMode.Gradient, C("#7CFF8A"), C("#2EE6D6"), C("#6B5BFF"), Glow: 10),
        new TrailPreset("Ocean",   ColorMode.Gradient, C("#7FE9FF"), C("#2D8CFF"), C("#1B2AA8")),
        new TrailPreset("Sakura",  ColorMode.Gradient, C("#FFD1E8"), C("#FF7EB6"), C("#C44DFF"), Sparks: true),
        new TrailPreset("Mono",    ColorMode.Solid,    C("#FFFFFF"), C("#FFFFFF"), C("#FFFFFF"), Glow: 4, Taper: 0.85),
        new TrailPreset("Matrix",  ColorMode.Gradient, C("#C8FFC8"), C("#1BFF4A"), C("#007A1F"), Width: 4, Length: 60),
        new TrailPreset("Sunset",  ColorMode.Gradient, C("#FFE066"), C("#FF6B6B"), C("#8E3DFF"), Glow: 9),
    };

    public static TrailPreset? Find(string name) =>
        All.FirstOrDefault(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));

    /// <summary>Swatches shown in the UI. Clicking one switches to Solid mode with that color.</summary>
    public static IReadOnlyList<string> Swatches { get; } = new[]
    {
        "#FF4FD8", "#7CFF4F", "#3DB8FF", "#FF4F8B", "#3D7BFF",
        "#2EE6A6", "#FFA43D", "#A66BFF", "#5B4BFF"
    };
}
