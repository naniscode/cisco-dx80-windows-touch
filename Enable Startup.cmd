@echo off
cd /d "%~dp0"
if not exist "platform-tools\adb.exe" (
 echo Run Start DX80 Touch.cmd first.
 pause
 exit /b 1
)
set "DX80_TOUCH_EXE=%~dp0DX80TouchManager.exe"
powershell.exe -NoProfile -Command "$w=New-Object -ComObject WScript.Shell; $s=$w.CreateShortcut((Join-Path ([Environment]::GetFolderPath('Startup')) 'DX80 Portable Touch.lnk')); $s.TargetPath=$env:DX80_TOUCH_EXE; $s.WorkingDirectory=[IO.Path]::GetDirectoryName($env:DX80_TOUCH_EXE); $s.Save()"
if errorlevel 1 (echo Unable to create startup shortcut.) else (echo DX80 Touch will start at Windows sign-in.)
pause
