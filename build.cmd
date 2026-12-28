@echo off
setlocal
cd /d "%~dp0"
set "cc=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%cc%" set "cc=%SystemRoot%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist release mkdir release
"%cc%" /nologo /target:winexe /platform:anycpu /win32icon:FolderShare.ico /resource:FolderShare.png,FolderShare.png /out:release\FolderShare.exe /reference:System.Core.dll /reference:Microsoft.CSharp.dll /reference:System.Security.dll /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /reference:System.IO.Compression.dll /reference:System.ServiceProcess.dll *.cs
if errorlevel 1 exit /b 1
powershell.exe -NoProfile -NonInteractive -Command "$ErrorActionPreference='Stop';$name=-join [char[]](32593,32476,30424,21161,25163);Move-Item -LiteralPath 'release\FolderShare.exe' -Destination ('release\'+$name+'.exe') -Force;Get-ChildItem -Filter *.html|Where-Object BaseName -ne 'README'|Copy-Item -Destination release -Force;Copy-Item release-config.ini release\update.ini -Force"
