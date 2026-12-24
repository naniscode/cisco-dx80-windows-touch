@echo off
setlocal
cd /d "%~dp0"
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" (echo .NET Framework 4.x 64-bit compiler not found. & exit /b 1)
"%CSC%" /nologo /target:exe /platform:x64 /optimize+ /out:DX80TouchWorker.exe DX80TouchWorker.cs
if errorlevel 1 exit /b 1
"%CSC%" /nologo /target:winexe /platform:x64 /optimize+ /win32icon:DX80Touch.ico /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /out:DX80TouchManager.exe DX80TouchManager.cs
if errorlevel 1 exit /b 1
DX80TouchWorker.exe --self-test
exit /b %errorlevel%