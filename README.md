# Windows Update Diagnostic Tool

A Windows desktop application for diagnosing, monitoring, and configuring Windows Update. Built with WPF and .NET Framework 4.7.2, it provides a clean Windows 11-inspired UI for IT professionals and power users who need visibility into their Windows Update environment.

## Features

### 🔍 Diagnostics
Runs a comprehensive suite of automated checks to identify common Windows Update issues:
- **Windows Update Service** (wuauserv) — status check
- **BITS** (Background Intelligent Transfer Service) — status check
- **Cryptographic Services** — status check
- **Windows Installer Service** — status check
- **Disk Space** — flags low space that would block updates
- **Pending Reboot** — detects reboot-required registry flags
- **Update Database** — checks integrity of the Windows Update data store
- **Network Connectivity** — verifies connectivity to Windows Update endpoints
- **System Integrity** — checks for corruption that could affect update installation
- **Update Restrictions** — identifies update pauses/restrictions from local settings and update-ring policy sources

Each check reports a **Pass / Warning / Error** status with a description and recommended remediation steps where applicable.

### 📦 Available Updates
Queries the Windows Update API for all pending software updates, displaying:
- Update title and KB article number
- Download size
- Category
- Download status (downloaded vs. not downloaded)

### ⏳ Pending Updates
Lists updates that have been downloaded but are waiting to be installed.

### 📋 Update History
Shows the history of previously installed updates including title, KB number, install date, and result status. It scans the full available Windows Update history, deduplicates repeated operations by update identity/date, sorts entries newest-first, and displays the five most recent entries for each category, including Defender/definition updates. The nested history pane supports mouse-wheel scrolling and forwards scrolling to the main page only at its boundaries.

### ⚙️ Configuration
Reads and displays the current Windows Update configuration from the registry and WUA API:
- **Update Server Settings** — WSUS server, status server, target group
- **Auto Update Settings** — AU option, scheduled install day/time, NoAutoUpdate flag
- **Last Update Information** — last successful search and download timestamps
- **Service Status** — live status of all Windows Update-related services
- **MDM / Intune Status** — explicitly shows whether the machine is detected as actively Intune-managed
- **MDM Policies** — any Mobile Device Management policies affecting Windows Update
- **Delivery Optimization** — effective Delivery Optimization settings (same output model as `Get-DOConfig`)
  - Includes settings returned by `Get-DOConfig` plus Intune/PolicyManager values from `HKLM\SOFTWARE\Microsoft\PolicyManager\current\device\DeliveryOptimization`
  - Deduplicates setting names and filters provider/write metadata such as `_ProviderSet`, `_WinningProvider`, `_LastWrite`, and `knobs_Dirty`
  - Surfaces collection errors directly in the Configuration view
- **Delivery Optimization Jobs** — current DO job status fields matching `Get-DeliveryOptimizationStatus | Select-Object FileId, SourceURL, Status, DownloadDuration, DownloadMode, BytesFromPeers, BytesFromHTTP, BytesFromLanPeers, BytesFromGroupPeers, BytesFromInternetPeers`
  - Jobs are rendered with per-job separators for readability
  - Duplicate field lines are preserved exactly as reported (no artificial suffixes)

### 🛠️ Repair (Administrator only)
Provides guided one-click remediation actions for common Windows Update and Intune servicing problems:
- **Group Policy Cache Reset** — removes local `registry.pol` and runs `gpupdate /force`.
- **Rebuild Windows Update DB** — stops `wuauserv`, `bits`, `cryptsvc`, clears `SoftwareDistribution` and BITS queue files, resets `catroot2`, then restarts services.
- **Reset Delivery Optimization** — stops `DoSvc`, clears DO cache (cmdlet first, folder fallback), and restarts the service.
- **Re-register WU DLLs** — re-registers core Windows Update/BITS COM DLLs.
- **Restart Intune IME** — restarts `IntuneManagementExtension` when the device is detected as actively Intune-managed.
- **Trigger Intune/MDM Sync** — starts EnterpriseMgmt `PushLaunch` task(s) to force immediate policy re-application when the device is detected as actively Intune-managed.
- **Reboot / Clear Pending Reboot** — checks uptime at click time:
  - uptime > 5 minutes: standard reboot
  - uptime ≤ 5 minutes: clears pending-reboot registry indicators instead

Every repair action requires elevation and is disabled when the app is not running as administrator. Intune-specific repair actions are additionally disabled on devices that do not have an active Intune-specific enrollment. Missing services/tasks are reported in a clear dialog or status message instead of as application crashes.

Security teams can review the exact commands, services, registry keys, scheduled tasks, and filesystem changes in [REPAIR_ACTIONS.md](REPAIR_ACTIONS.md).

> **Security software note:** Local security applications, endpoint protection, application control, antivirus, or tamper-protection tools may block, quarantine, delay, or reverse some repair operations. This can affect service stops/restarts, file or registry cleanup, DLL registration, scheduled-task execution, and reboot or pending-reboot actions. If an action is blocked, review the local security application logs or request an approved exception before retrying.

## Display and DPI behavior

The main window was originally fixed at `1200 × 700` device-independent pixels. On a 1080p monitor, Windows DPI scaling can make the effective window larger (approximately `1500 × 875` at 125% or `1800 × 1050` at 150%), while the taskbar and monitor edges reduce the actual available work area.

The recommended Windows sizing behavior is:

- Clamp the window to `SystemParameters.WorkArea` instead of assuming the full screen is usable.
- Start around 85–90% of the available work-area size and apply smaller minimum and maximum bounds.
- Keep the application per-monitor-DPI aware.
- Use a practical minimum and maximum window size rather than a fixed 1200 × 700-only layout.
- Preserve the existing scrollable content panes so high-DPI and small-screen layouts remain usable.

## Screenshots

> *(Add screenshots here after first release)*

## Requirements

| Requirement | Minimum |
|---|---|
| OS | Windows 10 or Windows 11 |
| .NET Framework | 4.7.2 |
| Privileges | Administrator (recommended for full functionality) |

> ⚠️ The application will run without administrator privileges but some checks and queries may return limited or no data.

## Installation

1. Download the latest release from the [Releases](https://github.com/jgeater/WinUpdUI/releases) page
2. Extract the zip file
3. Right-click `WinUpdUI.exe` → **Run as administrator**

No installer is required. The application is portable and self-contained.

## Building from Source

### Prerequisites
- Visual Studio 2019 or later
- .NET Framework 4.7.2 SDK
- Windows 10/11 SDK (for WUApiLib COM interop)

### Steps

```bash
git clone https://github.com/jgeater/WinUpdUI.git
cd WinUpdUI
```

Open `WinUpdUI.slnx` in Visual Studio, set the configuration to **Release**, and build the solution (**Ctrl+Shift+B**).

The output will be in `WinUpdUI\bin\Release\`.

Assembly and file versions are generated automatically before compilation as `<year>.<month>.<day>.<daily-build-number>`. The build counter is stored in the intermediate `obj` directory, resets when the date changes or the build directory is cleaned, and generated version attributes are not checked into source control.

## Changelog

See [CHANGELOG.md](CHANGELOG.md) for the complete release and development history.

## Project Structure

```
WinUpdUI/
├── MainWindow.xaml               # Main UI layout
├── MainWindow.xaml.cs            # UI logic and event handlers
├── App.xaml                      # Application resources and styles
├── WindowsUpdateDiagnostics.cs   # Diagnostic checks engine
├── WindowsUpdateManager.cs       # Windows Update API (WUApiLib) wrapper
├── WindowsUpdateConfiguration.cs # Registry and WUA configuration reader
└── ViewportWidthConverter.cs     # WPF layout utility converter

REPAIR_ACTIONS.md                 # Security reference for all Repair operations
```

## License

This project is open source. See [LICENSE](LICENSE) for details.
