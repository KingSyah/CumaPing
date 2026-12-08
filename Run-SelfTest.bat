@echo off
rem Mode uji: membuka jendela, mem-ping semua favorit sekali jalan, lalu menutup sendiri.
rem Hasil ringkas ditulis ke %TEMP%\pingcepat-selftest.txt dan ditampilkan di sini.
cd /d "%~dp0"
if exist "%TEMP%\pingcepat-selftest.txt" del "%TEMP%\pingcepat-selftest.txt"
start /wait "" "%~dp0PingCepat.exe" --selftest
echo.
if exist "%TEMP%\pingcepat-selftest.txt" (type "%TEMP%\pingcepat-selftest.txt") else (echo Tidak ada laporan. Cek %TEMP%\pingcepat-error.txt)
echo.
pause
