<#
  design-pruefen.ps1 – prüft bei jedem build.bat, ob sich die Designvorlage geändert hat.

   1. GitHub: design-update.ps1 aus dem Ordner bullworks-design holt eine höhere Version.
   2. Lokaler Ordner bullworks-design: Weicht der Inhalt der CSS-Datei ab, wird er übernommen,
      auch ohne neue Versionsnummer. Eine ältere lokale Version überschreibt nichts.

  Der Ordner bullworks-design wird neben BullBrainDump bzw. in den übergeordneten Ordnern gesucht.
  Fehlt er oder klappt etwas nicht, wird mit der vorhandenen Vorlage gebaut.
#>
$ErrorActionPreference = 'Stop'
$project = Split-Path $PSScriptRoot -Parent
$target  = Join-Path $PSScriptRoot 'bullworks-design.css'

function Get-DesignVersion([byte[]] $bytes) {
    if (-not $bytes) { return [version]'0.0.0' }
    $head = [Text.Encoding]::UTF8.GetString($bytes, 0, [Math]::Min(200, $bytes.Length))
    $m = [regex]::Match($head, 'bullworks-design\s+(\d+\.\d+\.\d+)')
    if ($m.Success) { return [version]$m.Groups[1].Value } else { return [version]'0.0.0' }
}

try {
    $folder = $project
    while ($folder -and -not (Test-Path (Join-Path $folder 'bullworks-design\bullworks-design.css'))) { $folder = Split-Path $folder -Parent }
    if (-not $folder) {
        Write-Host 'Designvorlage: Ordner bullworks-design nicht gefunden, die vorhandene Vorlage wird verwendet.'
        exit 0
    }
    $folder = Join-Path $folder 'bullworks-design'

    # 1. Neuere Version von GitHub
    $update = Join-Path $folder 'design-update.ps1'
    if (Test-Path $update) { & $update -Project $project }

    # 2. Geänderter Inhalt im lokalen Ordner
    $local = [IO.File]::ReadAllBytes((Join-Path $folder 'bullworks-design.css'))
    $own   = if (Test-Path $target) { [IO.File]::ReadAllBytes($target) } else { $null }
    if ($own -and [Convert]::ToBase64String($local) -eq [Convert]::ToBase64String($own)) {
        Write-Host 'Designvorlage: keine Änderung im lokalen Ordner.'
        exit 0
    }
    $localVersion = Get-DesignVersion $local
    $ownVersion   = Get-DesignVersion $own
    if ($localVersion -lt $ownVersion) {
        Write-Host "Designvorlage: BullBrainDump hat Version $ownVersion, der lokale Ordner nur $localVersion - bitte dort von GitHub holen."
        exit 0
    }
    [IO.File]::WriteAllBytes($target, $local)
    Write-Host "Designvorlage: Änderung gefunden und übernommen (Version $localVersion)."
}
catch {
    Write-Host "Designvorlage: Prüfen nicht möglich - $($_.Exception.Message)"
}
exit 0
