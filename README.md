# NV Panel

A WinUI 3 NVIDIA Control Panel for legacy GPUs and older drivers (e.g. NVS 5400M / driver 389.08). Self-contained portable x64 — no NVIDIA App, .NET runtime or Windows App Runtime installation needed.

![NV Panel Overview](docs/screenshots/overview.png)

> Module map and extension guide: [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md)  
> Design notes and implementation details: [docs/DESIGN.md](docs/DESIGN.md) (Chinese developer notes)  
> Release notes archive: [docs/releases](docs/releases)

## Download & run

Get the latest build from [Releases](https://github.com/FantasyLevel/NvPanel/releases/latest):

| File | Purpose |
|---|---|
| `NVPanel-<version>-win-x64-portable.zip` | **For users** — extract and run `NvPanel.exe`; `CreateShortcut.cmd` creates Desktop / Start Menu shortcuts |
| `NVPanel-<version>-kit.zip` | App + source + docs + screenshots |
| `NVPanel-<version>-source.zip` | Source, docs and screenshots |
| `SHA256SUMS.txt` | Checksums for the zips |

Requirements: 64-bit Windows 10 (1809+) or Windows 11, and an NVIDIA GPU with a working driver (`nvapi64.dll`).  
Copy the whole folder, not only `NvPanel.exe`. Default UI language is **English**; Simplified Chinese is switchable in Panel Settings.

## Features

- **Overview** — GPU model, driver, VBIOS, PCI ID, temperature gauge, usage, VRAM, clocks, current display mode, quick actions.
- **Monitor** — Task-Manager-style GPU-only graphs (utilization + 3D / framebuffer / video / bus, dedicated VRAM, temperature, core & memory clocks) with a rolling **60-second history**; refresh rate follows the telemetry sampling setting (2 s / 1 s / 0.5 s).
- **Display** — resolution / refresh-rate switching with Revert; NVIDIA Digital Vibrance (read/write/reset, capability-gated).
- **3D Settings** — global and per-program DRS profiles; 16 common settings; search, add/delete custom program profiles, reset defaults. Changes are written to the driver profile database.
- **Fan** — per-fan RPM/level/range; manual control and restore-auto when NVAPI FanCoolers is available (85 °C watchdog; restored on exit). Unsupported GPUs show a clear verdict.
- **Driver** — hardware details, NVAPI capability checks, Classic Control Panel shortcut, copy diagnostics.
- **Panel Settings**
  - Auto / Light / Dark theme with 2-second transitions; Colorful / Monochrome palette; 8 accent presets + HSV color wheel.
  - English / Simplified Chinese live switching; show/hide pages and Overview components.
  - Telemetry sampling speed (Slow 2 s / Normal 1 s / Fast 0.5 s).
  - System tray: minimize/close hides to tray and keeps monitoring; tray tooltip shows live temperature/GPU/VRAM; right-click menu has Open, Panel Settings, Mini monitor, Theme, Pause/Resume monitoring, Check for updates, Exit.
  - **Mini monitor overlay** — NVIDIA-App-style transparent floating text in the top-left corner (temperature, GPU, VRAM, clocks). With Advanced Controls enabled it also shows engine utilization, processor/video clocks, fan RPM and power placeholder.
  - **Updates** — automatic check via GitHub Releases Atom feed, background prefetch, SHA-256 verified against the published `SHA256SUMS.txt`, Update now (backup → self-replace → relaunch), Ignore this version, disable checks, Stable/Preview channel, install from offline zip, roll back to the kept previous version.
  - **Administrator mode** — Elevate & restart is remembered on later launches; Revoke relaunches as standard user.
  - **Launch at startup in system tray** (hidden, `--tray`, per-user Run entry).
  - **Restore Defaults** resets language/theme/visibility/sampling/updates/admin flags.
- **Advanced Controls (Phase 1, experimental, admin-only)** — hidden by default; enable "Advanced menu" in Panel Settings while running as administrator.
  - Manual fan speed + 4-node temperature fan curve (40/55/70/85 °C, 2 s update, 85 °C watchdog, session-only).
  - Read-only core / memory / processor / **video engine (NVENC/NVDEC)** clocks and capability checks.
  - Power-limit read/write is **not implemented in Phase 1** (planned for Phase 2 on supported GPUs such as RTX 5060); the dash is not a hardware verdict.
- **First-run wizard** — Language → Theme → Palette → Startup tray → Administrator (skippable).
- **Single instance** — second launch restores the existing window and exits (no duplicate processes).

## Compatibility & safety notes

- Controls the first physical NVIDIA GPU and first NVIDIA display output only; no multi-GPU / multi-display DVC yet.
- Fan manual control/fan curve require NVAPI FanCoolers (typically Turing / RTX and newer); legacy cards may only report RPM or nothing. **Fan control/curve and Phase-2 clocks/power have not yet been verified on hardware that exposes them** — NVS 5400M does not.
- Manual fan / fan curve apply only for the current session; exiting, revoking administrator or turning off Advanced menu stops the curve and restores automatic fan control. Pausing monitoring also restores automatic fan control before sampling stops.
- Digital Vibrance persists in the driver after exit; click Reset Default to restore. Resolution changes are pre-tested with `CDS_TEST` and provide Revert.
- Independent third-party UI, not affiliated with NVIDIA; no NVIDIA binaries are bundled.

Tested on: NVIDIA NVS 5400M (2 GB), driver 389.08, Windows 10 Pro for Workstations, 1600×900 @ 60 Hz. See README history / DESIGN for the per-feature verification matrix.

## Build

Requires the .NET 8 SDK (Visual Studio not required):

```powershell
dotnet build .\NvPanel.csproj -c Debug -r win-x64

# Build portable / kit / source zips under release\
powershell -ExecutionPolicy Bypass -File .\scripts\build-release.ps1 -DotNet dotnet
```

Releases are built by GitHub Actions from a clean `v*` tag (`.github/workflows/release.yml`): the workflow verifies that the tag matches the project version, builds the packages, checks the embedded version/commit, and publishes the zips with `SHA256SUMS.txt`.

Source strings are English; Simplified Chinese translations live in `Loc.cs` (the optional dictionary). English is also the default and fallback language.

Logs: `%LOCALAPPDATA%\NVPanel\logs\nvpanel.log`  
Settings: `%LOCALAPPDATA%\NVPanel\settings.json`  
App version is defined in `NvPanel.csproj` (`Version` / `InformationalVersion` / `AssemblyVersion` / `FileVersion`).

## Project layout

```
Core/      NvApi (split into Models/Interop/Telemetry/Fan/Display partials), NvDrs
           (public API + Interop + DrsCatalog/DrsModels), DisplayNative
Views/     Overview, Monitor, Display, 3D Settings (split by modes/rows/profiles/actions),
           Fan, Driver, Advanced Controls, Panel Settings (split by appearance/updates/admin/
           monitoring/controls)
*.cs       MainWindow (split by tray/navigation/theme/monitoring partials), Palette + Ui,
           AppSettings, Loc, NvContext, ThemeManager, UpdateService (feed/cache/installer),
           UpdateUI, tray/overlay/wizard/single-instance/logging helpers
docs/      ARCHITECTURE.md (module map + extension guide), DESIGN.md, releases/, screenshots
scripts/   build-release.ps1, CreateShortcut.ps1/.cmd
.github/   CI build + release workflows
```

## License

MIT — see [LICENSE](LICENSE) and [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
