@echo off
setlocal
cd /d "%~dp0"
set "cc=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%cc%" set "cc=%SystemRoot%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist release mkdir release
"%cc%" /nologo /target:winexe /platform:anycpu /out:release\FolderShare.exe /reference:System.Core.dll /reference:Microsoft.CSharp.dll /reference:System.Security.dll /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /reference:System.IO.Compression.dll /reference:System.ServiceProcess.dll Version.cs Disk.cs Engine.cs Window.cs Login.cs Accounts.cs Network.cs Bridge.cs Permissions.cs Channel.cs Update.cs
if errorlevel 1 exit /b 1
copy /y *.html release\
copy /y release-config.ini release\update.ini
