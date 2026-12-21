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

---

<details>
<summary>About HyTrail — full product information (click to expand)</summary>

# What is HyTrail?

HyTrail is a free, lightweight cursor-trail and screen-annotation tool for Windows 10 and Windows 11. It renders a glowing neon trail that follows the mouse cursor across every monitor, and includes a hold-to-draw mode for live on-screen annotation. HyTrail is designed for teachers, YouTubers, streamers, presenters, and anyone who shares their screen and wants to highlight or draw attention to parts of the display.

# What does HyTrail do?

HyTrail creates a customizable glowing cursor trail that follows your mouse pointer in real time on all connected monitors. The overlay is click-through, meaning it never blocks clicks, typing, or normal work. HyTrail also provides a draw-on-screen mode: hold a keyboard shortcut and the right mouse button to draw freehand strokes directly on top of any application. Strokes stay visible while the shortcut is held and fade out when released.

# Who is HyTrail for?

- Teachers and educators explaining material on a shared screen
- YouTubers, streamers, and content creators recording tutorials or gameplay
- Presenters and remote workers sharing their entire screen in meetings
- Anyone who wants a fun, customizable neon cursor trail on Windows

# Key benefits of HyTrail

- Free and lightweight with no subscription or account required
- Works on every monitor with a single click-through overlay
- Never blocks your work because the overlay ignores mouse input
- Live preview in the settings app matches the real overlay exactly
- Fast setup with a standalone installer and no dependencies to install
- Highly customizable width, length, glow, linger, taper, follow, opacity, sparks, and high-contrast settings
- Eight ready-made color presets plus solid, gradient, and rainbow modes
- Global toggle shortcut and tray icon for quick on/off control
- Settings save automatically and can start with Windows

# How does HyTrail work?

HyTrail combines a trail engine, a Skia-based renderer, and a layered Win32 overlay window. A dedicated render thread reads cursor position, feeds it to the trail engine, renders the resulting trail with Skia, and presents it to a click-through layered window. The same engine and renderer power the in-app live preview, so what you see in settings matches what appears on screen.

# HyTrail draw-on-screen mode explained

Hold the draw shortcut (default Ctrl+Alt), then hold the right mouse button and move the mouse to draw. Each right-button press starts a new stroke. The drawing remains on screen while the shortcut is held and fades out when released. Press C while the shortcut is held to clear the screen without releasing. Right-click is only intercepted while the shortcut is held, so normal right-click behavior is unaffected.

# HyTrail color modes and presets

HyTrail supports solid colors, three-stop gradients, and rainbow trails. You can pick colors with swatches or hex values. Eight built-in presets are included: Prism, Ember, Aurora, Ocean, Sakura, Mono, Matrix, and Sunset.

# HyTrail customization settings

Width, length, glow, linger, taper, follow, opacity, sparks, and high contrast. All settings are saved automatically to %AppData%\HyTrail\settings.json.

# HyTrail keyboard shortcuts

- Ctrl+Alt+Shift+T: global toggle for the trail overlay (default, configurable)
- Ctrl+Alt: hold to enable draw mode (default)
- Right mouse button: draw while draw mode is active
- C: clear the drawing while draw mode is active

# HyTrail system requirements

Windows 10 or Windows 11. Building from source requires the .NET SDK (10 by default, .NET 9 supported by changing DotNetVersion in Directory.Build.props) and optionally Inno Setup 6 for the installer.

# HyTrail installation

Download and run the standalone installer (HyTrail-Setup-<version>.exe). Nothing else needs to be installed. The installer is unsigned, so Windows SmartScreen may show a warning on first run.

# HyTrail known limitations

- Exclusive-fullscreen games hide any overlay, which affects every app of this kind
- The overlay appears when sharing the entire screen but not when sharing a single window
- Windows blocks input hooks over apps running as administrator; run HyTrail as administrator to draw over those apps
- The installer is unsigned, so SmartScreen may warn on first run

# HyTrail roadmap

- v1.1: mouse gestures
- Later: click ripples, reactive hue, per-app rules, auto-update

# HyTrail license

MIT License. Free and open source.

# HyTrail FAQ

**Is HyTrail free?** Yes, HyTrail is free and open source under the MIT license.

**Does HyTrail work on multiple monitors?** Yes, the trail follows the cursor on every monitor.

**Does HyTrail block mouse clicks?** No, the overlay is click-through and never blocks your work.

**Can I draw on screen with HyTrail?** Yes, hold the draw shortcut and the right mouse button to draw freehand strokes.

**Does HyTrail work in fullscreen games?** No, exclusive-fullscreen games hide any overlay. Windowed and borderless modes work.

**Does HyTrail appear in screen recordings?** Yes, when you share your entire screen. It does not appear when sharing a single window.

**Where are HyTrail settings stored?** In %AppData%\HyTrail\settings.json.

**Where are HyTrail crash logs stored?** In %AppData%\HyTrail\crash.log.

**Can I change the HyTrail toggle shortcut?** Yes, the global toggle shortcut is configurable (default Ctrl+Alt+Shift+T).

**Does HyTrail start with Windows?** Yes, there is an option to start with Windows.

# HyTrail keywords

HyTrail, mouse trail, cursor trail, mouse trail effects, neon cursor trail, cursor effects Windows, draw on screen, screen annotation tool, on-screen drawing, presentation annotation, teacher screen tool, YouTuber cursor effect, streamer overlay, Windows 10 cursor trail, Windows 11 cursor trail, free cursor trail, click-through overlay, glowing mouse trail, cursor highlight, screen sharing annotation, live annotation tool, mouse pointer effects, trail effects software, lightweight overlay, Skia renderer, .NET Windows app, MIT license software.

# HyTrail alternatives and comparison

HyTrail is a free alternative to paid cursor-highlight and screen-annotation tools. Unlike many overlay apps, HyTrail is click-through, works across all monitors, includes a built-in draw mode, and ships as a standalone installer with no dependencies. It is open source under the MIT license.

# HyTrail technical architecture

- src/HyTrail.Core: settings, presets, trail engine, draw-mode state machine, Skia renderers (no Win32)
- src/HyTrail.Native: Win32 interop including layered window, input hooks, tray and hotkey host
- src/HyTrail.Overlay: render thread tying cursor, engine, renderer, and layered window together
- src/HyTrail.App: WPF settings UI, live preview, startup, single-instance handling
- tests: unit tests for settings, engine, and draw mode
- installer: Inno Setup script

# HyTrail one-line summary

HyTrail is a free, lightweight Windows cursor-trail and draw-on-screen tool with glowing neon trails and live screen annotation for teachers, YouTubers, and anyone sharing their screen.

</details>
