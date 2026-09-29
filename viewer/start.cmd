@echo off
setlocal
cd /d "%~dp0"

set "REL=src\KintoneGuideViewer.App\bin\Release\net10.0-windows\KintoneGuideViewer.App.exe"
set "DBG=src\KintoneGuideViewer.App\bin\Debug\net10.0-windows\KintoneGuideViewer.App.exe"

if exist "%REL%" (
  start "" "%REL%" %*
  exit /b
)

if exist "%DBG%" (
  start "" "%DBG%" %*
  exit /b
)

echo ビルドされていないため、dotnet build を実行します。
dotnet build KintoneGuideViewer.slnx -c Release
if errorlevel 1 exit /b 1
start "" "%REL%" %*
