@echo off
REM Wrapper to keep a single source of truth in build.ps1.
pwsh -NoProfile -ExecutionPolicy Bypass -File "%~dp0build.ps1" %*
exit /b %ERRORLEVEL%
