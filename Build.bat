@echo off
cd /d "%~dp0"
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%CSC%" (
  echo Could not find the C# compiler that comes with the .NET Framework.
  pause
  exit /b 1
)
"%CSC%" /nologo /target:winexe /platform:anycpu /win32icon:app.ico /resource:app.ico,app.ico /resource:logo.png,logo.png /resource:words.txt,words.txt /resource:DICTIONARY-LICENSE.txt,DICTIONARY-LICENSE.txt /out:RetroTracker.exe /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Xml.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll RetroTracker.cs SpellCheck.cs Theme.cs QuickNotes.cs QuickEdit.cs
if errorlevel 1 (
  echo.
  echo BUILD FAILED. Copy the messages above and send them to Claude.
  echo If RetroTracker is open, close it and try again.
) else (
  echo.
  echo Success. Double-click RetroTracker.exe to start the program.
)
pause
