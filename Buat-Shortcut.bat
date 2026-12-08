@echo off
rem Membuat shortcut "Ping Cepat" di Desktop (ikon diambil dari ping.ico; cadangan: PingCepat.exe).
powershell.exe -NoProfile -ExecutionPolicy Bypass -Command "$ws = New-Object -ComObject WScript.Shell; $lnk = $ws.CreateShortcut((Join-Path ([Environment]::GetFolderPath('Desktop')) 'Ping Cepat.lnk')); $lnk.TargetPath = '%~dp0PingCepat.exe'; $lnk.WorkingDirectory = '%~dp0'; if (Test-Path -LiteralPath '%~dp0ping.ico') { $lnk.IconLocation = '%~dp0ping.ico' } else { $lnk.IconLocation = '%~dp0PingCepat.exe,0' }; $lnk.Description = 'Ping Cepat - ping target tersimpan; tombol Widget untuk monitor di system tray'; $lnk.Save(); Write-Host 'Shortcut dibuat di Desktop.'"
pause
