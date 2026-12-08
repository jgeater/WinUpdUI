[CmdletBinding()]
param(
	[Parameter(Mandatory = $true)]
	[string]$OutputPath,

	[Parameter(Mandatory = $true)]
	[string]$StatePath
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$outputDirectory = Split-Path -Parent $OutputPath
$stateDirectory = Split-Path -Parent $StatePath
New-Item -ItemType Directory -Path $outputDirectory -Force | Out-Null
New-Item -ItemType Directory -Path $stateDirectory -Force | Out-Null

$mutex = New-Object System.Threading.Mutex($false, "Local\WinUpdUIDailyBuildVersion")
$lockAcquired = $false

try {
	$lockAcquired = $mutex.WaitOne([TimeSpan]::FromSeconds(30))
	if (-not $lockAcquired) {
		throw "Timed out waiting for the daily build version counter."
	}

	$now = Get-Date
	$dateKey = $now.ToString("yyyyMMdd")
	$buildNumber = 1

	if (Test-Path -LiteralPath $StatePath) {
		$state = (Get-Content -LiteralPath $StatePath -Raw).Trim()
		$parts = $state -split "\|"
		if ($parts.Length -eq 2 -and $parts[0] -eq $dateKey) {
			$previousBuildNumber = 0
			if ([int]::TryParse($parts[1], [ref]$previousBuildNumber)) {
				$buildNumber = $previousBuildNumber + 1
			}
		}
	}

	$version = "{0}.{1:D2}.{2:D2}.{3}" -f $now.Year, $now.Month, $now.Day, $buildNumber
	$assemblyInfo = @"
using System.Reflection;

[assembly: AssemblyVersion("$version")]
[assembly: AssemblyFileVersion("$version")]
[assembly: AssemblyInformationalVersion("$version")]
"@

	$utf8WithoutBom = New-Object System.Text.UTF8Encoding($false)
	[System.IO.File]::WriteAllText($OutputPath, $assemblyInfo, $utf8WithoutBom)
	[System.IO.File]::WriteAllText($StatePath, "$dateKey|$buildNumber", $utf8WithoutBom)

	Write-Output "Generated assembly version $version"
}
finally {
	if ($lockAcquired) {
		$mutex.ReleaseMutex()
	}
	$mutex.Dispose()
}
