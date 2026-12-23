@echo off
rem Builds SleepTimer.exe with the C# compiler that ships with Windows.
setlocal
cd /d "%~dp0"
set FW=C:\Windows\Microsoft.NET\Framework64\v4.0.30319
set ICON=
rem Pass another file name to build beside a copy that is running.
set OUT=%~1
if "%OUT%"=="" set OUT=SleepTimer.exe
if exist src\hourglass.ico set ICON=/win32icon:src\hourglass.ico
%FW%\csc.exe /nologo /codepage:65001 /target:winexe /optimize+ "/out:%OUT%" %ICON% /win32manifest:src\app.manifest ^
 /resource:src\Main.xaml,Main.xaml /resource:CHANGELOG.md,Changelog /lib:%FW%,%FW%\WPF /r:PresentationFramework.dll /r:PresentationCore.dll ^
 /r:WindowsBase.dll /r:System.Xaml.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll src\*.cs
