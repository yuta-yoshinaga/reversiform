# Publish the self-contained app for distribution with the .NET SDK.
param([string]$OutDir = 'artifacts/app', [string]$Version = '0.0.0')
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
if ($Version -notmatch '^\d+\.\d+\.\d+$') { throw "build-app: invalid version '$Version'" }

$project = Join-Path $root 'ReversiForm/ReversiForm.csproj'
$publish = Join-Path $root 'ReversiForm/bin/Release/net10.0-windows/win-x64/publish'
if (Test-Path $publish) { Remove-Item $publish -Recurse -Force }
$out = if ([IO.Path]::IsPathRooted($OutDir)) { $OutDir } else { Join-Path $root $OutDir }
$assetsPath = Join-Path $root 'ReversiForm/obj/project.assets.json'
& dotnet publish $project -c Release -p:Version=$Version -warnaserror
if ($LASTEXITCODE -ne 0) { throw "build-app: dotnet publish failed (exit $LASTEXITCODE)" }
if (-not (Test-Path $assetsPath -PathType Leaf)) { throw "build-app: NuGet assets file not found: $assetsPath" }

$assets = Get-Content $assetsPath -Raw | ConvertFrom-Json
$frameworks = @($assets.project.frameworks.PSObject.Properties)
if ($frameworks.Count -ne 1) { throw "build-app: expected exactly one framework in project.assets.json, found $($frameworks.Count)" }
$runtime = @($frameworks[0].Value.downloadDependencies | Where-Object { $_.name -ieq 'Microsoft.NETCore.App.Runtime.win-x64' })
if ($runtime.Count -ne 1) { throw 'build-app: runtime package Microsoft.NETCore.App.Runtime.win-x64 was not found exactly once in project.assets.json framework downloadDependencies' }
$packageName = 'microsoft.netcore.app.runtime.win-x64'
$versionRange = [string]$runtime[0].version
if ($versionRange -notmatch '^\[([^,\]]+),\s*([^\]]+)\]$') { throw "build-app: unexpected runtime package version range '$versionRange'" }
$packageVersion = $Matches[1]
$packageFiles = foreach ($folder in $assets.packageFolders.PSObject.Properties.Name) {
  Join-Path (Join-Path (Join-Path $folder $packageName) $packageVersion) 'LICENSE.TXT'
  Join-Path (Join-Path (Join-Path $folder $packageName) $packageVersion) 'THIRD-PARTY-NOTICES.TXT'
}
$license = $packageFiles | Where-Object { $_ -like '*LICENSE.TXT' -and (Test-Path $_ -PathType Leaf) } | Select-Object -First 1
$notices = $packageFiles | Where-Object { $_ -like '*THIRD-PARTY-NOTICES.TXT' -and (Test-Path $_ -PathType Leaf) } | Select-Object -First 1
if (-not $license -or -not $notices) { throw "build-app: LICENSE.TXT or THIRD-PARTY-NOTICES.TXT not found for $packageName $packageVersion in NuGet package folders" }
$published = @(Get-ChildItem $publish -File -Force -Recurse)
if ($published.Count -ne 1 -or $published[0].Name -ne 'ReversiForm.exe') {
  throw "build-app: publish must contain only ReversiForm.exe, found: $($published.Name -join ', ')"
}
New-Item $out -ItemType Directory -Force | Out-Null
Copy-Item (Join-Path $publish 'ReversiForm.exe') (Join-Path $out 'ReversiForm.exe') -Force
Copy-Item $license (Join-Path $out 'DOTNET-LICENSE.txt') -Force
Copy-Item $notices (Join-Path $out 'DOTNET-THIRD-PARTY-NOTICES.txt') -Force
$names = @(Get-ChildItem $out -File -Force | ForEach-Object Name | Sort-Object)
if (($names -join ',') -ne 'DOTNET-LICENSE.txt,DOTNET-THIRD-PARTY-NOTICES.txt,ReversiForm.exe') {
  throw "build-app: output must contain exactly the exe and .NET notices, found: $($names -join ', ')"
}
Get-ChildItem $out | Format-Table Name, Length
exit 0
