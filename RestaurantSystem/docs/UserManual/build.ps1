$ErrorActionPreference = 'Stop'
$folder = Split-Path -Parent $MyInvocation.MyCommand.Path
$edge = @(
  'C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe',
  'C:\Program Files\Microsoft\Edge\Application\msedge.exe'
) | Where-Object { Test-Path $_ } | Select-Object -First 1

if (-not $edge) { throw 'Microsoft Edge was not found. Install Edge or point $edge to a Chromium browser.' }

$manualHtml = Join-Path $folder 'manual.html'
$manualPdf = Join-Path $folder 'Arvex_User_Manual_BN.pdf'
$quickHtml = Join-Path $folder 'quick-guide.html'
$quickPng = Join-Path $folder 'Arvex_Quick_Workflow_BN.png'

& $edge --headless=new --disable-gpu --no-pdf-header-footer ("--print-to-pdf=$manualPdf") $manualHtml
Start-Sleep -Seconds 3
if (-not (Test-Path $manualPdf)) { throw 'PDF was not created.' }

& $edge --headless=new --disable-gpu --hide-scrollbars --force-device-scale-factor=1 `
  --window-size=1400,2000 ("--screenshot=$quickPng") $quickHtml
Start-Sleep -Seconds 3
if (-not (Test-Path $quickPng)) { throw 'PNG was not created.' }

Get-Item $manualPdf, $quickPng | Select-Object FullName, Length
