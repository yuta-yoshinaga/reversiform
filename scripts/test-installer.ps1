# Install, update, start and uninstall the app. Only for CI: it changes the Windows of the current user.
param(
  [Parameter(Mandatory)][string]$Installer,
  [Parameter(Mandatory)][string]$Version,
  [Parameter(Mandatory)][string]$LogDir
)
$ErrorActionPreference = 'Stop'
if (-not $env:CI) { throw 'test-installer: run this only in CI' }
$root = Split-Path $PSScriptRoot -Parent
$app = Join-Path $env:LOCALAPPDATA 'Programs\ReversiForm'
$settings = Join-Path $env:ProgramData 'Y.Y Magic\ReversiForm\AppSetting.xml'
$shipped = [ordered]@{
  'LICENSE' = "$root\LICENSE"
  'ReversiForm.exe' = "$root\artifacts\app\ReversiForm.exe"
  'ReversiForm.exe.config' = "$root\artifacts\app\ReversiForm.exe.config"
}
$shortcuts = @(
  (Join-Path ([Environment]::GetFolderPath('Programs')) 'ReversiForm.lnk'),
  (Join-Path ([Environment]::GetFolderPath('Desktop')) 'ReversiForm.lnk')
)
New-Item -ItemType Directory -Force $LogDir | Out-Null

function Assert($condition, $message) {
  if (-not $condition) { throw "test-installer: FAILED: $message" }
  Write-Host "ok: $message"
}
function Entries {
  @('HKCU:\Software', 'HKLM:\Software', 'HKLM:\Software\WOW6432Node' | ForEach-Object {
    Get-ItemProperty "$_\Microsoft\Windows\CurrentVersion\Uninstall\*" -ErrorAction SilentlyContinue
  } | Where-Object { $_.PSObject.Properties['DisplayName'] -and $_.DisplayName -like '*ReversiForm*' })
}
# PowerShell does not wait for a GUI program by itself.
function Run($file, $log, [switch]$MustFail) {
  $process = Start-Process $file -PassThru -ArgumentList '/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART', "/LOG=`"$LogDir\$log`""
  if (-not $process.WaitForExit(120000)) { $process.Kill(); throw "test-installer: FAILED: $log did not end in 2 minutes" }
  Assert (($process.ExitCode -ne 0) -eq [bool]$MustFail) "$log exit code is $($process.ExitCode)"
}
function AssertInstalled {
  $names = @(Get-ChildItem $app -Recurse -File -Force | Where-Object { $_.Name -notlike 'unins*' } | ForEach-Object { $_.Name } | Sort-Object)
  Assert (($names -join ',') -eq (@($shipped.Keys | Sort-Object) -join ',')) "the folder of the user holds the shipped files ($($names -join ', '))"
  foreach ($name in $shipped.Keys) {
    Assert ((Get-FileHash "$app\$name").Hash -eq (Get-FileHash $shipped[$name]).Hash) "$name equals the build"
  }
  $entries = @(Entries)
  Assert ($entries.Count -eq 1) "there is one entry in the list of apps ($($entries.Count))"
  Assert ($entries[0].DisplayVersion -eq $Version) "the entry shows $Version"
  Assert ($entries[0].PSPath -like '*HKEY_CURRENT_USER*') 'the entry belongs to the user, so no administrator is needed'
  foreach ($shortcut in $shortcuts) {
    Assert (Test-Path $shortcut) "$shortcut exists"
    Assert ((New-Object -ComObject WScript.Shell).CreateShortcut($shortcut).TargetPath -eq "$app\ReversiForm.exe") "$shortcut starts the app"
  }
}

Assert (-not (Test-Path $app)) 'nothing is installed yet'
$fileVersion = (Get-Item $Installer).VersionInfo.FileVersion.Trim()
Assert ($fileVersion -in $Version, "$Version.0") "the installer has version $Version ($fileVersion)"
$exeVersion = (Get-Item $shipped['ReversiForm.exe']).VersionInfo.FileVersion.Trim()
Assert ($exeVersion -eq "$Version.0") "ReversiForm.exe has version $Version ($exeVersion)"

Run $Installer 'install.log'
AssertInstalled

# An update must replace the files of the old version.
Set-Content "$app\ReversiForm.exe.config" 'old'
Run $Installer 'update.log'
AssertInstalled
& "$PSScriptRoot/smoke-app.ps1" "$app\ReversiForm.exe"

# Windows cannot delete a running program, so the uninstaller must not start its work.
$game = Start-Process "$app\ReversiForm.exe" -PassThru
try {
  foreach ($i in 1..60) {
    $game.Refresh()
    if ($game.HasExited -or $game.MainWindowHandle -ne 0) { break }
    Start-Sleep -Milliseconds 500
  }
  Assert (-not $game.HasExited -and $game.MainWindowHandle -ne 0) 'the installed app is open'
  Run "$app\unins000.exe" 'uninstall-while-open.log' -MustFail
  Start-Sleep -Seconds 2
  AssertInstalled
  Assert (-not $game.HasExited) 'the open game goes on'
  [void]$game.CloseMainWindow()
  Assert ($game.WaitForExit(10000)) 'the app ends when its window closes'
} finally {
  if (-not $game.HasExited) { $game.Kill() }
}

$record = Join-Path (Split-Path $settings -Parent) 'Record.xml'
if (-not (Test-Path $record)) { [IO.File]::WriteAllText($record, '<ReversiRecord />') }

# The exe can stay locked for a moment after the app has ended. The uninstaller must wait for that.
$lock = [IO.File]::Open("$app\ReversiForm.exe", 'Open', 'Read', 'Read')
$release = Start-ThreadJob { Start-Sleep -Milliseconds 1500; ($using:lock).Dispose() }
Run "$app\unins000.exe" 'uninstall.log'
$release | Receive-Job -Wait -AutoRemoveJob
# The uninstaller goes on in a copy of itself for a moment.
foreach ($i in 1..60) {
  $left = @(@($app) + $shortcuts | Where-Object { Test-Path $_ }) + @(Entries | ForEach-Object { $_.PSPath })
  if (-not $left) { break }
  Start-Sleep -Milliseconds 500
}
Assert (-not $left) "the uninstaller removes everything ($left)"
Assert (Test-Path $settings) 'the settings stay'
Assert (Test-Path $record) 'the record stays'
Write-Output 'test-installer: ok'
exit 0
