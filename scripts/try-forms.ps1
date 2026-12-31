# Play in the real windows with the keyboard, start again from the save, and take pictures.
# Run it with Windows PowerShell, which uses the same .NET Framework as the app.
# It deletes the settings, the record and the save of the app, so it needs -Force outside of CI.
param([Parameter(Mandatory)][string]$Exe, [Parameter(Mandatory)][string]$OutDir, [switch]$Force)
$ErrorActionPreference = 'Stop'
if (-not $env:CI -and -not $Force) { throw 'try-forms: this deletes your settings and your record; add -Force to run it' }
Add-Type -AssemblyName System.Windows.Forms, System.Drawing
$app = [Reflection.Assembly]::LoadFrom((Resolve-Path $Exe).Path)
$formType = $app.GetType('ReversiForm.Reversi', $true)
$private = [Reflection.BindingFlags]'Instance,NonPublic,Public'
$data = Join-Path $env:ProgramData 'Y.Y Magic\ReversiForm'
if (Test-Path $data) { Get-ChildItem $data -Filter *.xml | Remove-Item }
New-Item $OutDir -ItemType Directory -Force | Out-Null
$OutDir = (Resolve-Path $OutDir).Path

function Get-Field($form, [string]$name) { return , $formType.GetField($name, $private).GetValue($form) }
function Wait-Until([scriptblock]$condition, [string]$what) {
  $deadline = (Get-Date).AddSeconds(30)
  while (-not (& $condition)) {
    if ((Get-Date) -gt $deadline) { throw "try-forms: waited too long for $what" }
    [Windows.Forms.Application]::DoEvents()
    Start-Sleep -Milliseconds 20
  }
}
function Assert([bool]$ok, [string]$what) { if (-not $ok) { throw "try-forms: failed: $what" }; "ok: $what" }
function Send-Key($form, [Windows.Forms.Keys]$key, [int]$times = 1) {
  $method = $formType.GetMethod('ProcessCmdKey', $private)
  for ($i = 0; $i -lt $times; $i++) { [void]$method.Invoke($form, @([Windows.Forms.Message]::new(), $key)) }
}
function Save-Picture($form, [string]$name) {
  [Windows.Forms.Application]::DoEvents()
  $bitmap = [Drawing.Bitmap]::new($form.Width, $form.Height)
  $form.DrawToBitmap($bitmap, [Drawing.Rectangle]::new(0, 0, $form.Width, $form.Height))
  $bitmap.Save((Join-Path $OutDir "$name.png"))
  $bitmap.Dispose()
}
function Open-Game([string]$moves) {
  $form = [Activator]::CreateInstance($formType)
  $form.Show()
  Wait-Until { (Get-Field $form 'drawText')[2, 4] -ne $null -and (Get-Field $form 'movesTextBox').Text -eq $moves } "a window with the moves '$moves'"
  return $form
}
function Test-Idle($form) { $play = Get-Field $form 'm_ReversiPlay'; return $play.mPlayLock -eq 0 -and $play.mResetPending -eq 0 }

# The first arrow shows the cursor in the middle, at e5. Black can play at e3.
$form = Open-Game ''
Send-Key $form Up 3
Save-Picture $form 'cursor'
Send-Key $form Enter
Wait-Until { (Get-Field $form 'movesTextBox').Text.StartsWith('1e3 2') -and (Test-Idle $form) } 'the answer of the CPU'
$moves = (Get-Field $form 'movesTextBox').Text
Assert ($moves.Split(' ').Count -ge 2) "the CPU played: $moves"
Assert (Get-Field $form 'undoButton').Enabled 'UNDO is enabled after a move'
Send-Key $form Escape
Save-Picture $form 'played'
$form.Close(); $form.Dispose()

$form = Open-Game $moves
Assert $true 'the game goes on after a restart'
Send-Key $form ([Windows.Forms.Keys]'Control,Z')
Wait-Until { (Get-Field $form 'movesTextBox').Text -eq '' -and (Test-Idle $form) } 'the undo'
Assert (-not (Get-Field $form 'undoButton').Enabled) 'UNDO is disabled without a move'
Assert (-not (Test-Path (Join-Path $data 'Save.xml'))) 'there is no save without a move'

# The strong CPU, player 2 and the dark theme.
$setting = Get-Field $form 'm_AppSettings'
$setting.mType = 2; $setting.mPlayer = 2; $setting.mTheme = 1
$formType.GetMethod('applyTheme', $private).Invoke($form, @())
Send-Key $form F2
Wait-Until { (Get-Field $form 'movesTextBox').Text.Split(' ').Count -eq 1 -and (Test-Idle $form) } 'the opening of the CPU'
Save-Picture $form 'dark'
$play = Get-Field $form 'm_ReversiPlay'
$point = $play.mReversi.getPoint(2, 0)
$watch = [Diagnostics.Stopwatch]::StartNew()
$formType.GetMethod('PlaySquare', $private).Invoke($form, @($point.y, $point.x))
Wait-Until { (Get-Field $form 'movesTextBox').Text.Split(' ').Count -ge 3 -and (Test-Idle $form) } 'the answer of the strong CPU'
"the strong CPU answered in $($watch.ElapsedMilliseconds) ms"

$settings = [Activator]::CreateInstance($app.GetType('ReversiForm.SettingForm', $true), @($setting.Clone()))
$settings.Show()
Save-Picture $settings 'setting'
$strong = $settings.GetType().GetField('radioButtonType3', $private).GetValue($settings)
Assert ($strong.Enabled -and $strong.Checked) 'the strong CPU can be chosen'
$settings.Close()
$form.Close(); $form.Dispose()
Get-ChildItem $data -Filter *.xml | Remove-Item
'try-forms: ok'
exit 0
