# Repair Actions Security Reference

This document describes the exact effects of the actions exposed by WinUpdUI's **Repair** section. It is intended to help security, endpoint protection, and application-control teams evaluate or approve the operations.

## Common requirements and behavior

- All repair actions require WinUpdUI to be running as an administrator.
- Intune actions are available only when WinUpdUI detects an active Intune-specific MDM enrollment.
- Operations run locally and do not send repair commands to a remote service.
- Repair operations wait up to 30 seconds for Windows services to stop or start.
- Endpoint protection, EDR, application control, antivirus, or tamper protection may block file deletion, registry changes, service control, PowerShell, scheduled tasks, COM registration, or reboot commands.
- A security exception should be scoped to the WinUpdUI executable and the specific child processes, services, registry keys, and paths listed below. Do not broadly exempt `%WINDIR%` or PowerShell unless required by organizational policy.

## 1. Group Policy Cache Reset

### Operations

1. Checks for and deletes:
   - `%WINDIR%\System32\GroupPolicy\Machine\registry.pol`
2. Runs:
   - `%WINDIR%\System32\gpupdate.exe /force`

### Security-relevant activity

- Deletes a protected local Group Policy cache file.
- Starts `gpupdate.exe` as a child process.
- Refreshes computer and user policy; refreshed policy may change settings on the endpoint.

### Expected impact

Local machine policy cache is removed and rebuilt by Group Policy refresh. This does not delete Group Policy objects or remove an applicable domain/MDM policy.

## 2. Rebuild Windows Update Database

### Services stopped and restarted

- `wuauserv` — Windows Update
- `bits` — Background Intelligent Transfer Service
- `cryptsvc` — Cryptographic Services

### Files and directories changed

1. Recursively deletes:
   - `%WINDIR%\SoftwareDistribution`
2. Deletes files matching `qmgr*.dat` from:
   - `%ProgramData%\Microsoft\Network\Downloader`
3. If present, recursively deletes an earlier backup directory:
   - `%WINDIR%\System32\catroot2.old`
4. Renames:
   - `%WINDIR%\System32\catroot2`
   - to `%WINDIR%\System32\catroot2.old`
5. Restarts `wuauserv`, `bits`, and `cryptsvc`.

### Security-relevant activity

- Uses the Windows Service Control Manager to stop and start system services.
- Recursively deletes Windows Update metadata, downloaded update content, BITS queue state, and catalog-store data.
- Renames a protected system directory.

### Expected impact

Windows must rebuild update metadata, BITS queue state, and catalog-signature data. Active downloads and queued BITS jobs can be removed or restarted. The services are restarted in a `finally` path even if cleanup reports an error.

## 3. Reset Delivery Optimization

### Operations

1. Starts or ensures the following service is running:
   - `DoSvc` — Delivery Optimization
2. Runs hidden, non-interactive PowerShell with execution policy bypass for that process:
   - `powershell.exe -NoProfile -NonInteractive -ExecutionPolicy Bypass -Command ...`
3. Enumerates jobs with `Get-DeliveryOptimizationStatus` and deletes jobs with a `FileId` using:
   - `Delete-DeliveryOptimizationCache -FileId <FileId> -IncludePinnedFiles -Force -ErrorAction Stop`
4. Attempts a full cache deletion using:
   - `Delete-DeliveryOptimizationCache -IncludePinnedFiles -Force -ErrorAction Stop`
5. Stops `DoSvc`.
6. Clears the contents of these directories without deleting the root directories:
   - `%WINDIR%\ServiceProfiles\NetworkService\AppData\Local\Microsoft\Windows\DeliveryOptimization\Cache`
   - `%WINDIR%\ServiceProfiles\NetworkService\AppData\Local\Microsoft\Windows\DeliveryOptimization\State`
7. Restarts `DoSvc`.

### Security-relevant activity

- Starts PowerShell with `-ExecutionPolicy Bypass`; no script file is downloaded or executed.
- Uses built-in Delivery Optimization PowerShell/CIM functionality to delete job and cache records, including pinned files.
- Recursively deletes cache and state content under the `NetworkService` profile.
- Stops and starts `DoSvc`.

### Expected impact

Delivery Optimization downloads, cached content, peer/CDN state, and job records are removed. Applications or Windows features currently using Delivery Optimization may recreate jobs after the service restarts.

## 4. Re-register Windows Update DLLs

The action runs this command silently for each DLL that exists:

- `regsvr32.exe /s "%WINDIR%\System32\<dll>"`

### DLLs evaluated

- `atl.dll`
- `urlmon.dll`
- `msxml3.dll`
- `wuapi.dll`
- `wuaueng.dll`
- `wuaueng1.dll`
- `wups.dll`
- `wups2.dll`
- `wuwebv.dll`
- `wucltux.dll`
- `wudriver.dll`
- `qmgr.dll`
- `qmgrprxy.dll`

### Security-relevant activity

- Starts `%WINDIR%\System32\regsvr32.exe` repeatedly.
- Invokes the registration entry point of Windows system DLLs, which may update COM registration data in the registry.
- Performs no DLL download, replacement, or modification; it only registers existing in-box files.

### Failure handling

Protected or unavailable DLLs can be blocked by security controls. Per-DLL failures are summarized in a details dialog instead of terminating the application. Some protected components may be skipped.

## 5. Restart Intune Management Extension

### Eligibility

The action is enabled only when an active Intune-specific enrollment is detected.

### Operations

1. Verifies that the following service exists:
   - `IntuneManagementExtension`
2. Stops the service if it is running.
3. Starts the service if it is stopped.

### Security-relevant activity

- Uses the Windows Service Control Manager to stop and start the Intune Management Extension.
- No registry or file data is directly deleted by this action.

### Failure handling

If the service is not installed, WinUpdUI reports that fact and performs no restart.

## 6. Trigger Intune/MDM Device Sync

### Eligibility

The action is enabled only when an active Intune-specific enrollment is detected.

### Operations

1. Runs hidden, non-interactive PowerShell with execution policy bypass for that process:
   - `powershell.exe -NoProfile -NonInteractive -ExecutionPolicy Bypass -Command ...`
2. Uses `Get-ScheduledTask` to find tasks where:
   - task name is `PushLaunch`
   - task path is under `\Microsoft\Windows\EnterpriseMgmt\`
3. Starts every matching task with:
   - `Start-ScheduledTask -InputObject <task> -ErrorAction Stop`

### Security-relevant activity

- Starts PowerShell with `-ExecutionPolicy Bypass`; no external script is downloaded or written.
- Enumerates and starts local EnterpriseMgmt scheduled tasks.
- Causes the device's existing management agent to check in with its configured MDM service and apply available policies.

### Failure handling

If no `PushLaunch` task exists, WinUpdUI reports that no matching task was found.

## 7. Reboot / Clear Pending Reboot

The action checks system uptime at click time and asks the user to confirm **Yes**, **No**, or **Cancel** before making any change.

### Uptime greater than 5 minutes

Runs:

- `shutdown.exe /r /t 0`

This initiates an immediate standard Windows reboot.

### Uptime 5 minutes or less

Deletes the following registry keys or key trees if they exist:

- `HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Component Based Servicing\RebootPending`
- `HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Component Based Servicing\RebootInProgress`
- `HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Component Based Servicing\PackagesPending`
- `HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\WindowsUpdate\Auto Update\RebootRequired`
- `HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\WindowsUpdate\Auto Update\PostRebootReporting`

Also deletes these values if present:

- `HKLM\SYSTEM\CurrentControlSet\Control\Session Manager\PendingFileRenameOperations`
- `HKLM\SOFTWARE\Microsoft\Updates\UpdateExeVolatile`

### Security-relevant activity

- Can request an immediate reboot of the endpoint.
- Can delete pending-reboot registry markers and pending file-rename state.
- Does not alter update installation files directly.

### Operational warning

Clearing pending-reboot indicators does not complete the work that Windows recorded as requiring a reboot. It is intended to recover from stale reboot state shortly after startup; clearing these values while a required update operation is still incomplete may cause that operation to remain pending or be re-detected later.

## Suggested review scope for security teams

When reviewing an endpoint exception, validate the following activity types together with the exact paths and service/task names above:

- Child processes: `gpupdate.exe`, `powershell.exe`, `regsvr32.exe`, and `shutdown.exe`
- Service control: `wuauserv`, `bits`, `cryptsvc`, `DoSvc`, and `IntuneManagementExtension`
- Scheduled task: `PushLaunch` under `\Microsoft\Windows\EnterpriseMgmt\`
- File deletion/rename under Windows Update, BITS, Delivery Optimization, Group Policy, and `catroot2` locations
- Registry writes under the pending-reboot keys and values listed above
- COM/DLL registration updates caused by `regsvr32.exe`

A narrowly scoped temporary exception is recommended for the exact action being performed. Security teams should retain endpoint telemetry and correlate it with the WinUpdUI repair action initiated by the administrator.
