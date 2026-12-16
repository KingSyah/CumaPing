@echo off
rem Menghapus tanda "diunduh dari internet" lalu membangun ulang app\OnlyPing.exe.
cd /d "%~dp0.."
powershell.exe -NoProfile -ExecutionPolicy Bypass -Command "Get-ChildItem -Recurse -File | Unblock-File"
call build.bat
