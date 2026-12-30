@echo off
cd /d "%~dp0"
set CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
if not exist "%CSC%" set CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe
"%CSC%" /nologo /target:winexe /optimize+ /win32icon:perch.ico /out:Perch.exe /r:System.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll Perch.cs
if errorlevel 1 (echo Build failed. & pause & exit /b 1)
echo Built Perch.exe
start "" Perch.exe
