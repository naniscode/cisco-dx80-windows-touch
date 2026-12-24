@echo off
powershell.exe -NoProfile -Command "$p=Join-Path ([Environment]::GetFolderPath('Startup')) 'DX80 Portable Control Center.lnk'; if(Test-Path -LiteralPath $p){Remove-Item -LiteralPath $p -ErrorAction Stop}; Write-Host 'DX80 Control Center automatic startup disabled.'"
pause
