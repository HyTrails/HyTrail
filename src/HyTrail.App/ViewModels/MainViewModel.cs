using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HyTrail.Core.Settings;

namespace HyTrail.Ui.ViewModels;

public sealed record SwatchItem(string Hex, Brush Brush);

/// <summary>
/// Thin binding layer over SettingsStore: every property reads the current immutable snapshot
/// and writes by replacing it. Any change (UI, tray, hotkey) refreshes all bindings.
/// </summary>
public sealed class MainViewModel : ObservableObject
{
    private readonly SettingsStore _store;
    private bool _isRecording;
    private string _hotkeyWarning = "";

    public MainViewModel(SettingsStore store)
    {
        _store = store;
        _store.Changed += _ => OnUi(() => OnPropertyChanged(string.Empty));

        ApplyPresetCommand = new RelayCommand<string>(name =>
        {
            var p = name == null ? null : Presets.Find(name);
            if (p != null) Set(s => s.ApplyPreset(p));
        });
        ApplySwatchCommand = new RelayCommand<string>(hex =>
        {
            if (hex != null && Rgb.TryParse(hex, out var c))
                Set(s => s with { ColorMode = ColorMode.Solid, Color1 = c, Preset = "Custom" });
        });
        ToggleRecordCommand = new RelayCommand(() =>
        {
            IsRecording = !IsRecording;
        });

        PresetNames = Presets.All.Select(p => p.Name).ToList();
        Swatches = Presets.Swatches
            .Select(h =>
            {
                var c = Rgb.Parse(h);
                var b = new SolidColorBrush(Color.FromRgb(c.R, c.G, c.B));
                b.Freeze();
                return new SwatchItem(h, b);
            })
            .ToList();
    }

    private TrailSettings S => _store.Current;
    private void Set(Func<TrailSettings, TrailSettings> change) => _store.Update(change);

    private static void OnUi(Action a)
    {
        var d = Application.Current?.Dispatcher;
        if (d == null || d.HasShutdownStarted) return;
        d.InvokeAsync(a);
    }

    // ---- static lists --------------------------------------------------------------
    public IReadOnlyList<string> PresetNames { get; }
    public IReadOnlyList<SwatchItem> Swatches { get; }

    // ---- commands ------------------------------------------------------------------
    public RelayCommand<string> ApplyPresetCommand { get; }
    public RelayCommand<string> ApplySwatchCommand { get; }
    public RelayCommand ToggleRecordCommand { get; }

    // ---- general ---------------------------------------------------------------------
    public bool Enabled
    {
        get => S.Enabled;
        set => Set(s => s with { Enabled = value });
    }

    public string StatusText => S.Enabled ? "Trail is on" : "Trail is off";
    public string PresetName => S.Preset;

    public bool StartWithWindows
    {
        get => S.StartWithWindows;
        set
        {
            Set(s => s with { StartWithWindows = value });
            AutoStart.Set(value);
        }
    }

    // ---- trail -----------------------------------------------------------------------
    public double Width { get => S.Width; set => Set(s => s with { Width = value }); }
    public double Length { get => S.Length; set => Set(s => s with { Length = value }); }
    public double Glow { get => S.Glow; set => Set(s => s with { Glow = value }); }
    public double Linger { get => S.Linger; set => Set(s => s with { Linger = value }); }
    public double Taper { get => S.Taper; set => Set(s => s with { Taper = value }); }
    public double Follow { get => S.Follow; set => Set(s => s with { Follow = value }); }
    public double Opacity { get => S.Opacity; set => Set(s => s with { Opacity = value }); }
    public double RainbowSpeed { get => S.RainbowSpeed; set => Set(s => s with { RainbowSpeed = value }); }
    public bool Sparks { get => S.Sparks; set => Set(s => s with { Sparks = value }); }
    public bool HighContrast { get => S.HighContrast; set => Set(s => s with { HighContrast = value }); }

    // ---- colors ----------------------------------------------------------------------
    public bool IsSolid
    {
        get => S.ColorMode == ColorMode.Solid;
        set { if (value) Set(s => s with { ColorMode = ColorMode.Solid, Preset = "Custom" }); }
    }

    public bool IsGradient
    {
        get => S.ColorMode == ColorMode.Gradient;
        set { if (value) Set(s => s with { ColorMode = ColorMode.Gradient, Preset = "Custom" }); }
    }

    public bool IsRainbow
    {
        get => S.ColorMode == ColorMode.Rainbow;
        set { if (value) Set(s => s with { ColorMode = ColorMode.Rainbow, Preset = "Custom" }); }
    }

    public string Color1Hex { get => S.Color1.ToHex(); set => SetColor(value, (s, c) => s with { Color1 = c, Preset = "Custom" }, nameof(Color1Hex)); }
    public string Color2Hex { get => S.Color2.ToHex(); set => SetColor(value, (s, c) => s with { Color2 = c, Preset = "Custom" }, nameof(Color2Hex)); }
    public string Color3Hex { get => S.Color3.ToHex(); set => SetColor(value, (s, c) => s with { Color3 = c, Preset = "Custom" }, nameof(Color3Hex)); }

    public Brush Color1Brush => ToBrush(S.Color1);
    public Brush Color2Brush => ToBrush(S.Color2);
    public Brush Color3Brush => ToBrush(S.Color3);

    private void SetColor(string text, Func<TrailSettings, Rgb, TrailSettings> apply, string property)
    {
        if (Rgb.TryParse(text, out var c))
            Set(s => apply(s, c));
        else
            OnUi(() => OnPropertyChanged(property));   // revert the text box to the last valid value
    }

    private static Brush ToBrush(Rgb c)
    {
        var b = new SolidColorBrush(Color.FromRgb(c.R, c.G, c.B));
        b.Freeze();
        return b;
    }

    // ---- toggle hotkey ---------------------------------------------------------------
    public string ToggleHotkeyText => IsRecording
        ? "Press the new shortcut…  (Esc to cancel)"
        : FormatHotkey(S.ToggleModifiers, S.ToggleKey);

    public string RecordButtonText => IsRecording ? "Cancel" : "Change";

    public bool IsRecording
    {
        get => _isRecording;
        set
        {
            if (SetProperty(ref _isRecording, value))
            {
                OnPropertyChanged(nameof(ToggleHotkeyText));
                OnPropertyChanged(nameof(RecordButtonText));
            }
        }
    }

    public string HotkeyWarning
    {
        get => _hotkeyWarning;
        set
        {
            if (SetProperty(ref _hotkeyWarning, value))
                OnPropertyChanged(nameof(HasHotkeyWarning));
        }
    }

    public bool HasHotkeyWarning => !string.IsNullOrEmpty(_hotkeyWarning);

    public void SetToggleHotkey(Mods mods, int vk)
    {
        Set(s => s with { ToggleModifiers = mods, ToggleKey = vk });
        IsRecording = false;
    }

    public static string FormatHotkey(Mods mods, int vk)
    {
        var parts = new List<string>();
        if (mods.HasFlag(Mods.Ctrl)) parts.Add("Ctrl");
        if (mods.HasFlag(Mods.Alt)) parts.Add("Alt");
        if (mods.HasFlag(Mods.Shift)) parts.Add("Shift");
        if (mods.HasFlag(Mods.Win)) parts.Add("Win");

        string key = KeyInterop.KeyFromVirtualKey(vk).ToString();
        if (key.Length == 2 && key[0] == 'D' && char.IsDigit(key[1])) key = key[1].ToString();
        parts.Add(key);
        return string.Join(" + ", parts);
    }

    // ---- draw mode ---------------------------------------------------------------------
    public bool DrawEnabled { get => S.DrawEnabled; set => Set(s => s with { DrawEnabled = value }); }
    public double DrawWidth { get => S.DrawWidth; set => Set(s => s with { DrawWidth = value }); }
    public bool DrawFadeOnRelease { get => S.DrawFadeOnRelease; set => Set(s => s with { DrawFadeOnRelease = value }); }
    public bool HideTrailWhileArmed { get => S.HideTrailWhileArmed; set => Set(s => s with { HideTrailWhileArmed = value }); }

    public bool DrawCtrl { get => S.DrawModifiers.HasFlag(Mods.Ctrl); set => SetDrawMod(Mods.Ctrl, value); }
    public bool DrawAlt { get => S.DrawModifiers.HasFlag(Mods.Alt); set => SetDrawMod(Mods.Alt, value); }
    public bool DrawShift { get => S.DrawModifiers.HasFlag(Mods.Shift); set => SetDrawMod(Mods.Shift, value); }
    public bool DrawWin { get => S.DrawModifiers.HasFlag(Mods.Win); set => SetDrawMod(Mods.Win, value); }

    public string DrawHotkeyText
    {
        get
        {
            var m = S.DrawModifiers;
            if (m == Mods.None) return "Pick at least one modifier key";
            var parts = new List<string>();
            if (m.HasFlag(Mods.Ctrl)) parts.Add("Ctrl");
            if (m.HasFlag(Mods.Alt)) parts.Add("Alt");
            if (m.HasFlag(Mods.Shift)) parts.Add("Shift");
            if (m.HasFlag(Mods.Win)) parts.Add("Win");
            return string.Join(" + ", parts);
        }
    }

    private void SetDrawMod(Mods flag, bool on) =>
        Set(s => s with { DrawModifiers = on ? s.DrawModifiers | flag : s.DrawModifiers & ~flag });

    public string ClearKeyText
    {
        get
        {
            int k = S.ClearKey;
            return (k >= 'A' && k <= 'Z') || (k >= '0' && k <= '9') ? ((char)k).ToString() : "C";
        }
        set
        {
            if (!string.IsNullOrEmpty(value))
            {
                char c = char.ToUpperInvariant(value[0]);
                if ((c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9'))
                {
                    Set(s => s with { ClearKey = c });
                    return;
                }
            }
            OnUi(() => OnPropertyChanged(nameof(ClearKeyText)));
        }
    }
}
