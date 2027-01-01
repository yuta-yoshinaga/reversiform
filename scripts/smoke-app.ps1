# Start the app, wait for its main window, and close it. A crash shows another title or none.
param([Parameter(Mandatory)][string]$Exe, [string]$Title = 'Reversi', [int]$TimeoutSeconds = 30, [string]$Screenshot)
$ErrorActionPreference = 'Stop'
# The record of the games may follow the name.
$pattern = "^$([regex]::Escape($Title))( - |$)"
$stdout = [System.IO.Path]::GetTempFileName()
$process = $null
$oldHttpsProxy = $env:HTTPS_PROXY
try {
  # Nothing listens there, so the app cannot ask GitHub, whose newer release would open a question.
  $env:HTTPS_PROXY = 'http://127.0.0.1:9'
  $process = Start-Process (Resolve-Path $Exe) -PassThru -RedirectStandardOutput $stdout
  $deadline = (Get-Date).AddSeconds($TimeoutSeconds)
  do {
    Start-Sleep -Milliseconds 500
    $process.Refresh()
    if ($process.HasExited) { throw "smoke-app: the process ended at once (exit $($process.ExitCode))" }
  } until ($process.MainWindowTitle -match $pattern -or (Get-Date) -gt $deadline)
  # An error dialog may follow the first window.
  Start-Sleep -Seconds 3
  $process.Refresh()
  if ($process.HasExited) { throw "smoke-app: the process ended after its window opened (exit $($process.ExitCode))" }
  if ($process.MainWindowTitle -notmatch $pattern) { throw "smoke-app: the window title is '$($process.MainWindowTitle)', not '$Title'" }
  if (-not $process.Responding) { throw 'smoke-app: the window does not respond' }
  if ($Screenshot) {
    # PrintWindow also draws the part of the window that does not fit on the screen.
    Add-Type -AssemblyName System.Drawing
    Add-Type -Namespace Smoke -Name Native -MemberDefinition @'
[DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr window, int[] rect);
[DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr window, IntPtr dc, uint flags);
'@
    $rect = [int[]]::new(4)
    if (-not [Smoke.Native]::GetWindowRect($process.MainWindowHandle, $rect)) { throw 'smoke-app: cannot read the window size' }
    $bitmap = [System.Drawing.Bitmap]::new($rect[2] - $rect[0], $rect[3] - $rect[1])
    $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
    $dc = $graphics.GetHdc()
    $drawn = [Smoke.Native]::PrintWindow($process.MainWindowHandle, $dc, 2)
    $graphics.ReleaseHdc($dc)
    if (-not $drawn) { throw 'smoke-app: cannot draw the window' }
    New-Item (Split-Path $Screenshot) -ItemType Directory -Force | Out-Null
    $bitmap.Save((Join-Path (Resolve-Path (Split-Path $Screenshot)) (Split-Path $Screenshot -Leaf)))
    $graphics.Dispose()
    $bitmap.Dispose()
  }
  [void]$process.CloseMainWindow()
  if (-not $process.WaitForExit(10000)) { throw 'smoke-app: the window did not close' }
  Get-Content $stdout | ForEach-Object { "app: $_" }
  # LoadSettingXml() is expected on a first start without a settings file.
  $startupErrors = @(Get-Content $stdout | Where-Object { $_ -match '^(FormMain\(|SaveSettingXml\(|SaveXmlFile\(|SaveGame\()' })
  if ($startupErrors.Count -gt 0) { throw "smoke-app: startup exception: $($startupErrors -join [Environment]::NewLine)" }
  Write-Output "smoke-app: ok (window '$($process.MainWindowTitle)')"
} finally {
  if ($process -and -not $process.HasExited) { Stop-Process -Id $process.Id -Force }
  Remove-Item $stdout -Force -ErrorAction SilentlyContinue
  if ($null -eq $oldHttpsProxy) { Remove-Item Env:HTTPS_PROXY -ErrorAction SilentlyContinue } else { $env:HTTPS_PROXY = $oldHttpsProxy }
}
exit 0
