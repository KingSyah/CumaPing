@echo off
setlocal
cd /d "%~dp0"
rem Membangun PingCepat.exe dari source C# memakai csc.exe bawaan Windows (.NET Framework 4.x).
rem Tidak perlu Visual Studio / .NET SDK.
rem Hapus tanda "diunduh dari internet" otomatis (tidak perlu Unblock manual).
powershell -NoProfile -ExecutionPolicy Bypass -Command "Get-ChildItem -LiteralPath '%~dp0' -Recurse -File | Unblock-File" >nul 2>&1
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%CSC%" (
  echo csc.exe tidak ditemukan. Pastikan .NET Framework 4.x terpasang.
  pause
  exit /b 1
)
"%CSC%" /nologo /target:winexe /optimize+ /platform:anycpu ^
  /win32icon:"ping.ico" /win32manifest:"app.manifest" ^
  /resource:"ping.ico",PingCepat.ping.ico ^
  /out:"PingCepat.exe" ^
  /r:System.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll ^
  Program.cs MainForm.cs Session.cs Controls.cs WidgetApp.cs PingProbe.cs Json.cs
if errorlevel 1 (
  echo.
  echo Build gagal. Lihat pesan error di atas.
  pause
  exit /b 1
)
echo Build selesai: PingCepat.exe
if /i not "%~1"=="nopause" pause
