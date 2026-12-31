@echo off
setlocal
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0publish_itch_release.ps1" %*
exit /b %ERRORLEVEL%
