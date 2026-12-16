@echo off
rem Membuat shortcut "OnlyPing" di Desktop.
cd /d "%~dp0..\app"
if not exist OnlyPing.exe (echo Jalankan build.bat dulu. & pause & exit /b 1)
powershell.exe -NoProfile -ExecutionPolicy Bypass -Command "$d=(Get-Location).Path; $l=(New-Object -ComObject WScript.Shell).CreateShortcut((Join-Path ([Environment]::GetFolderPath('Desktop')) 'OnlyPing.lnk')); $l.TargetPath=Join-Path $d 'OnlyPing.exe'; $l.WorkingDirectory=$d; $l.Save(); Write-Host 'Shortcut dibuat di Desktop.'"
pause
