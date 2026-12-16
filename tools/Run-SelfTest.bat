@echo off
rem Membuka jendela, mem-ping semua favorit sekali, lalu menutup sendiri.
cd /d "%~dp0..\app"
if not exist OnlyPing.exe (echo Jalankan build.bat dulu. & pause & exit /b 1)
if exist "%TEMP%\onlyping-selftest.txt" del "%TEMP%\onlyping-selftest.txt"
start /wait "" OnlyPing.exe --selftest
if exist "%TEMP%\onlyping-selftest.txt" (type "%TEMP%\onlyping-selftest.txt") else (echo Tidak ada laporan. Cek %TEMP%\onlyping-error.txt)
pause
