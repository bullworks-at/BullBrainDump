@echo off
chcp 65001 >nul
setlocal EnableExtensions
rem ---------------------------------------------------------------
rem  push.bat - lokale Änderungen von BullBrainDump auf GitHub hochladen.
rem  Gleiches Schema wie push.bat in BullDeck-Projekte, nur für dieses eine Repository.
rem
rem   1. Vergleich lokal - GitHub (git fetch): Versionsnummer lokal und auf GitHub,
rem      Anzahl geänderter Dateien lokal, Anzahl Änderungen nur auf GitHub.
rem      Hat GitHub Neueres: Liste und Frage "Jetzt von GitHub holen - lokale
rem      Änderungen bleiben erhalten" (J = git pull --rebase --autostash, N = Ende).
rem      Lokal und GitHub gleich: weiter mit Schritt 3.
rem   2. Frage "Alle lokalen Änderungen auf GitHub hochladen"
rem      Vorher: Dateien, die laut .gitignore nicht mehr auf GitHub sollen, aus dem
rem      Repository nehmen (bleiben lokal) und die geänderten Dateien zeigen.
rem      J = Beschreibung (siehe BESCHREIBUNG unten), speichern und sofort hochladen.
rem      N = Ende, nichts hochgeladen.
rem      Schlägt das Hochladen fehl: Ende, kein Schritt 3.
rem   3. Frage "Version erhöhen" mit Auswahl Fehlerbehebung, neue Funktion, große
rem      Änderung oder eigene Eingabe, dann Commit "Version x.y.z" und Hochladen.
rem      Danach Frage, ob dafür ein Release auf GitHub veröffentlicht werden soll
rem      (braucht die GitHub CLI "gh"). GitHub baut dann BullBrainDump-Setup.exe,
rem      BullBrainDump.zip und BullBrainDump.exe und hängt sie an, siehe .github\workflows\release.yml.
rem      N = Version bleibt gleich. Gibt es dafür noch kein Release, wird es angeboten.
rem  Die Versionsnummer steht in BullBrainDump.csproj.
rem ---------------------------------------------------------------

rem ---------------------------------------------------------------
rem  Beschreibung für den nächsten Upload. Claude hält diesen Text bei jeder
rem  Änderung aktuell. Ist er leer, fragt push.bat nach.
rem  Bitte ohne Klammern, Ausrufezeichen, Und-Zeichen, spitze Klammern und Umlaute.
rem ---------------------------------------------------------------
set "BESCHREIBUNG=Testfenster o365 fuer SharePoint-Liste und Excel-Datei, Tabellen Ansicht aller Punkte mit direktem Bearbeiten, Reihenfolge der Attribute, Mini-Setup laedt BullBrainDump von GitHub, opml-Dateien per Doppelklick, zwei Attributlisten, fehlende Attribute beim Laden aufnehmen, Strukturbereich ein- und ausblenden, neues Icon, Sicherheit verbessert, Rueckfragen beim Schliessen im eigenen Design"

cd /d "%~dp0"
set "PUSH_SELF=%~f0"
set "REPONAME=BullBrainDump"
title Hochladen nach GitHub - %REPONAME%

rem --- Git suchen: zuerst im PATH, sonst das von GitHub Desktop mitgelieferte
set "GIT="
where git >nul 2>&1 && set "GIT=git"
if not defined GIT (
  for /d %%D in ("%LOCALAPPDATA%\GitHubDesktop\app-*") do (
    if exist "%%~D\resources\app\git\cmd\git.exe" set "GIT=%%~D\resources\app\git\cmd\git.exe"
  )
)
if not defined GIT (
  echo Git wurde nicht gefunden.
  echo Bitte "Git for Windows" installieren: https://git-scm.com/download/win
  goto :ende
)
set "PUSH_GIT=%GIT%"

if not exist ".git" (
  echo Dieser Ordner ist noch kein Git-Repository. Bitte einmal in GitHub Desktop anlegen:
  echo File, New repository, Name BullBrainDump, Local path E:\bullworks-at
  goto :ende
)
if exist ".git\index.lock" (
  echo Git ist gerade gesperrt. Bitte GitHub Desktop schließen und push.bat erneut starten.
  echo Bleibt die Meldung, diese Datei löschen: "%~dp0.git\index.lock"
  goto :ende
)
call :repo
echo.
echo ===============================================================
echo  Ergebnis: %RESULT%
echo ===============================================================
goto :ende

rem ===============================================================
rem  Ablauf
rem ===============================================================
:repo
set "RESULT=?"
set "NEWVER="
set "MSG="
echo.
echo ===============================================================
echo  %REPONAME%
echo ===============================================================
for /f "delims=" %%B in ('call "%GIT%" rev-parse --abbrev-ref HEAD') do set "BRANCH=%%B"
set "PUSH_BRANCH=%BRANCH%"

rem --- 1. Vergleich mit GitHub (SAME = nichts hochzuladen)
set "SAME="
call :vergleich
if errorlevel 1 (
  set "RESULT=abgebrochen - GitHub hat neuere Änderungen"
  goto :repoende
)
if defined SAME (
  set "RESULT=lokal und GitHub gleich"
  goto :schritt3
)

rem --- 2. Alle lokalen Änderungen hochladen?
call :ignoriert
set "CHANGES="
for /f "delims=" %%L in ('call "%GIT%" status --porcelain') do set "CHANGES=1"
if defined CHANGES (
  echo Geänderte Dateien:
  echo   M = geändert   A/?? = neu   D = gelöscht   R = umbenannt
  echo.
  "%GIT%" status --short
  echo.
)
choice /c JN /m "Alle lokalen Änderungen auf GitHub hochladen"
if errorlevel 2 (
  echo Es wurde nichts hochgeladen.
  set "RESULT=nichts hochgeladen - Nein gewählt"
  goto :repoende
)
if defined CHANGES (
  call :beschreibung
  call :commit || (
    echo.
    echo Speichern der Änderungen ist fehlgeschlagen, es wurde nichts hochgeladen.
    set "RESULT=FEHLER beim Speichern"
    goto :repoende
  )
)
call :hochladen || (
  set "RESULT=FEHLER beim Hochladen"
  goto :repoende
)
echo.
echo Alle Änderungen sind auf GitHub.
echo.
set "RESULT=hochgeladen"

:schritt3
rem --- 3. Version erhöhen
set "NEWVER="
set "PUSH_VERFILE=%TEMP%\push-version-%RANDOM%.txt"
choice /c JN /m "Version erhöhen"
if errorlevel 2 goto :gleicheversion
echo.
powershell -NoProfile -ExecutionPolicy Bypass -Command "$env:PUSH_MODE='bump'; $s = [IO.File]::ReadAllText($env:PUSH_SELF); Invoke-Expression $s.Substring($s.IndexOf('#' + 'PS-VERSION'))"
if errorlevel 2 (
  echo.
  echo Die Versionsnummer konnte nicht geändert werden.
  set "RESULT=%RESULT%, FEHLER bei der Versionsnummer"
  goto :repoende
)
if errorlevel 1 goto :repoende

if exist "%PUSH_VERFILE%" (
  set /p NEWVER=<"%PUSH_VERFILE%"
  del "%PUSH_VERFILE%" 2>nul
)
if not defined NEWVER (
  echo Keine neue Versionsnummer erhalten - es wurde nichts hochgeladen.
  set "RESULT=%RESULT%, FEHLER bei der Versionsnummer"
  goto :repoende
)
rem Neue Versionsnummer als eigener Commit speichern und hochladen
set "MSG=Version %NEWVER%"
call :commit || (
  echo.
  echo Speichern der Versionsnummer ist fehlgeschlagen.
  set "RESULT=%RESULT%, FEHLER beim Speichern der Version %NEWVER%"
  goto :repoende
)
call :hochladen || (
  set "RESULT=%RESULT%, FEHLER beim Hochladen der Version %NEWVER%"
  goto :repoende
)
echo.
echo Fertig - Version %NEWVER% ist auf GitHub.
set "RESULT=%RESULT%, neue Version %NEWVER%"
call :release
goto :repoende

:gleicheversion
rem Version bleibt gleich (Claude hat sie schon erhöht): Release anbieten, falls es noch keines gibt
for /f "usebackq delims=" %%V in (`powershell -NoProfile -Command "([xml](Get-Content -LiteralPath 'BullBrainDump.csproj')).SelectSingleNode('//Version').InnerText"`) do set "NEWVER=%%V"
if defined NEWVER call :release
goto :repoende


rem ===============================================================
rem  Unterprogramme
rem ===============================================================

:vergleich
rem Lokal und GitHub vergleichen: Versionsnummer und Änderungen auf beiden Seiten
rem Rückgabe 1 = abgebrochen, SAME=1 = lokal und GitHub sind gleich
echo Hole den Stand von GitHub ...
"%GIT%" fetch -q origin 2>nul
if errorlevel 1 (
  echo GitHub ist nicht erreichbar - es wird mit dem zuletzt bekannten Stand verglichen.
)
set "LOCALONLY=0"
set "REMOTEONLY=0"
set "HASREMOTE=1"
"%GIT%" rev-parse --verify -q "origin/%BRANCH%" >nul 2>&1 || set "HASREMOTE="
if defined HASREMOTE (
  for /f "tokens=1,2" %%A in ('call "%GIT%" rev-list --left-right --count "HEAD...origin/%BRANCH%" 2^>nul') do (
    set "LOCALONLY=%%A"
    set "REMOTEONLY=%%B"
  )
) else (
  rem Zweig gibt es auf GitHub noch nicht: alles hochladen
  for /f %%N in ('call "%GIT%" rev-list --count HEAD 2^>nul') do set "LOCALONLY=%%N"
)
echo Vergleich mit GitHub:
powershell -NoProfile -ExecutionPolicy Bypass -Command "$env:PUSH_MODE='compare'; $s = [IO.File]::ReadAllText($env:PUSH_SELF); Invoke-Expression $s.Substring($s.IndexOf('#' + 'PS-VERSION'))"
call :zaehlen
set "LOCALTXT=nichts"
if not "%NFILES%"=="0" set "LOCALTXT=%NFILES% Datei/en"
if not "%LOCALONLY%"=="0" if "%NFILES%"=="0" set "LOCALTXT=%LOCALONLY% gespeicherte Änderung/en"
if not "%LOCALONLY%"=="0" if not "%NFILES%"=="0" set "LOCALTXT=%NFILES% Datei/en und %LOCALONLY% gespeicherte Änderung/en"
set "REMOTETXT=nichts"
if not "%REMOTEONLY%"=="0" set "REMOTETXT=%REMOTEONLY% Änderung/en"
echo   Lokal geändert, noch nicht auf GitHub:  %LOCALTXT%
echo   Auf GitHub neuer, fehlt hier:          %REMOTETXT%
if "%NFILES%%LOCALONLY%%REMOTEONLY%"=="000" (
  echo   = Lokal und GitHub sind gleich
  echo.
  set "SAME=1"
  exit /b 0
)
if not "%REMOTEONLY%"=="0" (
  echo.
  echo Auf GitHub gibt es neuere Änderungen:
  "%GIT%" log --oneline --no-decorate "HEAD..origin/%BRANCH%"
  echo.
  echo Ohne sie lehnt GitHub das Hochladen ab.
  choice /c JN /m "Jetzt von GitHub holen - lokale Änderungen bleiben erhalten"
  if errorlevel 2 (
    echo Abgebrochen, es wurde nichts hochgeladen.
    exit /b 1
  )
  "%GIT%" pull --rebase --autostash -q origin "%BRANCH%"
  if errorlevel 1 (
    echo.
    echo Holen von GitHub ist fehlgeschlagen - bitte in GitHub Desktop "Pull origin" ausführen.
    exit /b 1
  )
  echo Neuere Änderungen von GitHub übernommen.
  goto :nachpull
)
goto :vergleichende
:nachpull
rem Nach dem Holen nochmal zählen: war lokal nichts geändert, sind jetzt beide gleich
set "LOCALONLY=0"
for /f %%N in ('call "%GIT%" rev-list --count "origin/%BRANCH%..HEAD" 2^>nul') do set "LOCALONLY=%%N"
call :zaehlen
if not "%NFILES%%LOCALONLY%"=="00" goto :vergleichende
echo   = Lokal und GitHub sind gleich
echo.
set "SAME=1"
exit /b 0
:vergleichende
echo   = Es gibt lokale Änderungen zum Hochladen.
echo.
exit /b 0

:zaehlen
set "NFILES=0"
for /f "delims=" %%L in ('call "%GIT%" status --porcelain') do set /a NFILES+=1 >nul
exit /b 0

:ignoriert
rem Dateien, die laut .gitignore nicht mehr auf GitHub sollen, aus dem Repository nehmen
rem (sie bleiben auf diesem PC erhalten)
set "IGNORED="
for /f "delims=" %%F in ('call "%GIT%" -c core.quotepath^=off ls-files -ci --exclude-standard') do set "IGNORED=1"
if not defined IGNORED exit /b 0
echo Diese Dateien stehen in der .gitignore und werden von GitHub entfernt
echo ^(auf diesem PC bleiben sie erhalten^):
for /f "delims=" %%F in ('call "%GIT%" -c core.quotepath^=off ls-files -ci --exclude-standard') do (
  echo   %%F
  "%GIT%" rm -q --cached -- "%%F" >nul
)
echo.
exit /b 0

:hochladen
echo.
echo Lade hoch ...
"%GIT%" push -u origin "%BRANCH%"
if errorlevel 1 (
  echo.
  echo Hochladen fehlgeschlagen.
  echo Wenn GitHub neuere Änderungen hat: push.bat erneut starten, sie werden dann zuerst geholt.
  echo Wenn die Anmeldung fehlschlägt: "Git for Windows" installieren, dann fragt Git einmal nach dem GitHub-Login.
  exit /b 1
)
exit /b 0

:beschreibung
rem Vorbereitete Beschreibung verwenden, sonst nachfragen
if defined BESCHREIBUNG set "MSG=%BESCHREIBUNG%"
if defined MSG (
  call echo Beschreibung: %%MSG%%
  exit /b 0
)
set /p "MSG=Kurze Beschreibung der Änderung (Enter = automatisch): "
exit /b 0

:commit
rem Beschreibung über eine Datei übergeben, damit Sonderzeichen wie " & ! nicht stören
setlocal EnableDelayedExpansion
if not defined MSG set "MSG=Änderungen vom %DATE% %TIME:~0,5%"
set "MSGFILE=%TEMP%\push-commit-%RANDOM%.txt"
> "!MSGFILE!" echo(!MSG!
"%GIT%" add -A || (del "!MSGFILE!" & exit /b 1)
"%GIT%" commit -q -F "!MSGFILE!"
set "RC=!errorlevel!"
del "!MSGFILE!" 2>nul
exit /b !RC!

rem Release auf GitHub für die neue Version (nach dem Hochladen der Versionsnummer)
:release
set "GH="
where gh >nul 2>&1 && set "GH=gh"
if not defined GH if exist "%ProgramFiles%\GitHub CLI\gh.exe" set "GH=%ProgramFiles%\GitHub CLI\gh.exe"
if not defined GH (
  echo Hinweis: Releases auf GitHub veröffentlicht push.bat nur mit der GitHub CLI - winget install GitHub.cli, danach gh auth login.
  exit /b 0
)
"%GH%" auth status >nul 2>&1
if errorlevel 1 (
  echo Hinweis: Die GitHub CLI ist nicht angemeldet - einmalig "gh auth login" ausführen.
  exit /b 0
)
set "LASTTAG="
for /f "delims=" %%T in ('call "%GH%" release view --json tagName -q .tagName 2^>nul') do set "LASTTAG=%%T"
set "TAG=%NEWVER%"
rem Tag-Schreibweise wie beim letzten Release (1.0.2 oder v1.0.2),
rem ohne bisheriges Release mit Sprung statt Klammerblock (leere Variable = Syntaxfehler)
if not defined LASTTAG goto :reltagdone
if /i "%LASTTAG:~0,1%"=="v" set "TAG=v%NEWVER%"
:reltagdone
"%GH%" release view "%TAG%" >nul 2>&1
if not errorlevel 1 (
  echo Release %TAG% gibt es auf GitHub schon.
  exit /b 0
)
if not exist ".github\workflows\release.yml" (
  echo Es fehlt .github\workflows\release.yml - ohne diese Datei baut GitHub keine EXE. Kein Release veröffentlicht.
  set "RESULT=%RESULT%, kein Release - release.yml fehlt"
  exit /b 0
)
echo.
choice /c JN /m "Release %TAG% auf GitHub veröffentlichen"
if errorlevel 2 exit /b 0
"%GH%" release create "%TAG%" --target "%BRANCH%" --title "%TAG%" --generate-notes
set "RC=%errorlevel%"
if not "%RC%"=="0" (
  echo Das Release konnte nicht veröffentlicht werden - siehe Meldung oben.
  set "RESULT=%RESULT%, FEHLER beim Release %TAG%"
  exit /b 0
)
echo Release %TAG% ist veröffentlicht. GitHub baut jetzt das Setup und hängt es an ^(dauert einige Minuten^).
echo Stand: https://github.com/bullworks-at/BullBrainDump/actions
set "RESULT=%RESULT%, Release %TAG% veröffentlicht"
exit /b 0

:repoende
exit /b 0


:ende
echo.
pause
endlocal
goto :eof

rem ===============================================================
rem  Ab hier PowerShell: Versionsnummer vergleichen bzw. erhöhen.
rem  PUSH_MODE=compare: Version lokal und auf GitHub anzeigen
rem  PUSH_MODE=bump:    Version erhöhen (Auswahl)
rem  Rückgabe: 0 = erhöht (neue Nummer in $env:PUSH_VERFILE), 1 = unverändert, 2 = Fehler
rem ===============================================================
#PS-VERSION
$ErrorActionPreference = 'Stop'

# Datei lesen/schreiben, ohne Zeilenenden oder BOM zu verändern
function Read-Text($path) {
    $bytes = [IO.File]::ReadAllBytes($path)
    $bom = $bytes.Length -ge 3 -and $bytes[0] -eq 0xEF -and $bytes[1] -eq 0xBB -and $bytes[2] -eq 0xBF
    $text = [Text.Encoding]::UTF8.GetString($bytes)
    if ($bom) { $text = $text.Substring(1) }
    return @{ Text = $text; Bom = $bom }
}
function Write-Text($path, $file) {
    [IO.File]::WriteAllText($path, $file.Text, (New-Object Text.UTF8Encoding($file.Bom)))
}
# Ersetzt genau eine Fundstelle (Gruppe 1 des Musters) durch den neuen Wert
function Set-Value($path, $pattern, $value) {
    $file = Read-Text $path
    $m = [regex]::Match($file.Text, $pattern)
    if (-not $m.Success) { throw "Versionsnummer nicht gefunden in $path" }
    $g = $m.Groups[1]
    $file.Text = $file.Text.Substring(0, $g.Index) + $value + $file.Text.Substring($g.Index + $g.Length)
    Write-Text $path $file
}
function Get-Value($path, $pattern) {
    $m = [regex]::Match((Read-Text $path).Text, $pattern)
    if (-not $m.Success) { throw "Versionsnummer nicht gefunden in $path" }
    return $m.Groups[1].Value
}

# Version zerlegen: "0.9.6-beta" -> Zahlen 0,9,6 und Zusatz "-beta"
function Split-Version($v) {
    $m = [regex]::Match($v, '^(\d+)(?:\.(\d+))?(?:\.(\d+))?(.*)$')
    if (-not $m.Success) { return $null }
    $n = @(1..3 | ForEach-Object { if ($m.Groups[$_].Success) { [int]$m.Groups[$_].Value } else { 0 } })
    return @{ Numbers = $n; Suffix = $m.Groups[4].Value }
}
function Compare-Version($a, $b) {
    $x = Split-Version $a; $y = Split-Version $b
    for ($i = 0; $i -lt 3; $i++) {
        if ($x.Numbers[$i] -ne $y.Numbers[$i]) { return [Math]::Sign($x.Numbers[$i] - $y.Numbers[$i]) }
    }
    return 0
}

# Versionsnummer in einem Text finden (für den Vergleich mit GitHub)
function Find-Value($text, $pattern) {
    $m = [regex]::Match($text, $pattern)
    if ($m.Success) { return $m.Groups[1].Value } else { return $null }
}

try {
    $csproj     = 'BullBrainDump.csproj'
    $xmlVersion = '<Version>([^<]+)</Version>'
    $current    = Get-Value $csproj $xmlVersion

    # Nur vergleichen: lokale Version und die auf GitHub anzeigen
    if ($env:PUSH_MODE -eq 'compare') {
        $remoteText = (& $env:PUSH_GIT show ("origin/{0}:{1}" -f $env:PUSH_BRANCH, $csproj) 2>$null) -join "`n"
        $remote = if ($remoteText) { Find-Value $remoteText $xmlVersion } else { $null }
        if (-not $remote) { $remote = 'unbekannt' }
        Write-Host ("  Version lokal:   {0}" -f $current)
        Write-Host ("  Version GitHub:  {0}" -f $remote)
        exit 0
    }

    Write-Host "Aktuelle Version von BullBrainDump: $current"

    $p = Split-Version $current
    if (-not $p) { throw "Versionsnummer '$current' hat ein unbekanntes Format" }
    $ma, $mi, $pa = $p.Numbers
    $sfx = $p.Suffix
    $patch = "$ma.$mi.$($pa + 1)$sfx"
    $minor = "$ma.$($mi + 1).0$sfx"
    $major = "$($ma + 1).0.0$sfx"

    Write-Host ''
    Write-Host "  1 = Fehlerbehebung  -> $patch   (Enter)"
    Write-Host "  2 = Neue Funktion   -> $minor"
    Write-Host "  3 = Große Änderung  -> $major"
    Write-Host '  4 = Selbst eingeben'
    while ($true) {
        $c = (Read-Host 'Auswahl').Trim()
        if ($c -eq '' -or $c -eq '1') { $new = $patch; break }
        if ($c -eq '2') { $new = $minor; break }
        if ($c -eq '3') { $new = $major; break }
        if ($c -eq '4') {
            $new = (Read-Host 'Neue Versionsnummer (z. B. 1.2.3)').Trim()
            if ($new -notmatch '^\d+(\.\d+){0,2}$') { Write-Host 'Bitte nur Zahlen eingeben, z. B. 1.2.3.'; continue }
            $cmp = Compare-Version $new $current
            if ($cmp -lt 0 -or ($cmp -eq 0 -and $new -eq $current)) { Write-Host "Die neue Nummer muss höher sein als $current."; continue }
            break
        }
        Write-Host 'Bitte 1, 2, 3, 4 oder Enter.'
    }

    Set-Value $csproj $xmlVersion $new
    Write-Host "Neue Version: $new"
    [IO.File]::WriteAllText($env:PUSH_VERFILE, $new)
    exit 0
}
catch {
    Write-Host "Fehler: $($_.Exception.Message)"
    exit 2
}
