@echo off
rem Starts EarthView directly as a live desktop wallpaper (control it from the globe icon next to the clock)
cd /d "%~dp0EarthView"
if not exist "EarthView.exe" (
  echo Error: EarthView\EarthView.exe not found.
  pause
  exit /b 1
)
start "" "EarthView.exe" --wallpaper
