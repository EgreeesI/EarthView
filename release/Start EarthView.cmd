@echo off
rem Starts EarthView (real-time Earth globe)
cd /d "%~dp0EarthView"
if not exist "EarthView.exe" (
  echo Error: EarthView\EarthView.exe not found.
  echo Copy the whole EarthView folder, not just this script.
  pause
  exit /b 1
)
start "" "EarthView.exe"
