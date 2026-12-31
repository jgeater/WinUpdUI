# Changelog

All notable changes to WinUpdUI are documented in this file.

## Unreleased

### Added
- Automated assembly, file, and informational versions in `<year>.<month>.<day>.<daily-build-number>` format.
- Daily build counter stored under the build `obj` directory and reset when the date changes or build state is cleaned.
- Delivery Optimization effective configuration output equivalent to `Get-DOConfig` in Configuration.
- Intune/PolicyManager Delivery Optimization values from `HKLM\SOFTWARE\Microsoft\PolicyManager\current\device\DeliveryOptimization`.
- Delivery Optimization active-job status output equivalent to `Get-DeliveryOptimizationStatus`, with per-job separators.
- New Repair section between Configuration and Settings with seven one-click remediation actions for Windows Update and Intune.
- Uptime-sensitive reboot/pending-reboot repair action (reboot when uptime > 5 minutes, clear reboot indicators otherwise).
- Configuration status showing whether the device is actively Intune-managed, using active enrollment detection.

### Changed
- Main window sizing should account for Windows work area and WPF DPI scaling instead of assuming a fixed 1200 × 700 client area fits every 1080p display.
- Display sizing documentation now covers 125%/150% scaling, taskbar-reduced usable area, and the need for DPI-aware screen bounds.
- Update History now scans the full available Windows Update history.
- History entries are deduplicated by update identity and install date, then sorted newest-first.
- Every history category displays up to five of the most recent entries, including Defender/definition updates.
- Update restriction diagnostics now classify active update pauses as errors and identify pause source as local Settings UI or update-ring policy when detectable.
- Stopped Windows Update services configured for Manual or Trigger Start modes are no longer reported as warnings; explicit Disabled services remain warnings.
- MDM/Intune enrollment reporting now requires Intune-specific enrollment evidence and no longer treats registry key presence alone as proof.
- Dark-mode history headers use theme-aware ToggleButton and Expander styling for readable text and background contrast.
- Mouse-wheel scrolling now scrolls the history pane directly and forwards to the main page only at pane boundaries.
- `WindowsUpdateManager` now implements deterministic COM disposal for update sessions, searchers, history collections, and update entries.
- Diagnostics results are cleared before each new diagnostics run.
- Repair controls are now admin-gated and disabled for non-elevated sessions.
- Intune repair actions are disabled when the device does not have an active Intune-specific enrollment.
- Intune service, PushLaunch task, and protected-DLL failures now return clear status/details instead of crashing the application.

### Fixed
- Delivery Optimization policy settings are merged once, with metadata and duplicate names removed.
- Windows Update last installation and search-success timestamps now come from the WUA COM API when legacy registry values are unavailable.
- Delivery Optimization status PowerShell command quoting and repeated-line rendering.
- Delivery Optimization separator rows no longer show `=(not set)` artifacts or artificial duplicate suffixes.
- Repeated configuration loads no longer collide on duplicate dictionary keys in repeated-line sections.

## 2026-12-08

- Added automated assembly and file version generation.

## 2026-12-04

- Added resource and COM cleanup across update, history, diagnostics, and configuration workflows.

## 2026-12-03

- Added Delivery Optimization effective configuration and current job status sections.
- Fixed Delivery Optimization status command parsing and job separators.
- Improved history mouse-wheel scrolling and category readability.

## 2026-12-02

- Ported Delivery Optimization configuration collection concepts from WinUdateDiag.
- Expanded update pause source detection for local Settings UI and update-ring policy values.

## 2026-11-24

- Corrected stopped-service warning behavior.
- Improved MDM update policy and update-ring detection.

## 2026-11-23

- Added pause status detection for feature and quality updates.
- Changed active update pauses to diagnostic errors.
- Reduced false-positive Intune enrollment reporting.

## 2026-11-20

- Fixed missing last success and last search-success timestamps.

## 2026-11-19

- Improved dark-mode text readability in Update History and Settings.
- Added theme-aware Expander/chevron styling.

## 2026-10-20

- Updated update history listing behavior.

## 2026-09-03

- Added initial dark-mode implementation and update-history improvements.
