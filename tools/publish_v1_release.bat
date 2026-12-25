@echo off
setlocal
cd /d "%~dp0.."

set "REL_DIR=%~dp0..\..\DeskPet-Releases"
set "OUT_DIR=%REL_DIR%\DeskPet-v1.0.0-win-x64-PublicBeta"
set "ZIP_PATH=%REL_DIR%\DeskPet-v1.0.0-win-x64-PublicBeta.zip"

echo [1/3] Cleaning previous publish folder...
if exist "%OUT_DIR%" rd /s /q "%OUT_DIR%"
if exist "%ZIP_PATH%" del /f /q "%ZIP_PATH%"

echo [2/3] Publishing DeskPet v1.0.0 self-contained win-x64 Public Beta package...
dotnet publish DeskPet.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=false -p:PublishReadyToRun=false -p:DebugType=None -p:DebugSymbols=false -o "%OUT_DIR%"
if errorlevel 1 (
    echo Publish failed!
    exit /b 1
)

powershell -NoProfile -Command "Copy-Item -Path 'DeskPet-v1.0.0-*.md' -Destination '%OUT_DIR%' -Force -ErrorAction SilentlyContinue"

echo [3/3] Creating Public Beta release zip...
powershell -NoProfile -Command "Compress-Archive -Path '%OUT_DIR%\*' -DestinationPath '%ZIP_PATH%' -Force"
if errorlevel 1 (
    echo Zip creation failed!
    exit /b 1
)

echo Done! Public Beta package ready at: %ZIP_PATH%
endlocal