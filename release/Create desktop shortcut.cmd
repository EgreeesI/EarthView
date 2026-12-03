@echo off
rem Creates a desktop shortcut for EarthView
set "EXE=%~dp0EarthView\EarthView.exe"
if not exist "%EXE%" (
  echo Error: EarthView\EarthView.exe not found.
  pause
  exit /b 1
)
powershell -NoProfile -ExecutionPolicy Bypass -Command ^
  "$s=(New-Object -ComObject WScript.Shell).CreateShortcut([Environment]::GetFolderPath('Desktop')+'\EarthView.lnk');" ^
  "$s.TargetPath='%EXE%'; $s.WorkingDirectory='%~dp0EarthView'; $s.IconLocation='%EXE%,0'; $s.Description='EarthView - real-time Earth globe'; $s.Save()"
if errorlevel 1 (
  echo Could not create the shortcut.
) else (
  echo The EarthView shortcut was created on the desktop.
)
pause
