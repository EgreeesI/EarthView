<#
.SYNOPSIS
  Builds EarthView: downloads the NASA textures, prepares them, compiles the app and creates the installer.

.PARAMETER Months
  Blue Marble months (1–12) to bundle. The app blends smoothly between them based on the date.
  Each month adds ~155 MB to the installation (21600 × 10800 px). Default: January and July.

.PARAMETER SkipInstaller
  Do not create the installer (only the publish\ folder).

.EXAMPLE
  powershell -ExecutionPolicy Bypass -File .\build.ps1
  powershell -ExecutionPolicy Bypass -File .\build.ps1 -Months 1,4,7,10
#>
param(
    [int[]]$Months = @(1, 7),
    [switch]$SkipInstaller
)

$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$dl   = Join-Path $root 'downloads'
$data = Join-Path $root 'data'
$pub  = Join-Path $root 'publish'
$dist = Join-Path $root 'dist'
New-Item -ItemType Directory -Force -Path $dl, $data, $dist | Out-Null

function Step($t) { Write-Host ""; Write-Host "=== $t ===" -ForegroundColor Cyan }

# --- 1. .NET SDK -------------------------------------------------------------
Step '1/5 Kontrola .NET SDK'
$sdk = $null
try { $sdk = (& dotnet --list-sdks) 2>$null | Where-Object { $_ -match '^(8|9|10)\.' } } catch { }
if (-not $sdk) {
    Write-Host 'Chýba .NET SDK 8 alebo novší.' -ForegroundColor Yellow
    Write-Host 'Nainštaluj ho príkazom:  winget install Microsoft.DotNet.SDK.8' -ForegroundColor Yellow
    Write-Host 'alebo z https://dotnet.microsoft.com/download a spusti skript znova.'
    exit 1
}
Write-Host "OK: $($sdk | Select-Object -First 1)"

# --- 2. Stiahnutie dát ---------------------------------------------------------
Step '2/5 Sťahovanie textúr NASA (iba prvýkrát)'
$monthNames = @('january','february','march','april','may','june','july','august','september','october','november','december')
$base = 'https://assets.science.nasa.gov/content/dam/science/esd/eo/images'

function Get-File($url, $file) {
    if ((Test-Path $file) -and ((Get-Item $file).Length -gt 100000)) { Write-Host "  už stiahnuté: $(Split-Path $file -Leaf)"; return }
    Write-Host "  sťahujem $(Split-Path $file -Leaf) …"
    & curl.exe -L --fail --retry 3 --progress-bar -o "$file.part" $url
    if ($LASTEXITCODE -ne 0) { throw "Sťahovanie zlyhalo: $url" }
    Move-Item -Force "$file.part" $file
}

$dayJpgs = @{}
foreach ($m in $Months) {
    if ($m -lt 1 -or $m -gt 12) { throw "Neplatný mesiac: $m" }
    $mm = '{0:D2}' -f $m
    $name = "world.topo.bathy.2004$mm.3x21600x10800.jpg"
    $url = "$base/bmng/bmng-topography-bathymetry/$($monthNames[$m-1])/$name"
    $file = Join-Path $dl $name
    Get-File $url $file
    $dayJpgs[$m] = $file
}
$nightJpg = Join-Path $dl 'BlackMarble_2016_3km.jpg'
Get-File "$base/imagerecords/144000/144898/BlackMarble_2016_3km.jpg" $nightJpg

# záložná mapa oblakov (pre prvé spustenie bez internetu)
$cloudFallback = Join-Path $data 'clouds_fallback.jpg'
try { Get-File 'https://clouds.matteason.co.uk/images/4096x2048/clouds.jpg' $cloudFallback }
catch { Write-Host '  (záložné oblaky sa nepodarilo stiahnuť – aplikácia si ich stiahne sama)' -ForegroundColor Yellow }

# --- 3. Príprava textúr ---------------------------------------------------------
Step '3/5 Príprava textúr (dlaždice + kompresia BC1 + mipmapy)'
$tex = Join-Path $root 'tools\TexTool\TexTool.csproj'
& dotnet build $tex -c Release --nologo -v q
if ($LASTEXITCODE -ne 0) { throw 'Build TexTool zlyhal' }
$texExe = Join-Path $root 'tools\TexTool\bin\Release\net8.0-windows\TexTool.exe'

# odstránime mesiace, ktoré už nie sú požadované
Get-ChildItem $data -Filter 'day_*.evt' | ForEach-Object {
    $n = [int]($_.BaseName.Substring(4))
    if ($Months -notcontains $n) { Remove-Item $_.FullName }
}
foreach ($m in $Months) {
    $out = Join-Path $data ('day_{0:D2}.evt' -f $m)
    if (Test-Path $out) { Write-Host "  už pripravené: $(Split-Path $out -Leaf)"; continue }
    & $texExe evt $dayJpgs[$m] $out --tiles 4x2
    if ($LASTEXITCODE -ne 0) { throw 'TexTool zlyhal' }
}
$nightEvt = Join-Path $data 'night.evt'
if (-not (Test-Path $nightEvt)) { & $texExe evt $nightJpg $nightEvt --tiles 4x2; if ($LASTEXITCODE -ne 0) { throw 'TexTool zlyhal' } }
$daySmall = Join-Path $data 'day_small.jpg'
if (-not (Test-Path $daySmall)) { & $texExe preview $dayJpgs[$Months[0]] $daySmall --width 720 }
$nightSmall = Join-Path $data 'night_small.jpg'
if (-not (Test-Path $nightSmall)) { & $texExe preview $nightJpg $nightSmall --width 720 }

# --- 4. Kompilácia aplikácie -------------------------------------------------------
Step '4/5 Kompilácia EarthView'
if (Test-Path $pub) { Remove-Item -Recurse -Force $pub }
& dotnet publish (Join-Path $root 'src\EarthView\EarthView.csproj') -c Release -r win-x64 --self-contained true `
    -p:PublishSingleFile=false -p:DebugType=none -o $pub --nologo
if ($LASTEXITCODE -ne 0) { throw 'Kompilácia zlyhala' }
if (-not (Test-Path (Join-Path $pub 'data\night.evt'))) {
    New-Item -ItemType Directory -Force (Join-Path $pub 'data') | Out-Null
    Copy-Item (Join-Path $data '*') (Join-Path $pub 'data') -Recurse -Force
}
Write-Host "Aplikácia: $pub\EarthView.exe" -ForegroundColor Green

# --- 5. Inštalátor -----------------------------------------------------------------
Step '5/5 Inštalátor'
if ($SkipInstaller) { Write-Host 'Preskočené (-SkipInstaller).'; exit 0 }
$iscc = @(
    "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
    "$env:ProgramFiles\Inno Setup 6\ISCC.exe",
    "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe"
) | Where-Object { Test-Path $_ } | Select-Object -First 1
if ($iscc) {
    & $iscc /Q "/DSourceDir=$pub" "/DOutDir=$dist" (Join-Path $root 'installer\EarthView.iss')
    if ($LASTEXITCODE -ne 0) { throw 'Inno Setup zlyhal' }
    Write-Host "Inštalátor: $dist\EarthView-Setup.exe" -ForegroundColor Green
} else {
    Write-Host 'Inno Setup 6 nie je nainštalovaný – vytváram prenosný ZIP.' -ForegroundColor Yellow
    Write-Host '(Pre inštalátor: winget install JRSoftware.InnoSetup a spusti skript znova.)'
    $zip = Join-Path $dist 'EarthView-portable.zip'
    if (Test-Path $zip) { Remove-Item $zip }
    Compress-Archive -Path (Join-Path $pub '*') -DestinationPath $zip -CompressionLevel Optimal
    Write-Host "Prenosná verzia: $zip" -ForegroundColor Green
}
