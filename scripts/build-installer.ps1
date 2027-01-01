# Build the per-user installer with Inno Setup 6. Only CI runs the installer test.
param([Parameter(Mandatory)][string]$Version, [string]$AppDir = 'artifacts/app', [string]$OutDir = 'artifacts/installer', [ValidateSet('yes','no')][string]$CloseApps = 'yes')
$ErrorActionPreference = 'Stop'
if ($Version -notmatch '^\d+\.\d+\.\d+$') { throw "build-installer: invalid version '$Version'" }
$root = Split-Path $PSScriptRoot -Parent
$iscc = "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe"
if (-not (Test-Path $iscc -PathType Leaf)) { throw "build-installer: Inno Setup compiler was not found: $iscc" }
$app = if ([IO.Path]::IsPathRooted($AppDir)) { $AppDir } else { Join-Path $root $AppDir }
$outputDir = if ([IO.Path]::IsPathRooted($OutDir)) { $OutDir } else { Join-Path $root $OutDir }
if (-not (Test-Path (Join-Path $app 'ReversiForm.exe') -PathType Leaf)) { throw "build-installer: app executable was not found: $app" }
New-Item -ItemType Directory -Force $outputDir | Out-Null
$script = Join-Path $root 'installer/ReversiForm.iss'
& $iscc "/DAppVersion=$Version" "/DAppDir=$app" "/DCloseApps=$CloseApps" "/O$outputDir" $script
if ($LASTEXITCODE -ne 0) { throw "build-installer: ISCC failed (exit $LASTEXITCODE)" }
$output = Join-Path $outputDir "ReversiForm-Setup-$Version.exe"
if (-not (Test-Path $output -PathType Leaf)) { throw "build-installer: installer was not created: $output" }
Get-Item $output | Format-Table Name, Length
exit 0
