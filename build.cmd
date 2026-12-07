@echo off
cd /d "%~dp0"

cargo build --release
if errorlevel 1 (
  echo.
  echo Build failed.
  pause
  exit /b 1
)

if not exist dist mkdir dist
copy /y target\release\SplureOSForge.exe dist\SplureOSForge.exe >nul
if errorlevel 1 (
  echo.
  echo Could not copy the exe. Close SplureOSForge and try again.
  pause
  exit /b 1
)
if not exist playbook\Executables\SplureOSForge mkdir playbook\Executables\SplureOSForge
copy /y dist\SplureOSForge.exe playbook\Executables\SplureOSForge\SplureOSForge.exe >nul

echo.
echo Standalone: %cd%\dist\SplureOSForge.exe
echo Playbook:   %cd%\playbook  (copy Configuration and Executables into the playbook)
pause
