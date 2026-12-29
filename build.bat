@echo off
rem Baut BullBrainDump.exe in den Ordner "publish" und startet sie.
setlocal
cd /d "%~dp0"

where dotnet >nul 2>nul
if errorlevel 1 (
    echo Das .NET 10 SDK fehlt. Download: https://dotnet.microsoft.com/download
    pause
    exit /b 1
)

rem Laufende BullBrainDump schliessen, sonst kann die EXE nicht ersetzt werden
taskkill /IM BullBrainDump.exe >nul 2>nul
:warten
tasklist /FI "IMAGENAME eq BullBrainDump.exe" 2>nul | find /I "BullBrainDump.exe" >nul
if not errorlevel 1 (
    echo BullBrainDump ist noch offen. Bitte dort speichern und schliessen ...
    ping -n 3 127.0.0.1 >nul
    goto warten
)

rem Pruefen, ob sich die Designvorlage geaendert hat (GitHub und lokaler Ordner bullworks-design)
powershell -NoProfile -ExecutionPolicy Bypass -File "Design\design-pruefen.ps1"

dotnet publish BullBrainDump.csproj -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -o publish
if errorlevel 1 (
    echo.
    echo Der Build ist fehlgeschlagen. Bitte die Meldungen oben kopieren.
    pause
    exit /b 1
)

start "" "publish\BullBrainDump.exe"
