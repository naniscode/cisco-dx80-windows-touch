@echo off
setlocal
cd /d "%~dp0"
set "DX80_CONTROL_EXE=%~dp0DX80 Control Center.exe"
powershell.exe -NoProfile -Command "$dir=[Environment]::GetFolderPath('Startup'); if(Test-Path -LiteralPath (Join-Path $dir 'DX80 Portable Touch.lnk')){Write-Host 'Disable v1 startup using its Disable Startup.cmd first.'; exit 2}; if(-not(Test-Path -LiteralPath $env:DX80_CONTROL_EXE)){exit 1}; $w=New-Object -ComObject WScript.Shell; $s=$w.CreateShortcut((Join-Path $dir 'DX80 Portable Control Center.lnk')); $s.TargetPath=$env:DX80_CONTROL_EXE; $s.Arguments='--background'; $s.WorkingDirectory=[IO.Path]::GetDirectoryName($env:DX80_CONTROL_EXE); $s.Save(); Write-Host 'DX80 Control Center starts at sign-in.'"
pause
