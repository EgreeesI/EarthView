# Spoločné funkcie pre docker-run-*.ps1

function Get-IanaTimeZone([string]$preferred) {
    if ($preferred) { return $preferred }
    # PowerShell 7 / .NET 6+ vie previesť časové pásmo Windows na IANA (napr. Europe/Bratislava)
    $id = [TimeZoneInfo]::Local.Id
    $m = [TimeZoneInfo].GetMethod('TryConvertWindowsIdToIanaId', [type[]]@([string], [string].MakeByRefType()))
    if ($m) {
        $callArgs = [object[]]@($id, $null)
        if ($m.Invoke($null, $callArgs)) { return [string]$callArgs[1] }
    }
    $map = @{
        'Central Europe Standard Time' = 'Europe/Bratislava'; 'Central European Standard Time' = 'Europe/Warsaw'
        'W. Europe Standard Time' = 'Europe/Berlin'; 'GMT Standard Time' = 'Europe/London'; 'UTC' = 'UTC'
        'E. Europe Standard Time' = 'Europe/Chisinau'; 'FLE Standard Time' = 'Europe/Kiev'
    }
    if ($map.ContainsKey($id)) { return $map[$id] }
    return 'Europe/Bratislava'
}

if (-not (Get-Command docker -ErrorAction SilentlyContinue)) { throw 'Docker nie je nainštalovaný alebo nie je v PATH (Docker Desktop).' }
docker info *> $null
if ($LASTEXITCODE -ne 0) { throw 'Docker Desktop nebeží – spusti ho a skús znova.' }
