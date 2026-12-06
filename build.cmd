@echo off
cd /d "%~dp0"

dotnet publish SplureOSForge.csproj -c Release -r win-x64 ^
  --self-contained true ^
  -p:PublishSingleFile=true ^
  -p:IncludeNativeLibrariesForSelfExtract=true ^
  -p:EnableCompressionInSingleFile=true ^
  -o publish

if errorlevel 1 (
  echo.
  echo Build failed.
  exit /b 1
)

echo.
echo Done: %cd%\publish\SplureOSForge.exe  (keep the Data folder next to it)
