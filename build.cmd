@echo off
setlocal
cd /d "%~dp0"
set "FW=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319"
"%FW%\csc.exe" /nologo /codepage:65001 /target:winexe /platform:x64 /optimize+ /out:Widgets.exe /lib:"%FW%","%FW%\WPF" /r:WindowsBase.dll /r:PresentationCore.dll /r:PresentationFramework.dll /r:System.Xaml.dll /r:System.Management.dll /r:System.Web.Extensions.dll Widgets.cs
if errorlevel 1 (echo Build failed & exit /b 1)
echo Done: Widgets.exe