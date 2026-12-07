@echo off
cd /d "%~dp0"

cargo build --release
if errorlevel 1 (
  echo.
  echo Build failed.
  exit /b 1
)

if not exist dist mkdir dist
copy /y target\release\SplureOSForge.exe dist\SplureOSForge.exe >nul
copy /y dist\SplureOSForge.exe playbook\Executables\SplureOSForge\SplureOSForge.exe >nul

echo.
echo Standalone: %cd%\dist\SplureOSForge.exe
echo Playbook:   %cd%\playbook  (copy Configuration and Executables into the playbook)
