@echo off
setlocal
cd /d "%~dp0Wallpaper"
set DOTNET_ROLL_FORWARD=Major
dotnet run
if errorlevel 1 pause
