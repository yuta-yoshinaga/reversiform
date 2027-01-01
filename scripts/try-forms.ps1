# Play in the real windows with the keyboard, start again from the save, and take pictures.
# Run it with pwsh on the same .NET as the app. This tests the DLL; smoke-app.ps1 and test-installer.ps1 start the shipped exe.
# It deletes the settings, the record and the save of the app, so it needs -Force outside of CI.
param([Parameter(Mandatory)][string]$Dll, [Parameter(Mandatory)][string]$OutDir, [switch]$Force)
$ErrorActionPreference = 'Stop'
if (-not $env:CI -and -not $Force) { throw 'try-forms: this deletes your settings and your record; add -Force to run it' }
Add-Type -AssemblyName System.Windows.Forms, System.Drawing
$app = [Reflection.Assembly]::LoadFrom((Resolve-Path $Dll).Path)
$programType = $app.GetType('ReversiForm.Program', $true)
$programType.GetMethod('ConfigureLook', [Reflection.BindingFlags]'Static,NonPublic,Public').Invoke($null, @())
$formType = $app.GetType('ReversiForm.Reversi', $true)
$private = [Reflection.BindingFlags]'Instance,NonPublic,Public'
$data = Join-Path $env:ProgramData 'Y.Y Magic\ReversiForm'
if (Test-Path $data) { Get-ChildItem $data -Filter *.xml | Remove-Item }
if (Test-Path (Join-Path $data 'Update.json')) { Remove-Item (Join-Path $data 'Update.json') -Force }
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
# A redraw after a change of the settings holds only the lock, and UNDO does nothing in that time.
function Test-Idle($form) {
  $play = Get-Field $form 'm_ReversiPlay'
  if ($play.mPlayLock -ne 0 -or $play.mResetPending -ne 0) { return $false }
  $lock = $play.GetType().GetField('_playLock', $private).GetValue($play)
  if (-not [Threading.Monitor]::TryEnter($lock)) { return $false }
  [Threading.Monitor]::Exit($lock)
  return $true
}

# Open the settings with the button of the window, and press buttons in them one after another.
function Use-Settings($form, [string[]]$buttons, [scriptblock]$change = {}) {
  $timer = [Windows.Forms.Timer]::new()
  $timer.Interval = 100
  $state = @{ Error = 'the settings did not open' }
  $timer.add_Tick({
    $dialog = [Windows.Forms.Application]::OpenForms | Where-Object { $_.GetType().Name -eq 'SettingForm' } | Select-Object -First 1
    if (-not $dialog) { return }
    $timer.Stop()
    try {
      & $change $dialog
      foreach ($name in $buttons) { $dialog.GetType().GetField($name, $private).GetValue($dialog).PerformClick() }
      if ($buttons -and $dialog.DialogResult -eq 'None') { throw "$buttons did not close the settings" }
      $state.Error = $null
    } catch { $state.Error = "$_" } finally { if ($dialog.Visible) { $dialog.Close() } }
  })
  $timer.Start()
  $formType.GetMethod('button2_Click', $private).Invoke($form, @($null, [EventArgs]::Empty))
  $timer.Dispose()
  if ($state.Error) { throw "try-forms: settings: $($state.Error)" }
}

# The first arrow shows the cursor in the middle, at e5. Black can play at e3.
$form = Open-Game ''
$area = [Windows.Forms.Screen]::FromControl($form).WorkingArea
Assert ($area.Contains($form.Bounds)) "the window $($form.Bounds) fits on the screen $area"
$square = (Get-Field $form 'tableLayoutPanel1').GetControlFromPosition(4, 4)
$old = $square.Image
[void]$old.GetPixel(0, 0)
Send-Key $form Up 3
Save-Picture $form 'cursor'
Assert (-not [object]::ReferenceEquals($old, $square.Image)) 'the square has a new picture'
# PowerShell hides the errors of properties, so call a method.
$freed = $false
try { [void]$old.GetPixel(0, 0) } catch { $freed = $true }
Assert $freed 'the old picture of a square is freed'
[void]$square.Image.GetPixel(0, 0)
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
$setting = Get-Field $form 'm_AppSettings'
$setting.mGameSpd = 0
$file = [IO.File]::ReadAllText((Join-Path $data 'AppSetting.xml'))
Use-Settings $form @('buttonDefault', 'buttonCancel')
Assert ([object]::ReferenceEquals($setting, (Get-Field $form 'm_AppSettings')) -and $setting.mGameSpd -eq 0) 'CANCEL keeps the settings after DEFAULT'
Use-Settings $form @()
Assert ([object]::ReferenceEquals($setting, (Get-Field $form 'm_AppSettings'))) 'closing the settings keeps them'
Assert ([IO.File]::ReadAllText((Join-Path $data 'AppSetting.xml')) -ceq $file) 'the settings file stays the same without SAVE'
Use-Settings $form @('buttonSave') { param($dialog) $dialog.GetType().GetField('themeComboBox', $private).GetValue($dialog).SelectedIndex = 2 }
Wait-Until { (Get-Field $form 'm_ReversiPlay').mSetting.mTheme -eq 2 -and (Test-Idle $form) } 'the saved theme'
Assert ((Get-Field $form 'movesTextBox').Text -eq $moves) 'SAVE uses the theme and the game goes on'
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

$updater = $app.GetType('ReversiForm.UpdateHost', $true).GetMethod('Create').Invoke($null, @($form))
$settings = [Activator]::CreateInstance($app.GetType('ReversiForm.SettingForm', $true), @($setting.Clone(), $updater))
$updateGroup = $settings.GetType().GetField('groupBoxUpdate', $private).GetValue($settings)
$autoCheck = $settings.GetType().GetField('checkBoxUpdateAuto', $private).GetValue($settings)
Assert ($updateGroup.Enabled -and $autoCheck.Checked) 'the update settings are enabled and checked with an updater'
$autoCheck.Checked = $false
$settings.GetType().GetMethod('buttonCancel_Click', $private).Invoke($settings, @($null, [EventArgs]::Empty))
Assert ($updater.getAuto() -and -not (Test-Path (Join-Path $data 'Update.json'))) 'CANCEL does not save the update choice'
$saveUpdater = $app.GetType('ReversiForm.UpdateHost', $true).GetMethod('Create').Invoke($null, @($form))
$saveSettings = [Activator]::CreateInstance($app.GetType('ReversiForm.SettingForm', $true), @($setting.Clone(), $saveUpdater))
$saveSettings.GetType().GetMethod('buttonDefault_Click', $private).Invoke($saveSettings, @($null, [EventArgs]::Empty))
Assert ($saveSettings.GetType().GetField('checkBoxUpdateAuto', $private).GetValue($saveSettings).Checked) 'DEFAULT checks startup update'
$saveSettings.GetType().GetField('checkBoxUpdateAuto', $private).GetValue($saveSettings).Checked = $false
$saveSettings.GetType().GetMethod('buttonSave_Click', $private).Invoke($saveSettings, @($null, [EventArgs]::Empty))
Assert (-not $saveUpdater.getAuto() -and [IO.File]::ReadAllText((Join-Path $data 'Update.json')).Contains('"auto":false')) 'SAVE stores the update choice'
$cancelUpdater = $app.GetType('ReversiForm.UpdateHost', $true).GetMethod('Create').Invoke($null, @($form))
$cancelSettings = [Activator]::CreateInstance($app.GetType('ReversiForm.SettingForm', $true), @($setting.Clone(), $cancelUpdater))
$cancelSettings.GetType().GetField('checkBoxUpdateAuto', $private).GetValue($cancelSettings).Checked = $true
$cancelSettings.GetType().GetMethod('buttonCancel_Click', $private).Invoke($cancelSettings, @($null, [EventArgs]::Empty))
Assert (-not $cancelUpdater.getAuto()) 'CANCEL leaves the saved update choice unchanged'
$none = [Activator]::CreateInstance($app.GetType('ReversiForm.SettingForm', $true), @($setting.Clone(), $null))
Assert (-not $none.GetType().GetField('groupBoxUpdate', $private).GetValue($none).Enabled) 'the update settings are disabled without an updater'
foreach ($control in $none.Controls) {
  Assert ($control.Left -ge 0 -and $control.Top -ge 0 -and $control.Right -le $none.ClientSize.Width -and $control.Bottom -le $none.ClientSize.Height) "the $($control.Name) control fits in settings"
  if ($control -ne $none.GetType().GetField('groupBoxUpdate', $private).GetValue($none)) {
    $bounds = $none.GetType().GetField('groupBoxUpdate', $private).GetValue($none).Bounds
    Assert (-not $bounds.IntersectsWith($control.Bounds)) "the update group does not overlap $($control.Name)"
  }
}
$none.Dispose()
$settings = [Activator]::CreateInstance($app.GetType('ReversiForm.SettingForm', $true), @($setting.Clone(), $null))
$settings.Show()
Save-Picture $settings 'setting'
$strong = $settings.GetType().GetField('radioButtonType3', $private).GetValue($settings)
Assert ($strong.Enabled -and $strong.Checked) 'the strong CPU can be chosen'
$settings.Close()
$form.Close(); $form.Dispose()
Get-ChildItem $data -Filter *.xml | Remove-Item

# A settings file that cannot be read, and two windows that both finish a game.
[IO.File]::WriteAllText((Join-Path $data 'AppSetting.xml'), 'broken')
$first = Open-Game ''
$repaired = [IO.File]::ReadAllText((Join-Path $data 'AppSetting.xml')) -match '<ReversiSetting'
$second = Open-Game ''
foreach ($window in $first, $second) { $formType.GetMethod('GameResultMsg', $private).Invoke($window, @(1, 1, 2)) }
$wins = @(([xml][IO.File]::ReadAllText((Join-Path $data 'Record.xml'))).ReversiRecord.mWin.int)[2]
"the broken settings were replaced: $repaired; the record has $wins of 2 wins"
Assert $repaired 'new settings replace a broken file'
Assert ([int]$wins -eq 2) 'the record keeps the results of both windows'
# Another program holds the record while a game ends, so that result is saved with the next one.
$lock = [IO.File]::Open((Join-Path $data 'Record.xml'), 'Open', 'Read', 'Read')
$formType.GetMethod('GameResultMsg', $private).Invoke($first, @(1, 1, 2))
$lock.Dispose()
$formType.GetMethod('GameResultMsg', $private).Invoke($second, @(1, 1, 2))
$formType.GetMethod('GameResultMsg', $private).Invoke($first, @(1, 1, 2))
$wins = @(([xml][IO.File]::ReadAllText((Join-Path $data 'Record.xml'))).ReversiRecord.mWin.int)[2]
Assert ([int]$wins -eq 5) "a result is not lost when the record is locked: $wins of 5 wins"
foreach ($window in $first, $second) { $window.Close(); $window.Dispose() }
Get-ChildItem $data -Filter *.xml | Remove-Item
Remove-Item (Join-Path $data 'Update.json') -Force -ErrorAction SilentlyContinue
'try-forms: ok'
exit 0
