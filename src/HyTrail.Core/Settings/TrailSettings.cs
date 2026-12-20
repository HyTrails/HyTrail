namespace HyTrail.Core.Settings;

public enum ColorMode
{
    Solid,
    Gradient,
    Rainbow
}

/// <summary>Modifier flags. Values match the Win32 MOD_* constants used by RegisterHotKey.</summary>
[Flags]
public enum Mods
{
    None = 0,
    Alt = 1,
    Ctrl = 2,
    Shift = 4,
    Win = 8
}

/// <summary>
/// Immutable settings snapshot. The UI replaces the whole object (via SettingsStore.Update),
/// so the overlay thread can safely read one snapshot per frame.
/// </summary>
public sealed record TrailSettings
{
    public int Version { get; init; } = 1;

    // General
    public bool Enabled { get; init; } = true;
    public bool StartWithWindows { get; init; } = false;
    public Mods ToggleModifiers { get; init; } = Mods.Ctrl | Mods.Alt | Mods.Shift;
    public int ToggleKey { get; init; } = 0x54; // 'T'

    // Trail
    public string Preset { get; init; } = "Prism";
    public double Width { get; init; } = 5;       // px, core width
    public double Length { get; init; } = 43;     // 5..100, trail reach = Length * 8 px
    public double Glow { get; init; } = 7;        // px
    public double Linger { get; init; } = 0.10;   // seconds
    public double Taper { get; init; } = 0.70;    // 0..1, tail width = Width * (1 - Taper)
    public double Follow { get; init; } = 0.65;   // 0..1, higher = tighter
    public double Opacity { get; init; } = 1.0;   // 0.1..1
    public bool Sparks { get; init; } = false;
    public bool HighContrast { get; init; } = false;

    // Colors
    public ColorMode ColorMode { get; init; } = ColorMode.Rainbow;
    public Rgb Color1 { get; init; } = new(0x5B, 0x4B, 0xFF);
    public Rgb Color2 { get; init; } = new(0x3D, 0xB8, 0xFF);
    public Rgb Color3 { get; init; } = new(0xFF, 0x4F, 0xD8);
    public double RainbowSpeed { get; init; } = 0.25; // hue cycles per second

    // Draw mode
    public bool DrawEnabled { get; init; } = true;
    public Mods DrawModifiers { get; init; } = Mods.Ctrl | Mods.Alt;
    public int ClearKey { get; init; } = 0x43; // 'C'
    public double DrawWidth { get; init; } = 5;
    public bool DrawFadeOnRelease { get; init; } = true;
    public bool HideTrailWhileArmed { get; init; } = true;

    public TrailSettings ApplyPreset(TrailPreset p) => this with
    {
        Preset = p.Name,
        ColorMode = p.Mode,
        Color1 = p.Color1,
        Color2 = p.Color2,
        Color3 = p.Color3,
        Width = p.Width,
        Length = p.Length,
        Glow = p.Glow,
        Linger = p.Linger,
        Taper = p.Taper,
        Follow = p.Follow,
        Sparks = p.Sparks
    };

    /// <summary>Clamp every value into its valid range (used after loading from disk).</summary>
    public TrailSettings Sanitized() => this with
    {
        Width = Math.Clamp(Width, 1, 30),
        Length = Math.Clamp(Length, 5, 100),
        Glow = Math.Clamp(Glow, 0, 30),
        Linger = Math.Clamp(Linger, 0, 3),
        Taper = Math.Clamp(Taper, 0, 1),
        Follow = Math.Clamp(Follow, 0, 1),
        Opacity = Math.Clamp(Opacity, 0.1, 1),
        RainbowSpeed = Math.Clamp(RainbowSpeed, 0, 2),
        DrawWidth = Math.Clamp(DrawWidth, 1, 30)
    };
}
