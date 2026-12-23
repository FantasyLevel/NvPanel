# NV Panel v1.8.0 — WinUI 3 NVIDIA Control Panel

A modern replacement for the classic NVIDIA Control Panel: **WinUI 3 + .NET 8 + Windows App SDK 1.6**, talking directly to the NVIDIA driver via **NVAPI / DRS**. Designed for legacy GPUs and older drivers where NVIDIA App cannot be installed. No NVIDIA App, no Visual Studio, and no separate .NET installation required.

![NV Panel Overview](docs/screenshots/overview.png)

> Architecture, visual specification and implementation details are documented in [docs/DESIGN.md](docs/DESIGN.md) (Chinese developer notes).

## Download & Run (Portable)

- Self-contained x64 build: the .NET 8 runtime and Windows App SDK are bundled in the package.
- Requirements: 64-bit Windows 10 (1809+) or Windows 11, plus an NVIDIA GPU with a working NVIDIA driver (`C:\Windows\System32\nvapi64.dll`).

Release artifacts (also attached to the [v1.8.0 Release](https://github.com/FantasyLevel/NvPanel/releases/tag/v1.8.0)):

| File | Purpose |
|---|---|
| `NVPanel-1.8.0-win-x64-portable.zip` | **For end users**: extract and run `NvPanel.exe`; `CreateShortcut.cmd` creates desktop / Start Menu shortcuts |
| `NVPanel-1.8.0-kit.zip` | **All-in-one kit**: runnable app + full source + docs & screenshots + build scripts |
| `NVPanel-1.8.0-source.zip` | **For developers**: full source, docs, screenshots and scripts |
| `NVPanel-1.8.0-win-x64-portable\` | Uncompressed portable folder, ready to copy to a USB drive |

Using it on another PC:

1. Copy `NVPanel-1.8.0-win-x64-portable.zip` and extract it anywhere (spaces and non-ASCII paths are fine).
2. Run `NvPanel.exe` (if SmartScreen appears, choose "More info → Run anyway").
3. Optional: run `CreateShortcut.cmd` to create Desktop / Start Menu shortcuts.
4. Open the **Driver** page to see NVAPI capability detection results for that machine.

> Copy the **whole folder**, not just `NvPanel.exe` — the self-contained WinUI 3 app needs the runtime DLLs and `resources.pri` next to the executable.

## Features

| Page | What it does |
|---|---|
| **Overview** | GPU model, driver, VBIOS, PCI ID, circular temperature gauge, GPU/VRAM usage, core/memory clocks (configurable sampling rate), current display mode, quick actions |
| **Display** | Resolution / refresh-rate switching with "Revert last"; NVIDIA Digital Vibrance (range/default/availability read from the driver, applies live, reset to default) |
| **3D Settings** | Global + per-program profiles (DRS). 16 common settings: Vertical Sync, Maximum Pre-rendered Frames, Power Management Mode, Preferred Refresh Rate, Triple Buffering, Threaded Optimization, Shader Cache, MSAA Mode/Level, FXAA, Transparency AA, Anisotropic Filtering, Texture Filtering Quality, Trilinear Optimization, Negative LOD Bias, Ambient Occlusion |
| **Fan** | Reads RPM/level/range per fan; when the driver exposes NVAPI FanCoolers control, supports manual speed (minimum 30%) and restoring automatic control, with an 85 °C watchdog and restore-on-exit. Unsupported GPUs show a clear capability verdict |
| **Panel Settings** | **Auto / Light / Dark theme** with 2-second smooth transitions; **Colorful / Monochrome palette**; **accent color** (8 preset swatches + HSV color wheel + brightness slider, default NVIDIA green); **English (default) / Simplified Chinese** live switching; show/hide sidebar pages; show/hide Overview components; **telemetry sampling rate** (Slow 2 s / Normal 1 s default / Fast 0.5 s); **Allow running as administrator** (remembered across launches via UAC, with Revoke); **launch at startup in the system tray** (hidden, no desktop window); **update checks** (auto check + Check now + ignore version / disable / update now); minimize/close hides to the **system tray** and keeps monitoring in the background; Restore Defaults. Changes apply immediately and are saved automatically |
| **Driver** | Hardware/driver details, NVAPI capability checks (temperature/usage/clocks/VRAM/fan/DVC/DRS), open the Classic NVIDIA Control Panel, copy diagnostics |

Program profiles: search and edit the driver's built-in presets (3706 on the test machine); click **Add Program** to pick any `.exe` — an existing profile is selected, otherwise a custom profile is created. Custom profiles can be deleted (with confirmation). Changes are written to the NVIDIA driver database immediately.

### First-run Setup Wizard (v1.8.0)

On the very first launch (no `settings.json`, `SetupCompleted` false) NV Panel shows a 5-step wizard before the main window:

1. **Language** — English (default) or Chinese (Simplified); the wizard switches its own labels immediately.
2. **Theme** — Dark (default) or Light.
3. **Palette** — Colorful (default) or Monochrome NVIDIA green.
4. **Launch at startup** — Yes (hidden in the system tray, `--tray` argument added to `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`, no desktop window) or No (default).
5. **Administrator privileges** — Skip as standard user (default, just click Finish) or enable persistent UAC elevation (elevates immediately when finishing).

All choices can be changed later in Panel Settings (the startup option has its own toggle there). The wizard never blocks the app: it can be dismissed only by stepping through the 5 pages (Back/Next available).

### Single Instance (v1.8.0)

- A named mutex (`Local\NvPanelSingleInstance`) guarantees only one NV Panel process runs per Windows session.
- Launching the exe again restores the existing window (even if hidden in the tray) and exits the second process. Elevation/revoke/update relaunches briefly overlap the old process, so the second instance retries for up to 2.5 seconds before deciding another instance is running.

### Updates (v1.8.0)

- **Automatic check**: 4 seconds after a normal launch (not in hidden `--tray` startup), if updates are not disabled, the app reads `https://github.com/FantasyLevel/NvPanel/releases.atom` (Atom feed — avoids unauthenticated GitHub API rate limits behind shared NAT), compares the latest release tag with the running version, skips the ignored version, and otherwise shows an **Update available** dialog.
- Dialog shows current/latest version, release notes (extracted from the feed), a link to the release page, and:
  - **Update now** — downloads `NVPanel-<version>-win-x64-portable.zip`, then starts a hidden PowerShell helper that waits for the app to exit, extracts the zip over the app folder and relaunches it (falls back to running the extracted copy if the folder is not writable).
  - **Ignore this version** — stores `IgnoredVersion`; future automatic checks skip that version only.
  - **Later** — closes the prompt; it may appear again next launch.
  - **Don't check for updates anymore** checkbox — sets `UpdatesDisabled=true` regardless of which button closes the dialog.
- Panel Settings → **Updates** provides an **Check for updates automatically** toggle, **Launch at startup in system tray** toggle, and **Check now** button (manual check always prompts even for an ignored version, and reports "You're up to date" or the error reason). If updates are disabled auto-check is skipped; manual check still works.

### Panel Settings, Themes and Localization

![Overview — light theme + purple monochrome](docs/screenshots/overview-light.png)

![Panel Settings — default English](docs/screenshots/panel.png)

- **Language**: the UI defaults to **English** (first run / no settings file); switch between English and Simplified Chinese in Panel Settings. The title bar, sidebar, every page, 3D setting names/descriptions/options, messages and dialogs all switch instantly; pages are rebuilt to fit text lengths. All documentation screenshots use the default English UI.
- **Theme mode**: `Auto / Light / Dark` (default Dark). Auto follows Windows `AppsUseLightTheme` and updates while running (checked every 2 s).
- **Palette**:
  - **Colorful** (default): NVIDIA green accent plus category colors (GPU green, VRAM blue, CLK amber, MEM purple, display blue, DVC purple, quick actions amber, etc.).
  - **Monochrome**: selecting any preset swatch (including NVIDIA green) or a custom color makes the accent, icon tiles, badges, selection states, sliders, toggles, primary buttons and graphs all use that single color. Errors stay red for clarity.
- **Accent color**: 8 presets (NVIDIA Green, Blue, Purple, Pink, Red, Orange, Teal, Slate) plus **Custom color…** with a 220×220 HSV color wheel (180 hue wedges + radial saturation overlay, drag to pick hue/saturation), a brightness slider, live swatch/hex preview and Apply/Cancel. Accent text, selection states, gauges, sliders, toggles and primary buttons derive their hover/pressed/foreground colors automatically with contrast-aware text; light mode uses light Mica or a light gradient fallback.
- **Theme transitions (v1.8.0)**: Light ↔ Dark captures the old window with `PrintWindow(PW_RENDERFULLCONTENT)` and cross-fades that real snapshot out over 2 seconds (no black blocks, blank frames or washed-out intermediate states; falls back to an old-backdrop fade if capture fails). Accent / Colorful ↔ Monochrome changes interpolate all shared theme brushes and resources in place over 2 seconds. No transition on startup or language changes.
- **Stable layout (v1.8.0)**: selection check marks on theme mode, palette, language and sampling speed buttons are always-present slots toggled by `Opacity`, so button sizes and label positions never shift when selection changes. Verified by comparing 49 text/button bounding rectangles in dark vs light (only live temperature/usage text differs).
- **Visible pages / Overview components**: hide Display, 3D Settings, Fan or Driver, and hide the stat cards, Current Display card or Quick Actions card. Hidden pages are removed from the sidebar and from Overview shortcuts; a single remaining Overview card expands to fill the row.
- **Telemetry sampling rate**: `Slow (2 s)`, `Normal (1 s, default)`, `Fast (0.5 s)`; changes the main telemetry timer interval immediately and updates the sidebar footer ("Live monitoring (every 1 s)").
- **Run as administrator (persistent since v1.6.0)**: Panel Settings → Live Monitoring & Elevation shows the current privilege badge (Standard user / Administrator). **Elevate & restart** saves `RunAsAdministrator=true` and relaunches via UAC (`Verb=runas`); the current process exits cleanly (restoring fan auto control and releasing NVAPI). Every later launch requests elevation automatically until the user clicks **Revoke**, which clears the flag and relaunches with the standard user token. Cancelling UAC keeps the app running and shows an InfoBar; cancelling at startup continues in standard mode with a warning.
- **System tray (v1.6.0)**: minimizing or closing the window hides it in the notification area while telemetry continues; left-click the tray icon to restore, right-click for **Open NV Panel** / **Exit** (only Exit actually quits and restores fan control / releases NVAPI). A one-time balloon is shown on first hide.
- **Display icon**: the old `16:9` square text tile was replaced by a line-art widescreen monitor icon (Overview Current Display, Display mode card, Panel Settings component list).
- **Settings persistence**: stored per Windows user in `%LOCALAPPDATA%\NVPanel\settings.json` (nothing written to the app folder). Fields: `Language`, `ThemeMode`, `AccentColor`, `ColorfulPalette`, `MonitoringSpeed`, `RunAsAdministrator`, and all `Show*` flags. Corrupt or missing files fall back to defaults (English, Dark, Colorful + NVIDIA green, Normal 1 s, Standard user, everything visible); **Restore Defaults** also resets these.
- **Adding another language**: add entries to the `Loc.cs` dictionary and a button in `PanelSettingsPage`; pages adapt automatically.

### Compatibility Handling

- **Temperature, VRAM, usage, clocks**: try structure versions in order and degrade gracefully; unsupported items show "—" instead of crashing.
- **GPU names**: normalizes the `NVIDIA` prefix — old drivers returning `NVS 5400M` and newer drivers returning `NVIDIA GeForce RTX …` both display cleanly without duplicated prefixes.
- **Fan speed & control**: modern `NvAPI_GPU_ClientFanCoolersGetStatus / GetControl / SetControl` interface (Turing / RTX and newer drivers) reads per-fan RPM/level/range and supports manual speed; legacy fallback `NvAPI_GPU_GetTachReading` for single RPM and `NvAPI_GPU_RestoreCoolerSettings` for auto control. If neither is available (e.g. NVS 5400M), the Fan page explains the detection result and the capability list marks it unsupported.
- **Digital Vibrance**: slider range and default come from the current display (usually 0–100, default 50); `DvcAvailable` disables the slider and explains why when the output does not support DVC (e.g. Optimus internal display).
- **3D setting availability**: at startup `NvAPI_DRS_EnumAvailableSettingIds` lists settings supported by the driver; unsupported ones are disabled with a "not supported by current driver" note. Write failures show a toast suggesting running as administrator.
- **Backdrop**: Mica on Windows 11; a dark/light gradient fallback on Windows 10.
- **Localization**: default English, Simplified Chinese switchable in Panel Settings; uses the system default font fallback.

### Known Limitations

- Controls only the **first physical NVIDIA GPU** and the **first NVIDIA display output** (fine for most single-GPU laptops/desktops; multi-GPU / per-display DVC is not supported yet).
- No overclocking, custom fan curves, custom resolutions or HDR/color calibration; fan control is a single fixed manual level.
- Manual fan control depends on the driver's private `ClientFanCoolers` interface: usually available on Turing / RTX and newer, partially available or missing on older cards. **Not yet verified on hardware with fan control** (the test machine's NVS 5400M does not expose it). Check that the Fan page reports "available" and reads back RPM before applying a manual speed.
- Manual fan speed only lasts for the current run: minimum level 30%, auto-restore at 85 °C, and restore to driver default on normal exit. If the process is killed or crashes the driver may keep the manual setting; reopen the app and click **Restore automatic control** or reboot.
- DRS option labels/values follow standard NVIDIA Profile Inspector semantics; if a driver rejects a value the app shows a "Save failed" toast and reloads the current value.
- On Optimus laptops where the internal panel is wired to the integrated GPU, Digital Vibrance may be unavailable (slider disabled with a note); 3D settings and monitoring still work.

## Tested Environment

- GPU: **NVIDIA NVS 5400M** (2 GB, Fermi / GF108)
- Driver: **389.08** (`r387_00`, VBIOS `70.08.b7.05.01`, PCI `10DE:0DEF`)
- OS: Windows 10 Pro for Workstations, Build 26300, 1600×900 @ 60 Hz
- Verified on this machine:
  - Temperature, VRAM, GPU/memory usage and clocks: working
  - Digital Vibrance read/write: 50 → 81 → 50
  - Resolution switching: 1600×900 → 1440×900 → revert
  - DRS global/per-program read/write, custom program profile add/delete, reset to defaults: working
  - Fan speed/control: missing `ClientFanCoolers` and `NVAPI_NOT_SUPPORTED` from Tach; Fan page shows the detection verdict and Driver page marks fan control unsupported
  - Panel Settings (v1.8.0): default English; English / Simplified Chinese live switching rebuilds pages; pages and Overview components can be hidden; settings persist in `%LOCALAPPDATA%\NVPanel\settings.json` across restarts
  - Themes & palettes: Colorful default and NVIDIA-green monochrome toggle and persist; all pages checked in Light + purple; color wheel picked a custom accent (brightness slider + Apply verified via UI Automation); switches, sliders and primary buttons follow the accent
  - Theme transitions (v1.8.0): light ↔ dark frame-by-frame confirmed real snapshot cross-fade over ~2 s with no black blocks/blank/washed-out frames; green → purple accent transition confirmed smooth brush interpolation
  - Sampling rate: switching to Fast (0.5 s) writes `MonitoringSpeed=fast`, updates the footer and timer interval
  - System tray: `WM_CLOSE` and minimize hide the window while the process keeps running; tray left-click callback restores it; right-click menu exposes Open NV Panel / Exit (real mouse click on elevated tray menus was not automated because of desktop overlays)
  - Administrator mode: elevation/revoke buttons, UAC cancel handling and `RunAsAdministrator` persistence implemented and compile-verified; actual UAC prompts were not clicked during automation
  - First-run wizard (v1.8.0): stepped through all 5 pages via UI Automation selecting Light + Monochrome + startup tray + skip admin; verified `SetupCompleted=true`, Light/Monochrome settings, and the `HKCU\...\Run\NVPanel` entry with `"<exe>" --tray`; wizard stays English unless Chinese is chosen and switches its labels live
  - Single instance (v1.8.0): launching with `--tray` starts hidden in the tray with no visible window; launching a second instance keeps exactly one process and restores the hidden window
  - Updates (v1.8.0): manual check reported "You're up to date (v1.8.0)"; with a temporary newer GitHub release the startup check showed the Update available dialog (release notes parsed from the Atom feed, Update now / Ignore this version / Later / Don't check for updates anymore); verified Ignore stores `IgnoredVersion` and the checkbox sets `UpdatesDisabled=true`; temporary test release was deleted afterwards
  - Self-contained release build started from `dist\win-x64` and from the extracted portable folder
- Note: tested only on the hardware/driver above. Other NVIDIA GPUs (GTX / RTX / Quadro) use generic NVAPI interfaces with capability detection and graceful degradation, but have not been verified card by card; **manual fan control has not been verified on hardware that supports it** (protocol follows Afterglow's NVAPI FanCoolers usage). On a new PC, check Driver → NVAPI capability detection and the Fan page first.

## Build & Package

The project builds with the standalone .NET 8 SDK (Visual Studio is not required):

```powershell
# Debug build
dotnet build .\NvPanel.csproj -c Debug -r win-x64

# Publish and create portable / source / kit packages under release\
powershell -ExecutionPolicy Bypass -File .\scripts\build-release.ps1 -DotNet "dotnet"
```

`scripts\build-release.ps1` runs `dotnet publish` (Release, win-x64, self-contained, Windows App SDK self-contained) → assembles the portable folder → zips with `tar.exe` → assembles the source package and all-in-one kit. `-SkipPublish` repackages from the existing `dist\win-x64`.

Key project settings:

- `WindowsPackageType=None` + `WindowsAppSDKSelfContained=true` + `SelfContained=true`: no installer, no MSIX, no runtime installation on target PCs
- `EnableMsixTooling=true`: uses the Windows App SDK PRI/MSIX build tasks instead of Visual Studio's AppxPackage tasks
- Version, product name and icon are maintained in `NvPanel.csproj`

## Project Structure

```
NvPanel.csproj            WinUI 3 project (.NET 8, x64, self-contained, v1.8.0)
App.xaml / App.xaml.cs    App resources (semantic brushes, styles) and startup / auto-elevation
MainWindow.xaml(.cs)      Custom title bar + sidebar + page host + tray + telemetry timer + theme transitions
Ui.cs                     Palette, cards, bubble badges, buttons, line-art icons, progress helpers
AppSettings.cs            Panel preferences (language, theme, accent, visibility, sampling, admin) and settings.json
ThemeManager.cs           Theme resolution (Auto/Light/Dark), accent derivation, resource updates, transition blending
Loc.cs                    Runtime localization: Chinese source strings -> English dictionary, Loc.T / Loc.F
Elevation.cs              Admin detection, UAC elevation and relaunch as standard user
TrayIcon.cs               Win32 notification-area icon and Open / Exit menu
WindowSnapshot.cs         PrintWindow snapshot used for the 2-second light/dark cross-fade
NvContext.cs              NVAPI lifetime, shared telemetry, Classic Control Panel launcher
Core/
  NvApi.cs                NVAPI: GPU info, temperature, VRAM/usage/clocks, fan status & control, DVC
  NvDrs.cs                DRS: global and per-program profiles, 16 setting definitions, availability and read/write
  DisplayNative.cs        Win32: resolution/refresh-rate enumeration, test and apply, device names
Views/
  OverviewPage.cs         Overview
  DisplayPage.cs          Display
  SettingsPage.cs         3D Settings
  FanPage.cs              Fan (RPM, manual control, safety)
  AboutPage.cs            Driver
  PanelSettingsPage.cs    Panel Settings (theme, accent, language, visibility, sampling, admin)
Assets/                   App icons (icon.png / app.ico)
docs/
  DESIGN.md               Architecture and design notes
  screenshots/            5 core English screenshots
scripts/
  build-release.ps1       Build and packaging script
  CreateShortcut.ps1/.cmd Portable shortcut helpers
```

## Safety & Notes

- All 3D settings are written through `NvAPI_DRS_SetSetting` into the NVIDIA driver's own profile database and persisted with `NvAPI_DRS_SaveSettings`; uninstalling this app does not affect saved settings.
- Selecting the driver default in global settings removes the override; per-program choices are always written explicitly so they can override global settings; reset removes all overrides managed by this app.
- Digital Vibrance is applied by the driver to the current display and is not reverted automatically on exit; click Reset Default to restore it.
- Manual fan speed lasts only for this run: minimum 30% (or the driver minimum), auto-restore at 85 °C, and `SetControl(auto)` / `RestoreCoolerSettings` on normal exit. If the process is killed, reopen the app and click Restore automatic control or reboot.
- Resolution switches are validated with `CDS_TEST` first, apply immediately and write to the registry; the Display page offers Revert last.
- This is an independent third-party UI, not affiliated with NVIDIA; it bundles no NVIDIA binaries and calls the target machine's driver-provided `nvapi64.dll` at runtime.
- License: **MIT** (see [LICENSE](LICENSE)); third-party references and components are listed in [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
