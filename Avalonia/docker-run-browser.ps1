<#
  Spustí EarthView v Dockeri a otvorí ho v prehliadači (noVNC) na http://localhost:6080
  Nastavenia a cache sa ukladajú do Docker zväzku "earthview-home".
  Parametre:  -Width 1600 -Height 900   (veľkosť virtuálnej obrazovky)
              -TimeZone Europe/Bratislava
#>
param([int]$Width = 1600, [int]$Height = 900, [string]$TimeZone = '')
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'docker-common.ps1')

$tz = Get-IanaTimeZone $TimeZone
docker rm -f earthview *> $null
docker run -d --name earthview `
    -p 127.0.0.1:6080:6080 `
    -v earthview-home:/home/earthview `
    -e TZ=$tz -e EARTHVIEW_MODE=browser -e SCREEN_WIDTH=$Width -e SCREEN_HEIGHT=$Height `
    earthview:latest | Out-Null
if ($LASTEXITCODE -ne 0) { throw 'Kontajner sa nepodarilo spustiť (postavil si obraz cez .\docker-build.ps1?)' }

Write-Host "EarthView sa spúšťa (časové pásmo $tz)..." -ForegroundColor Cyan
for ($i = 0; $i -lt 30; $i++) {
    try { Invoke-WebRequest -UseBasicParsing http://localhost:6080/ -TimeoutSec 2 | Out-Null; break } catch { Start-Sleep -Seconds 1 }
}
Start-Process 'http://localhost:6080/'
Write-Host 'Otvorené v prehliadači: http://localhost:6080' -ForegroundColor Green
Write-Host 'Zastavenie: .\docker-stop.ps1   ·   Záznam: docker logs earthview'
