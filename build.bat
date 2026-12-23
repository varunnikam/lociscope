@echo off
rem Builds Lociscope.exe with the C# compiler that comes with Windows (.NET Framework 4).
rem Nothing else needs to be installed.
setlocal
cd /d "%~dp0"
set CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe
if not exist "%CSC%" (
  echo .NET Framework 4 was not found.
  exit /b 1
)
if not exist out mkdir out
"%CSC%" /nologo /target:winexe /out:out\Lociscope.exe /win32icon:src\icon.ico /win32manifest:src\app.manifest /resource:src\example.png,example.png /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll src\*.cs
if errorlevel 1 exit /b 1
echo Done: out\Lociscope.exe
