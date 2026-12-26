@echo off
setlocal
cd /d "%~dp0"
set "cc=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%cc%" set "cc=%SystemRoot%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist release mkdir release
set "opts=/nologo /target:winexe /platform:anycpu /reference:System.Core.dll /reference:Microsoft.CSharp.dll /reference:System.Security.dll /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /reference:System.IO.Compression.dll /reference:System.ServiceProcess.dll"
"%cc%" %opts% /out:release\FolderShare.exe Version.cs Disk.cs Engine.cs Accounts.cs Network.cs Permissions.cs Window.cs Bridge.cs Login.cs Channel.cs Update.cs
if errorlevel 1 exit /b 1
"%cc%" %opts% /out:Publisher.exe Publisher.cs Channel.cs
if errorlevel 1 exit /b 1
copy /y *.html release\
if errorlevel 1 exit /b 1
echo Build complete. Use Publisher.exe with the release folder.
