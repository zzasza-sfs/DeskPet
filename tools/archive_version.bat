@echo off
chcp 65001 >nul
setlocal
cd /d "%~dp0\.."

set "VER=%~1"
if "%VER%"=="" (
    echo Usage: archive_version.bat ^<version^>   e.g. archive_version.bat 0.24.0
    exit /b 1
)

set "OUT_DIR=C:\Users\xjx20\.gemini\antigravity\scratch\DeskPet-Releases"
if not exist "%OUT_DIR%" mkdir "%OUT_DIR%"

set "TAG=v%VER%"
set "ZIP_PATH=%OUT_DIR%\deskpet-%TAG%-src.zip"

git archive --format=zip --output="%ZIP_PATH%" "%TAG%"
if errorlevel 1 (
    echo Failed to archive tag %TAG%. Make sure the git tag exists first.
    exit /b 1
)

echo Archived %TAG% cleanly to: %ZIP_PATH%
endlocal
