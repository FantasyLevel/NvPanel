# NV Panel Architecture

This document describes the module layout and the usual extension points. The app is a WinUI 3 desktop application written in C# code-behind, with small static service classes instead of a DI container. Large classes are split into focused partial files so a feature area can be changed without scrolling through one giant file.

## Module map

### App shell and window services
| File(s) | Responsibility |
|---|---|
| `App.xaml.cs` | Startup, single-instance handoff, global exception handling, best-effort fan restore, logging |
| `MainWindow.xaml.cs` | Window fields, construction, startup/restart lifecycle, scheduled update check |
| `MainWindow.Tray.cs` | Native window hook, close/minimize-to-tray, tray actions, mini monitor, exit |
| `MainWindow.Navigation.cs` | Page construction, navigation selection, localized chrome text, footer/status, visibility rules, window sizing |
| `MainWindow.Theme.cs` | Theme transitions, accent color animation, backdrop/title-bar theming, auto light/dark following |
| `MainWindow.Monitoring.cs` | Pause/resume monitoring, fan watchdog safety on pause, sidebar telemetry, tray/overlay live updates |
| `SingleInstance.cs`, `Elevation.cs`, `StartupManager.cs` | Single-instance mutex, UAC elevation/restart helpers, per-user startup entry |
| `TrayIcon.cs`, `MiniMonitorWindow.cs`, `WindowSnapshot.cs`, `SetupWizard.cs` | Tray icon/menu, layered overlay window, theme transition screenshot, first-run wizard |

### State, localization and shared UI
| File(s) | Responsibility |
|---|---|
| `AppSettings.cs` | `settings.json` load/save (atomic temp-file replace), defaults, reset, change events |
| `Loc.cs` | Single English-key → Simplified Chinese dictionary; English is the default and fallback |
| `Logger.cs` | `AppVersion` metadata helper and rotating file logger (`Logger`) |
| `NvContext.cs` | NVAPI lifecycle, telemetry snapshots, async refresh gate, 85°C fan watchdog, exit restore |
| `MonitorHistory.cs` | 60-second rolling telemetry history for Monitor graphs |
| `Palette.cs` | Theme colors/colors brushes, accent tint cache, hero background |
| `Ui.cs` | Reusable control factories (text, cards, buttons, badges, icons, layout helpers) |

### Core (NVAPI / DRS / display native)
| File(s) | Responsibility |
|---|---|
| `Core/NvApi.Models.cs` | `GpuInfo`, `FanInfo`, `GpuTelemetry`, `NvDisplayInfo`, `NvApiException` |
| `Core/NvApi.Interop.cs` | NVAPI entry point IDs, delegates, native structs, allocation/version helpers |
| `Core/NvApi.cs` | NVAPI instance fields, interface loading, GPU info, `Dispose` |
| `Core/NvApi.Telemetry.cs` | Display enumeration, temperature/memory/usage/clocks sampling, fan status sampling |
| `Core/NvApi.Fan.cs` | Manual fan control (30% safety floor), restore automatic fan, status text |
| `Core/NvApi.Display.cs` | Digital Vibrance writes |
| `Core/NvDrs.cs` | Public DRS API: availability, read/write/reset settings, profiles, create/delete custom profiles |
| `Core/NvDrs.Interop.cs` | DRS entry points, lazy tolerant initialization, structs, session, low-level read/write/save helpers |
| `Core/DrsModels.cs` | DRS setting/profile/read models |
| `Core/DrsCatalog.cs` | The 16 built-in 3D setting definitions and groups (data-only extension point) |
| `Core/DisplayNative.cs` | Win32 display mode enumeration/switching with `CDS_TEST` validation |

### Page modules
| File(s) | Responsibility |
|---|---|
| `Views/OverviewPage.cs` | GPU summary, temperature gauge, display card, quick actions |
| `Views/MonitorPage.cs` | Task-Manager-style GPU graphs and 60-second history |
| `Views/DisplayPage.cs` | Resolution/refresh switching, Revert, Digital Vibrance |
| `Views/SettingsPage.cs` | Page shell, fields, constructor, toast overlay |
| `Views/SettingsPage.Modes.cs` | Global/program mode switching, empty state, selected summary |
| `Views/SettingsPage.Rows.cs` | Setting row controls, group icons/brushes, availability checks, load/apply snapshot |
| `Views/SettingsPage.Profiles.cs` | Program profile list, search/render, profile selection |
| `Views/SettingsPage.Actions.cs` | Reset, add/delete profile dialogs, toast |
| `Views/FanPage.cs` | Per-fan status, manual fan control, restore auto |
| `Views/AboutPage.cs` | Driver/hardware details and capability checks |
| `Views/AdvancedControlsPage.cs` | Phase-1 manual fan/fan curve, 85°C watchdog, read-only clocks/power status |
| `Views/PanelSettingsPage.cs` | Page shell, cards assembled in order, settings save/reset |
| `Views/PanelSettingsPage.Appearance.cs` | Theme mode, palette, accent presets, color wheel |
| `Views/PanelSettingsPage.Updates.cs` | Auto-update/channel/offline install/rollback card |
| `Views/PanelSettingsPage.Admin.cs` | Administrator gate and advanced-menu toggle |
| `Views/PanelSettingsPage.Monitoring.cs` | Sampling-speed selector |
| `Views/PanelSettingsPage.Controls.cs` | Language buttons, visibility toggle rows, section header helper |

### Updates
| File(s) | Responsibility |
|---|---|
| `UpdateService.cs` | Version comparison, GitHub Atom release lookup, HTTP helpers |
| `UpdateService.Cache.cs` | Download, cache, prefetch, SHA256, published `SHA256SUMS.txt` comparison |
| `UpdateService.Installer.cs` | Apply/rollback PowerShell helpers, backup, offline package inspection |
| `UpdateUI.cs` | Update dialogs, install/rollback buttons, progress and status UI |

## Common extension tasks

### Add a 3D setting
1. Add one `DrsSettingDef` entry in `Core/DrsCatalog.cs` (existing group or a new group returned by `Build()` and `Groups`).
2. Add the English label/description/option strings as keys in `Loc.cs` if Chinese translation is wanted.
3. No page code change is needed; `SettingsPage` builds rows from `DrsCatalog.All`.

### Add a settings field / toggle
1. Add a property to `AppSettings` plus validation/default in `Load`/constructor and include it in `ResetToDefaults` if needed.
2. Add an event only if live widgets outside the settings page must react; hook/unhook it in `MainWindow` constructor/`Closed`.
3. Add UI in the matching `Views/PanelSettingsPage.*.cs` partial file and English + Chinese entries in `Loc.cs`.

### Add a new page
1. Create `Views/YourPage.cs` (`UserControl`, plus `SetVisible`/`OnActivated` if it follows existing page conventions).
2. Add the nav button and fallback English label in `MainWindow.xaml`, then wire the field and dictionary entry in `MainWindow.xaml.cs` / `MainWindow.Navigation.cs`.
3. Add factory/visibility/activation lines in `MainWindow.Navigation.cs` (`CreatePages`, `SelectPage`, `ApplyChromeText`, optionally `IsPageAvailable`/`ApplyVisibilitySettings`).
4. If optional, add a `Show*Page` property to `AppSettings`, a toggle in `PanelSettingsPage`, and `Loc.cs` entries.

### Add an NVAPI capability
1. Add delegate/struct/entry-point ID in `Core/NvApi.Interop.cs` and a field/load line in `Core/NvApi.cs` (optional interfaces use `TryGet`).
2. Put telemetry logic in `NvApi.Telemetry.cs`, fan logic in `NvApi.Fan.cs`, display logic in `NvApi.Display.cs`, and expose data through the existing model/telemetry types.
3. Keep the core safety rules in the core layer (for example the 30% fan floor and restore-auto path).

### Change update behavior
- Feed parsing/version rules: `UpdateService.cs`.
- Cache/hash/prefetch/checksum: `UpdateService.Cache.cs`.
- Apply/rollback/offline scripts: `UpdateService.Installer.cs`.
- Dialogs/progress: `UpdateUI.cs`.

## Localization and build rules
- Source strings are English. Add `["English text"] = "中文"` to `Loc.cs` for optional Chinese; missing keys fall back to English.
- UI code must not contain Chinese literals; use `Loc.T("English")` / `Loc.F("English {0}", arg)`.
- New `.cs`/`.xaml` files under `Core/`, `Views/` and the project root are included automatically by the SDK and copied into source packages by `scripts/build-release.ps1`; new top-level folders must be added to `$sourceDirs` there.
- Release workflow: `.github/workflows/release.yml` builds from a clean `v*` tag; CI builds Debug and Release on `main`/PRs.

## Design guardrails
- Do not leave a manual fan curve running without the 85°C watchdog: pause, exit, revoke admin, and disabling Advanced Controls must stop the curve and restore automatic fan control.
- Keep fan safety clamps in `NvApi.SetFanManual`, not only UI sliders.
- Download cache verification is not enough by itself; installed updates must match the release's published `SHA256SUMS.txt`.
- Partial classes share one instance; keep fields and helpers in the partial file that owns them to avoid a new monolith by another name.
