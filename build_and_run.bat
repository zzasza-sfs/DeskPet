@echo off
chcp 65001 >nul
cd /d "%~dp0"
echo [1/4] Closing running DeskPet (if any)...
taskkill /F /IM DeskPet.exe >nul 2>&1
echo [2/4] Cleaning stale XAML obj cache...
if exist "obj" rd /s /q "obj" >nul 2>&1
echo [3/4] Building Release (full rebuild)...
dotnet build -c Release --no-incremental
if errorlevel 1 (
    echo.
    echo Build failed. Please send the error output above.
    pause
    exit /b 1
)
echo [4/4] Running selftest and starting DeskPet v1.0.0 Public Beta...
"bin\Release\net10.0-windows\DeskPet.exe" --selftest
findstr /C:"EXCEPTION:" "bin\Release\net10.0-windows\selftest.log" >nul 2>&1
if not errorlevel 1 (
    echo.
    echo Selftest reported an EXCEPTION:
    type "bin\Release\net10.0-windows\selftest.log"
    pause
    exit /b 1
)
start "" "bin\Release\net10.0-windows\DeskPet.exe"
echo Done! DeskPet v1.0.0 Public Beta started cleanly.
timeout /t 2 >nul
