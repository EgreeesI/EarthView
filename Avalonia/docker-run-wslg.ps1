<#
  Spustí EarthView v Dockeri ako bežné okno Windows 11 cez WSLg (experimentálne).
  Vyžaduje Docker Desktop s WSL 2 a Windows 11 so zapnutým WSLg (predvolene zapnuté).
  Ak sa okno neobjaví, použi .\docker-run-browser.ps1.
#>
param([string]$TimeZone = '')
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'docker-common.ps1')

$tz = Get-IanaTimeZone $TimeZone
docker rm -f earthview-wslg *> $null
docker run -d --name earthview-wslg `
    -v /run/desktop/mnt/host/wslg/.X11-unix:/tmp/.X11-unix `
    -v /run/desktop/mnt/host/wslg:/mnt/wslg `
    -v earthview-home:/home/earthview `
    -e DISPLAY=:0 -e WAYLAND_DISPLAY=wayland-0 -e XDG_RUNTIME_DIR=/mnt/wslg/runtime-dir `
    -e PULSE_SERVER=/mnt/wslg/PulseServer -e TZ=$tz -e EARTHVIEW_MODE=wslg `
    earthview:latest | Out-Null
if ($LASTEXITCODE -ne 0) { throw 'Kontajner sa nepodarilo spustiť.' }
Write-Host 'EarthView sa spúšťa cez WSLg – okno by sa malo objaviť o pár sekúnd.' -ForegroundColor Green
Write-Host 'Ak nie: docker logs earthview-wslg   (a skús .\docker-run-browser.ps1)'
