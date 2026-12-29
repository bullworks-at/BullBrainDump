# Hilfsskript von BullBrainDump-Setup.exe, läuft ohne Admin-Rechte. Am Ende steht in -Fertig die Fehlermeldung oder nichts.
#   -Was app   lädt die neueste Version von BullBrainDump von GitHub und entpackt sie nach -Ziel
#   -Was net   lädt die .NET 10 Desktop Runtime mit dem offiziellen Skript von Microsoft nach -Ziel
param([string] $Was, [string] $Ziel, [string] $Fertig)

$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'   # der Fortschrittsbalken bremst Downloads in Windows PowerShell stark
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12

$meldung = ''
$teil = "$Ziel.teil"   # erst vollständig laden, dann umbenennen: nichts Halbes nach einem Abbruch
try {
    if (Test-Path -LiteralPath $teil) { Remove-Item -LiteralPath $teil -Recurse -Force }
    if ($Was -eq 'app') {
        $zip = Join-Path (Split-Path $Fertig) 'BullBrainDump.zip'
        Invoke-WebRequest -Uri 'https://github.com/bullworks-at/BullBrainDump/releases/latest/download/BullBrainDump.zip' -OutFile $zip -UseBasicParsing
        Expand-Archive -LiteralPath $zip -DestinationPath $teil -Force
        if (-not (Test-Path (Join-Path $teil 'BullBrainDump.exe'))) { throw 'BullBrainDump.exe fehlt im geladenen Paket.' }
    }
    else {
        $skript = Join-Path (Split-Path $Fertig) 'dotnet-install.ps1'
        Invoke-WebRequest -Uri 'https://dot.net/v1/dotnet-install.ps1' -OutFile $skript -UseBasicParsing
        foreach ($laufzeit in 'dotnet', 'windowsdesktop') {
            & $skript -Runtime $laufzeit -Channel 10.0 -Architecture x64 -InstallDir $teil -NoPath *>&1 | Out-Null
        }
        if (-not (Test-Path (Join-Path $teil 'shared\Microsoft.WindowsDesktop.App\10.*'))) { throw 'Die Desktop Runtime fehlt nach dem Laden.' }
        if (-not (Test-Path (Join-Path $teil 'shared\Microsoft.NETCore.App\10.*'))) { throw 'Die .NET Runtime fehlt nach dem Laden.' }
    }
    if (Test-Path -LiteralPath $Ziel) { Remove-Item -LiteralPath $Ziel -Recurse -Force }
    Move-Item -LiteralPath $teil -Destination $Ziel
}
catch {
    $meldung = $_.Exception.Message -replace '\s+', ' '
    Remove-Item -LiteralPath $teil -Recurse -Force -ErrorAction SilentlyContinue
}
Set-Content -LiteralPath $Fertig -Value $meldung -Encoding UTF8
