@echo off
rem Builds SleepTimer.exe with the C# compiler that ships with Windows.
setlocal
cd /d "%~dp0"
set FW=C:\Windows\Microsoft.NET\Framework64\v4.0.30319
set ICON=
if exist src\hourglass.ico set ICON=/win32icon:src\hourglass.ico
%FW%\csc.exe /nologo /codepage:65001 /target:winexe /optimize+ /out:SleepTimer.exe %ICON% /win32manifest:src\app.manifest ^
 /resource:src\Main.xaml,Main.xaml /lib:%FW%,%FW%\WPF /r:PresentationFramework.dll /r:PresentationCore.dll ^
 /r:WindowsBase.dll /r:System.Xaml.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll src\*.cs
