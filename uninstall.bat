@echo off
cd /d "%~dp0"
set APP=WallpaperStudio_x86.exe
if /i "%PROCESSOR_ARCHITECTURE%"=="AMD64" set APP=WallpaperStudio_x64.exe
if not exist %APP% (echo Run build.bat first. & pause & exit /b)
start "" %APP% /uninstall
