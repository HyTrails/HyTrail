# Building HyTrail

A complete guide to building, running, testing and packaging HyTrail on Windows.

**Quick version** (PowerShell, in the project folder):

```powershell
dotnet build HyTrail.slnx          # build everything
dotnet run --project src/HyTrail.App   # run it
.\build.ps1                        # publish + installer  ->  artifacts\HyTrail-Setup-0.1.0.exe
```

If any of that fails, jump to [Troubleshooting](#troubleshooting).

---

## 1. Requirements

| Need | Details |
|---|---|
| Windows | 10 (version 1809 or newer) or 11, 64-bit |
| .NET SDK | **.NET 10 SDK** by default. For .NET 9, see [Using .NET 9](#using-net-9) |
| Visual Studio (optional) | **2026** for .NET 10, or **2022 17.13+** for .NET 9. Workload: **".NET desktop development"** |
| Inno Setup 6 (installer only) | https://jrsoftware.org/isdl.php |
| Internet | First build only, to download NuGet packages |

You do **not** need Visual Studio. The .NET SDK alone is enough to build from PowerShell.

### Install the SDK

```powershell
winget install Microsoft.DotNet.SDK.10
```

Close and reopen PowerShell, then check:

```powershell
dotnet --list-sdks        # should list 10.0.xxx
dotnet --list-runtimes    # should list Microsoft.NETCore.App and Microsoft.WindowsDesktop.App 10.0.x
```

If `dotnet` is not recognized, or a runtime line is missing, see [Troubleshooting](#troubleshooting).

---

## 2. Get the project ready

1. Unzip the source to a simple path, for example `C:\Dev\HyTrail`.
   Avoid OneDrive-synced folders, because sync can lock build files.
2. Open PowerShell **in the folder that contains `HyTrail.slnx`**:
   ```powershell
   cd C:\Dev\HyTrail
   ```
3. If you are replacing an older copy, delete the old build output first:
   ```powershell
   Get-ChildItem -Recurse -Directory -Include bin,obj,.vs | Remove-Item -Recurse -Force
   ```

### Project layout

```
HyTrail.slnx                 solution
Directory.Build.props        shared settings (.NET version, app version)
src/HyTrail.Core             settings, presets, trail engine, draw mode, Skia renderers
src/HyTrail.Native           Win32 interop (layered window, input hooks, tray, hotkey)
src/HyTrail.Overlay          render thread that drives the on-screen overlay
src/HyTrail.App              WPF window, live preview, startup  (this builds HyTrail.exe)
tests/HyTrail.Core.Tests     unit tests
installer/HyTrail.iss        Inno Setup script
build.ps1                    one-command publish + installer
```

---

## 3. Build

### Option A: command line

```powershell
dotnet restore HyTrail.slnx      # download packages (optional, build does it too)
dotnet build HyTrail.slnx -c Debug
```

Use `-c Release` for an optimized build. A successful build ends with `Build succeeded.`

The first build downloads packages (SkiaSharp, CommunityToolkit.Mvvm and the test libraries), so it needs internet and takes a minute or two.

### Option B: Visual Studio

1. Open `HyTrail.slnx` (**File > Open > Project/Solution**).
2. Wait for the status bar to finish restoring NuGet packages.
3. Right-click **HyTrail.App** in Solution Explorer > **Set as Startup Project**.
4. Press **Ctrl+Shift+B** to build.
5. Read any problems in **View > Error List**.

If Visual Studio 2022 will not open `.slnx`, update it to 17.13 or newer, or convert the file:

```powershell
dotnet sln HyTrail.slnx migrate     # creates HyTrail.sln
```

---

## 4. Run

### From the command line

```powershell
dotnet run --project src/HyTrail.App
```

### From Visual Studio

Press **F5** (with debugger) or **Ctrl+F5** (without).

### What you should see

- The HyTrail window opens, and a tray icon appears near the clock.
- Moving the mouse draws the neon trail across the screen.
- Hold **Ctrl+Alt**, then hold the **right mouse button** and move, to draw on screen. Release Ctrl+Alt and the drawing fades.
- Toggle the trail with the switch in the window, the tray menu, or **Ctrl+Alt+Shift+T**.

### Stopping it

The overlay is click-through and closing the window only hides it to the tray. To really stop HyTrail:

- Tray icon > **Quit**, or the **Quit** button at the bottom of the window, or
- In Visual Studio: **Shift+F5**.

Windows removes the mouse and keyboard hooks automatically when the process ends.

> **Debugging tip:** do not put breakpoints inside the hook callbacks in `InputMonitor` (`KeyboardProc`, `MouseProc`). Pausing there freezes your mouse and keyboard system-wide until you resume. Use `OverlayController.Frame` or the view model instead.

### Where files go

| What | Location |
|---|---|
| Settings | `%AppData%\HyTrail\settings.json` |
| Crash log | `%AppData%\HyTrail\crash.log` |
| Debug build output | `src\HyTrail.App\bin\Debug\net10.0-windows10.0.17763.0\win-x64\` |

To reset all settings, quit HyTrail and delete `%AppData%\HyTrail\settings.json`.

---

## 5. Test

```powershell
dotnet test tests/HyTrail.Core.Tests
```

You should see all tests pass. They cover the settings, the trail engine and the draw-mode rules. In Visual Studio use **Test > Test Explorer > Run All**.

The tests do not cover the on-screen overlay or the WPF window. Check those by running the app.

### Manual checklist before sharing a build

- [ ] Trail follows the cursor, including on a second monitor
- [ ] Sliders and presets change both the preview and the real trail
- [ ] Tray menu: on/off, open, quit all work
- [ ] Toggle shortcut works, and "Change" records a new one
- [ ] Draw mode: strokes stay while Ctrl+Alt is held, fade when released, `C` clears
- [ ] Normal right-click still works when Ctrl+Alt is not held
- [ ] Opening Task Manager does not make the screen flicker
- [ ] Closing the window leaves HyTrail running in the tray
- [ ] Starting it a second time brings the existing window forward (no duplicate)
- [ ] "Start with Windows" survives a sign-out and sign-in

---

## 6. Publish (standalone app)

This produces a self-contained `HyTrail.exe` that needs nothing else installed:

```powershell
dotnet publish src/HyTrail.App -c Release -r win-x64 --self-contained true -o artifacts/publish
```

Result: `artifacts\publish\HyTrail.exe`, plus `hytrail.ico` next to it (the tray icon is loaded from that file, so keep them together).

Or let the script do it:

```powershell
.\build.ps1 -SkipInstaller
```

---

## 7. Build the installer

1. Install **Inno Setup 6** (https://jrsoftware.org/isdl.php).
2. Run:
   ```powershell
   .\build.ps1
   ```
3. The installer is created at:
   ```
   artifacts\HyTrail-Setup-0.1.0.exe
   ```

The script publishes the app first, then calls Inno Setup on `installer\HyTrail.iss`. If Inno Setup is not installed, it still publishes the app and tells you.

### Script options

| Command | What it does |
|---|---|
| `.\build.ps1` | Publish and build the installer |
| `.\build.ps1 -SkipInstaller` | Publish only |
| `.\build.ps1 -Test` | Run the unit tests first, then publish and build the installer |

If PowerShell blocks the script ("running scripts is disabled"), run it for this session only:

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

### What the installer does

- Installs per user by default (no admin prompt); the user can choose "all users".
- Optional tasks: desktop shortcut, start with Windows.
- Offers to launch HyTrail at the end.
- Uninstall closes the running app, removes the program files and the startup entry. Settings in `%AppData%\HyTrail` are kept.

### Before you share the installer

- Test it on a **clean PC or a Windows VM** that has never had .NET or Visual Studio, to confirm it really needs nothing else.
- Windows SmartScreen will show a "Windows protected your PC" warning for an unsigned installer. Users click **More info > Run anyway**. A code-signing certificate removes this but costs money.
- Some antivirus tools are suspicious of apps that install keyboard and mouse hooks. Mention this in your release notes.

---

## 8. Change the version

Edit `Directory.Build.props`:

```xml
<Version>0.1.0</Version>
```

Rebuild, and the installer file name follows, for example `HyTrail-Setup-0.2.0.exe`. Add a note to `CHANGELOG.md` too.

---

## Using .NET 9

If you only have the .NET 9 SDK (for example with Visual Studio 2022), edit `Directory.Build.props`:

```xml
<DotNetVersion>9.0</DotNetVersion>
```

Everything else stays the same. Also change `dotnet-version: "10.0.x"` to `"9.0.x"` in `.github/workflows/ci.yml` if you use CI.

---

## Continuous integration

`.github/workflows/ci.yml` builds and tests on every push and pull request. Pushing a tag such as `v0.1.0` also builds the installer and attaches it to a GitHub release:

```powershell
git tag v0.1.0
git push origin v0.1.0
```

---

## Troubleshooting

### "The SDK 'Microsoft.NET.Sdk' specified could not be found"
No .NET SDK is installed, or your Visual Studio cannot use it.
```powershell
winget install Microsoft.DotNet.SDK.10
```
Reopen your terminal and Visual Studio. Visual Studio 2022 cannot use the .NET 10 SDK: use [.NET 9](#using-net-9) there.

### "'dotnet' is not recognized"
The SDK is not installed, or the terminal was opened before installing it. Install it, then **close and reopen** PowerShell.

### "You must install or update .NET to run this application ... No frameworks were found"
The SDK is installed but its runtime is missing or damaged.
- **Settings > Apps > Installed apps** > *Microsoft .NET SDK* > **Modify** > **Repair**, or
- ```powershell
  winget install Microsoft.DotNet.Runtime.10
  winget install Microsoft.DotNet.DesktopRuntime.10
  ```
Then reopen your terminal and check `dotnet --list-runtimes`.

### "SupportedOSPlatformVersion 10.0.17763.0 cannot be higher than TargetPlatformVersion 7.0"
You have an old copy of the project. The Windows projects must target `net10.0-windows10.0.17763.0` (or `net9.0-windows10.0.17763.0`). Use the latest zip.

### NU1701 warnings about ".NETFramework" packages (SkiaSharp.Views.WPF, OpenTK)
Also an old copy. The current project does not use `SkiaSharp.Views.WPF`. Use the latest zip and delete `bin`, `obj` and `.vs`.

### "Prune Package data not found"
Usually a side effect of a broken .NET install (see the "No frameworks were found" entry). `Directory.Build.props` already sets `AllowMissingPrunePackageData` as a safety net.

### NuGet restore fails (NU1101, NU1301, "unable to load the service index")
- Check your internet connection and any proxy or VPN.
- Make sure nuget.org is enabled: `dotnet nuget list source`. To add it:
  ```powershell
  dotnet nuget add source https://api.nuget.org/v3/index.json -n nuget.org
  ```

### Build errors you do not recognise
Copy the full text from the Error List (Visual Studio) or the terminal, and send it along with your Visual Studio / `dotnet --version`.

### The app starts but the tray icon is blank
`hytrail.ico` must sit next to `HyTrail.exe`. Rebuild, and check the output folder.

### Draw mode or the trail does not work over some windows
Those windows run as administrator, and Windows blocks input hooks across that boundary. Run HyTrail as administrator too.

### The screen flickers when Task Manager is open
Fixed in the latest source: the overlay no longer re-raises itself on a timer. If you still see it, send details.

### Wrong colors or a stuck overlay after a crash
Quit from the tray. If it will not quit:
```powershell
taskkill /F /IM HyTrail.exe
```
Then delete `%AppData%\HyTrail\settings.json` to reset settings.

### Start clean
```powershell
Get-ChildItem -Recurse -Directory -Include bin,obj,.vs | Remove-Item -Recurse -Force
dotnet nuget locals all --clear
dotnet build HyTrail.slnx
```

---

## Command cheat sheet

```powershell
dotnet --list-sdks                                  # installed SDKs
dotnet --list-runtimes                              # installed runtimes
dotnet build HyTrail.slnx -c Release                # build
dotnet run --project src/HyTrail.App                # run
dotnet test tests/HyTrail.Core.Tests                # tests
dotnet publish src/HyTrail.App -c Release -r win-x64 --self-contained true -o artifacts/publish
.\build.ps1                                         # publish + installer
.\build.ps1 -SkipInstaller                          # publish only
.\build.ps1 -Test                                   # tests, then publish + installer
taskkill /F /IM HyTrail.exe                         # force-quit a stuck instance
```
