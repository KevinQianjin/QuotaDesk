$ErrorActionPreference='Stop'
$old=Join-Path $env:RUNNER_TEMP 'QuotaDesk-prior.exe'
Invoke-WebRequest -UseBasicParsing 'https://github.com/KevinQianjin/QuotaDesk/releases/download/v2.24.0/QuotaDesk-2.24.0.exe' -OutFile $old
if ((Get-FileHash $old).Hash -ne 'f4507e9cde693e9ffacafe517d50b3215e038b23d1998fb40276aa6c8bb10fc6') { throw 'Unexpected prior release.' }
Add-Type -AssemblyName System.Windows.Forms
$lib=[Reflection.Assembly]::LoadFile($old)
$flags=[Reflection.BindingFlags]'Public,NonPublic,Static'
$display=$lib.GetType('QuotaDesk.DisplayOptions').GetMethod('Defaults',$flags).Invoke($null,[object[]]@($false))
$display.Theme='dark'
$display.Typeface='Arial'
$display.ShowDeepSeekUsd=$true
$data=[Activator]::CreateInstance($lib.GetType('QuotaDesk.Records'),$true)
$data.Display=$display
$file=Join-Path $env:LOCALAPPDATA 'QuotaDesk\records.json'
$store=$lib.GetType('QuotaDesk.RecordStore').GetConstructor([type[]]@([string])).Invoke([object[]]@([string]$file))
$store.Save($data)
$exe=Join-Path $env:RUNNER_TEMP 'QuotaDesk-2.25.0\QuotaDesk-2.25.0.exe'
$new=[Reflection.Assembly]::LoadFile($exe)
$newStore=$new.GetType('QuotaDesk.RecordStore').GetConstructor([type[]]@([string])).Invoke([object[]]@([string]$file))
$value=$newStore.Load()
if ($value.Display.Typeface -ne 'Arial' -or $value.Display.Theme -ne 'dark' -or !$value.Display.ShowDeepSeekUsd) { throw 'Upgrade did not retain the old display options.' }
$process=Start-Process -FilePath $exe -PassThru
try {
  $limit=(Get-Date).AddSeconds(20)
  do { Start-Sleep -Milliseconds 160; $process.Refresh() } until ($process.MainWindowTitle -eq '額度總覽 2.25.0' -or $process.HasExited -or (Get-Date) -gt $limit)
  if ($process.MainWindowTitle -ne '額度總覽 2.25.0') { throw 'Packaged upgrade failed to open.' }
  Write-Host 'Upgraded actual 2.24.0 settings and opened the packaged application with the retained theme, font and currency choice.'
} finally { if (!$process.HasExited) { Stop-Process -Id $process.Id } }
