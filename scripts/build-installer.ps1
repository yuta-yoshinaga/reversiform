# Build the per-user installer with Inno Setup 6. Only CI runs the installer test.
param([Parameter(Mandatory)][string]$Version)
$ErrorActionPreference = 'Stop'
if ($Version -notmatch '^\d+\.\d+\.\d+$') { throw "build-installer: invalid version '$Version'" }
$root = Split-Path $PSScriptRoot -Parent
$iscc = "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe"
if (-not (Test-Path $iscc -PathType Leaf)) { throw "build-installer: Inno Setup compiler was not found: $iscc" }
$script = Join-Path $root 'installer/ReversiForm.iss'
& $iscc "/DAppVersion=$Version" $script
if ($LASTEXITCODE -ne 0) { throw "build-installer: ISCC failed (exit $LASTEXITCODE)" }
$output = Join-Path $root "artifacts/installer/ReversiForm-Setup-$Version.exe"
if (-not (Test-Path $output -PathType Leaf)) { throw "build-installer: installer was not created: $output" }
Get-Item $output | Format-Table Name, Length
exit 0
