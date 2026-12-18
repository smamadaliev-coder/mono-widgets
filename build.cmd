@echo off
setlocal
cd /d "%~dp0"
set "FW=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319"
set "WM=%WINDIR%\System32\WinMetadata"
"%FW%\csc.exe" /nologo /codepage:65001 /target:winexe /platform:x64 /optimize+ /out:Widgets.exe /lib:"%FW%","%FW%\WPF" /r:WindowsBase.dll /r:PresentationCore.dll /r:PresentationFramework.dll /r:System.Xaml.dll /r:System.Management.dll /r:System.Web.Extensions.dll /r:System.Runtime.dll /r:System.Runtime.InteropServices.WindowsRuntime.dll /r:"%WM%\Windows.Foundation.winmd" /r:"%WM%\Windows.Devices.winmd" /r:"%WM%\Windows.Networking.winmd" Widgets.cs Connect.cs
if errorlevel 1 (echo Build failed & exit /b 1)
echo Done: Widgets.exe
"%FW%\csc.exe" /nologo /codepage:65001 /target:winexe /platform:x64 /optimize+ /out:MenuBar.exe /lib:"%FW%","%FW%\WPF" /r:WindowsBase.dll /r:PresentationCore.dll /r:PresentationFramework.dll /r:System.Xaml.dll /r:System.Web.Extensions.dll MenuBar.cs
if errorlevel 1 (echo Build failed & exit /b 1)
echo Done: MenuBar.exe
