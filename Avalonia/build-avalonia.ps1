<#
  Preloží Avalonia verziu EarthView natívne (bez Dockera).
    .\build-avalonia.ps1                 -> Windows (win-x64)
    .\build-avalonia.ps1 -Runtime linux-x64
  Výstup: Avalonia\publish\<runtime>\  (textúry sa pribalia z ..\data, ak existujú)
#>
param([ValidateSet('win-x64', 'linux-x64', 'linux-arm64', 'osx-x64', 'osx-arm64')][string]$Runtime = 'win-x64')
$ErrorActionPreference = 'Stop'
$proj = Join-Path $PSScriptRoot 'EarthView.Avalonia\EarthView.Avalonia.csproj'
$out = Join-Path $PSScriptRoot "publish\$Runtime"
if (Test-Path $out) { Get-ChildItem -LiteralPath $out -Force | Remove-Item -Recurse -Force }
dotnet publish $proj -c Release -r $Runtime --self-contained true -p:DebugType=none -o $out --nologo
if ($LASTEXITCODE -ne 0) { throw 'Preklad zlyhal' }
$exe = if ($Runtime -like 'win-*') { 'EarthView.exe' } else { 'EarthView' }
Write-Host "Hotovo: $out\$exe" -ForegroundColor Green
