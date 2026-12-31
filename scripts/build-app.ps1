# Build the app for distribution with the MSBuild of Visual Studio, and copy the files to ship.
# The output of scripts/lint.sh is only a compile check: it needs an extra DLL.
param([string]$OutDir = 'artifacts/app')
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$vswhere = "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe"
$msbuild = & $vswhere -latest -products * -requires Microsoft.Component.MSBuild -find 'MSBuild\**\Bin\MSBuild.exe' | Select-Object -First 1
if (-not $msbuild) { throw 'build-app: MSBuild of Visual Studio was not found' }

$bin = Join-Path $root 'ReversiForm/bin/Release'
if (Test-Path $bin) { Remove-Item $bin -Recurse -Force }
& $msbuild (Join-Path $root 'ReversiForm/ReversiForm.csproj') -restore -t:Rebuild -nologo -v:minimal -warnaserror `
  -p:Configuration=Release -p:UseReferenceAssembliesPackage=true
if ($LASTEXITCODE -ne 0) { throw "build-app: MSBuild failed (exit $LASTEXITCODE)" }

$dlls = @(Get-ChildItem $bin -Filter *.dll -Recurse)
if ($dlls.Count) { throw "build-app: the app must not need a DLL: $($dlls.Name -join ', ')" }

$out = if ([IO.Path]::IsPathRooted($OutDir)) { $OutDir } else { Join-Path $root $OutDir }
New-Item $out -ItemType Directory -Force | Out-Null
Copy-Item "$bin/ReversiForm.exe", "$bin/ReversiForm.exe.config" $out
Get-ChildItem $out | Format-Table Name, Length
exit 0
