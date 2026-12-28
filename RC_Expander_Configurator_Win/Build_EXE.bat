@echo off
setlocal
cd /d "%~dp0"

echo ============================================================
echo  Erstelle RC_Expander_Configurator.exe (Windows .NET C#)
echo ============================================================
echo Arbeitsverzeichnis: %CD%
echo.

if not exist "RC_Expander_Configurator.cs" (
    echo [FEHLER] Datei "RC_Expander_Configurator.cs" nicht gefunden!
    echo Bitte die ZIP-Datei zuerst vollstaendig ENTPACKEN ^(Rechtsklick -^> Alle extrahieren^)
    echo und nicht direkt aus der ZIP-Vorschau starten.
    echo.
    pause
    exit /b 1
)

set "FIRMWARE=..\Multi_RC_Expander_v3.3.hex"
if not exist "%FIRMWARE%" (
    echo [FEHLER] "Multi_RC_Expander_v3.3.hex" fehlt im Ordner darueber.
    echo Bitte die ZIP-Datei vollstaendig entpacken und die Ordner nicht trennen.
    echo.
    pause
    exit /b 1
)

if not exist "app.ico" (
    echo [FEHLER] "app.ico" fehlt in diesem Ordner.
    echo Bitte die ZIP-Datei vollstaendig entpacken.
    echo.
    pause
    exit /b 1
)

set "CSC64=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
set "CSC32=%SystemRoot%\Microsoft.NET\Framework\v4.0.30319\csc.exe"

if exist "%CSC64%" (
    set "CSC=%CSC64%"
) else if exist "%CSC32%" (
    set "CSC=%CSC32%"
) else (
    echo [FEHLER] .NET Framework 4.x Compiler ^(csc.exe^) nicht gefunden.
    echo.
    pause
    exit /b 1
)

if exist "RC_Expander_Configurator.exe" del /q "RC_Expander_Configurator.exe" >nul 2>&1
if exist "RC_Expander_Configurator.exe" (
    echo [FEHLER] Die App laeuft noch. Bitte schliessen und dann nochmal starten.
    echo.
    pause
    exit /b 1
)

echo Verwende Compiler: %CSC%
"%CSC%" /nologo /codepage:65001 /target:winexe /optimize+ /win32icon:app.ico /resource:app.ico,app.ico /resource:"%FIRMWARE%",firmware.hex /out:"RC_Expander_Configurator.exe" /reference:System.dll /reference:System.Core.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll "RC_Expander_Configurator.cs" > "build_log.txt" 2>&1

if not exist "RC_Expander_Configurator.exe" (
    echo.
    echo [FEHLER] Kompilierung fehlgeschlagen! Details:
    echo ------------------------------------------------------------
    type "build_log.txt"
    echo ------------------------------------------------------------
    echo.
    pause
    exit /b 1
)

del /q "build_log.txt" >nul 2>&1
echo.
echo [OK] RC_Expander_Configurator.exe wurde erfolgreich erstellt!
echo Speicherort: %CD%\RC_Expander_Configurator.exe
echo.
start "" "%CD%\RC_Expander_Configurator.exe"
timeout /t 2 >nul
