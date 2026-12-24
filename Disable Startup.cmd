@echo off
setlocal
powershell.exe -NoProfile -Command "$p=Join-Path ([Environment]::GetFolderPath('Startup')) 'DX80 Portable Touch.lnk'; if(Test-Path -LiteralPath $p){Remove-Item -LiteralPath $p -ErrorAction Stop}; Write-Host 'DX80 Touch automatic startup disabled.'"
pause