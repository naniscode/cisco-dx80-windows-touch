@echo off
setlocal
cd /d "%~dp0"
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" exit /b 1
"%CSC%" /nologo /platform:x64 /optimize+ /target:exe /out:DX80TouchWorker.exe DX80TouchWorker.cs
if errorlevel 1 exit /b 1
"%CSC%" /nologo /platform:x64 /optimize+ /target:exe /reference:System.Windows.Forms.dll,System.Drawing.dll /out:DX80ControlCenterProbe.exe DX80ControlCenter.cs
if errorlevel 1 exit /b 1
"%CSC%" /nologo /platform:x64 /optimize+ /target:winexe /win32icon:DX80Touch.ico /reference:System.Windows.Forms.dll,System.Drawing.dll "/out:DX80 Control Center.exe" DX80ControlCenter.cs
if errorlevel 1 exit /b 1
DX80TouchWorker.exe --self-test
if errorlevel 1 exit /b 1
DX80ControlCenterProbe.exe --self-test
exit /b %ERRORLEVEL%
