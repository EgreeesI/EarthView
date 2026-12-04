<#
  EarthView (Avalonia) – postaví Docker obraz s linuxovou verziou.
  Predpoklad: Docker Desktop beží a v koreni projektu je priečinok data\ (vytvorí ho .\build.ps1).
  Použitie (z priečinka Avalonia):  .\docker-build.ps1
#>
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$csproj = Join-Path $PSScriptRoot 'EarthView.Avalonia\EarthView.Avalonia.csproj'
$version = ([xml](Get-Content $csproj -Raw)).Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1

if (-not (Get-Command docker -ErrorAction SilentlyContinue)) { throw 'Docker nie je nainštalovaný alebo nie je v PATH (Docker Desktop).' }
docker info *> $null
if ($LASTEXITCODE -ne 0) { throw 'Docker Desktop nebeží – spusti ho a skús znova.' }
if (-not (Test-Path (Join-Path $root 'data\night.evt'))) {
    throw "Chýbajú textúry v $root\data. Najprv spusti v koreni projektu .\build.ps1 -SkipInstaller."
}

Write-Host "Staviam obraz earthview:$version (prvýkrát to trvá niekoľko minút)..." -ForegroundColor Cyan
docker build -f (Join-Path $PSScriptRoot 'docker\Dockerfile') -t "earthview:$version" -t earthview:latest $root
if ($LASTEXITCODE -ne 0) { throw 'docker build zlyhal' }
Write-Host "Hotovo: earthview:$version" -ForegroundColor Green
Write-Host 'Spustenie v prehliadači: .\docker-run-browser.ps1'
