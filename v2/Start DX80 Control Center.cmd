@echo off
setlocal
cd /d "%~dp0"
title Cisco DX80 Control Center
echo Connect HDMI and a USB-A to USB-B data cable, select HDMI, and make the DX80 your only active display.
echo Exit the v1 touch manager and older DX80 helpers before running v2.
tasklist /FI "IMAGENAME eq DX80TouchManager.exe" /NH | findstr /I /C:"DX80TouchManager.exe" >nul
if not errorlevel 1 (echo Exit the old Touch Manager first and retry.& pause& exit /b 1)
if exist "platform-tools\adb.exe" goto probe
echo Downloading Android Platform Tools from Google...
curl.exe --fail --location --proto "=https" --proto-redir "=https" --retry 2 --max-time 180 --output "platform-tools.zip" "https://dl.google.com/android/repository/platform-tools-latest-windows.zip"
if errorlevel 1 goto error
tar.exe -xf "platform-tools.zip"
if errorlevel 1 goto error
del /q "platform-tools.zip"
:probe
if not exist "platform-tools\adb.exe" goto error
DX80TouchWorker.exe --probe
if errorlevel 1 goto error
DX80ControlCenterProbe.exe --status
if errorlevel 1 goto error
start "" "%~dp0DX80 Control Center.exe"
echo Ready. Right-click the monitor tray icon. Run Enable Startup.cmd only after testing.
pause
exit /b 0
:error
echo Setup could not complete. Ensure a supported Android DX80, exactly one authorized USB ADB device, and the HDMI source.
pause
exit /b 1
