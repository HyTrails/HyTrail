https://github.com/user-attachments/assets/70f20dc3-e07e-4bff-9d0b-427fa672b64b


<p align="center"><img src="docs/icon.png" width="96" alt="HyTrail icon"></p>

# HyTrail - Mouse Trail Effects 

A free, lightweight cursor-trail and draw-on-screen tool for Windows 10 / 11.
Glowing neon trails for fun, and a hold-to-draw mode for teachers, YouTubers and anyone sharing their screen.

## Features

- **Neon trail** that follows the cursor on every monitor (click-through, never blocks your work)
- **Settings:** width, length, glow, linger, taper, follow, opacity, sparks, high contrast
- **Colors:** solid, gradient (3 stops) or rainbow; swatches, hex colors, 8 presets (Prism, Ember, Aurora, Ocean, Sakura, Mono, Matrix, Sunset)
- **Live preview** in the app, drawn by the same renderer as the real overlay
- **Tray icon** (on/off, open, quit) plus an on/off switch in the app and a global toggle shortcut (default `Ctrl+Alt+Shift+T`)
- **Start with Windows**, single instance, settings saved automatically
- **Draw on screen** (see below)
- Standalone installer: nothing else to install

### Draw on screen

1. **Hold** the draw shortcut (default `Ctrl+Alt`).
2. **Hold the right mouse button** and move: that draws. Each press starts a new stroke.
3. Your drawing stays on screen **while you hold the shortcut**. Release it and the drawing fades out.
4. While the shortcut is held, press `C` to clear the screen without releasing.

Right-click is only swallowed while the shortcut is held, so normal right-clicking is unaffected.

## Build

Requirements: Windows 10/11, the [.NET SDK](https://dotnet.microsoft.com/download) (10 by default; for .NET 9 change `DotNetVersion` in `Directory.Build.props`), and optionally [Inno Setup 6](https://jrsoftware.org/isdl.php) for the installer.

```powershell
dotnet test tests/HyTrail.Core.Tests          # unit tests
dotnet run --project src/HyTrail.App          # run from source
.\build.ps1                                   # publish + installer  ->  artifacts\HyTrail-Setup-<version>.exe
.\build.ps1 -SkipInstaller                    # publish only         ->  artifacts\publish\HyTrail.exe
```

To stop a dev run, use the tray icon > Quit (the overlay is click-through, so it has no close button of its own).

## Project layout

```
src/HyTrail.Core      settings, presets, trail engine, draw-mode state machine, Skia renderers (no Win32)
src/HyTrail.Native    Win32 interop: layered window, input hooks, tray + hotkey host
src/HyTrail.Overlay   render thread that ties cursor + engine + renderer + layered window together
src/HyTrail.App       WPF settings UI, live preview, startup, single-instance
tests/                unit tests for settings, engine and draw mode
installer/            Inno Setup script
```

One engine, two renderers' worth of drawing code: the overlay and the preview both call `TrailEngine` + `TrailRenderer`, so the preview always matches what appears on screen.

## Known limits

- Exclusive-fullscreen games hide any overlay (this affects every app of this kind).
- The overlay appears when you share your **entire screen**, but not when you share a **single window**.
- Windows blocks input hooks over apps running as administrator. To draw over those, run HyTrail as administrator too.
- The installer is unsigned, so Windows SmartScreen may show a warning on first run.
- Settings are in `%AppData%\HyTrail\settings.json`; crashes are logged to `%AppData%\HyTrail\crash.log`.

## Roadmap

- v1.1: mouse gestures
- Later: click ripples, reactive hue, per-app rules, auto-update

## License

MIT
