@echo off
setlocal
cd /d "%~dp0"
title Cisco DX80 Touch Setup
echo Cisco DX80 Touch - Windows 10/11
echo Connect HDMI and USB-A to USB-B; switch DX80 to HDMI.
if exist "platform-tools\adb.exe" goto probe
echo Downloading Android Platform Tools from Google...
curl.exe --fail --location --proto "=https" --proto-redir "=https" --retry 2 --max-time 180 --output "platform-tools.zip" "https://dl.google.com/android/repository/platform-tools-latest-windows.zip"
if errorlevel 1 goto error
tar.exe -xf "platform-tools.zip"
if errorlevel 1 goto error
del /q "platform-tools.zip"
:probe
if not exist "platform-tools\adb.exe" goto error
echo Checking your monitor...
DX80TouchWorker.exe --probe
if errorlevel 1 goto error
echo Starting DX80 Touch in the system tray...
start "" "%~dp0DX80TouchManager.exe"
echo.
echo Test touch now. Right-click the DX80 tray icon to pause or exit.
echo To launch with Windows, run Enable Startup.cmd once after testing.
pause
exit /b 0
:error
echo.
echo Setup could not complete. See the error above. Confirm USB debugging / authorization, and only one USB ADB device.
pause
exit /b 1
