@echo off
setlocal
cd /d "%~dp0"
rem Membangun app\OnlyPing.exe dari source C# memakai csc.exe bawaan Windows (.NET Framework 4.x).
rem Tidak perlu Visual Studio / .NET SDK.
rem Hapus tanda "diunduh dari internet" otomatis (tidak perlu Unblock manual).
powershell -NoProfile -ExecutionPolicy Bypass -Command "Get-ChildItem -LiteralPath '%~dp0' -Recurse -File | Unblock-File" >nul 2>&1
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist app mkdir app
if not exist "%CSC%" (
  echo csc.exe tidak ditemukan. Pastikan .NET Framework 4.x terpasang.
  pause
  exit /b 1
)
"%CSC%" /nologo /target:winexe /optimize+ /platform:anycpu ^
  /win32icon:"assets\ping.ico" /win32manifest:"assets\app.manifest" ^
  /resource:"assets\ping.ico",OnlyPing.ping.ico ^
  /out:"app\OnlyPing.exe" ^
  /r:System.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll ^
  src\*.cs
if errorlevel 1 (
  echo.
  echo Build gagal. Lihat pesan error di atas.
  pause
  exit /b 1
)
echo Build selesai: app\OnlyPing.exe
if /i not "%~1"=="nopause" pause
