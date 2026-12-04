@echo off
rem 1) Menghapus tanda "diunduh dari internet" (Mark of the Web) pada semua file di folder ini.
rem 2) Membangun ulang PingCepat.exe di PC ini dengan compiler bawaan Windows.
cd /d "%~dp0"
powershell.exe -NoProfile -ExecutionPolicy Bypass -Command "Get-ChildItem -LiteralPath '%~dp0' -Recurse -File | Unblock-File"
echo File sudah di-unblock.
call "%~dp0build.bat"
