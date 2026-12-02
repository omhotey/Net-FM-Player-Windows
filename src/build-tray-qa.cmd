@echo off
setlocal
cd /d "%~dp0"
"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /codepage:65001 /define:TRAY_VERIFY /target:winexe /platform:x64 /win32icon:netfm.ico /out:NET-FM-tray-QA.exe /lib:"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\WPF" /r:WindowsBase.dll /r:PresentationCore.dll /r:PresentationFramework.dll /r:System.Xaml.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Web.Extensions.dll /r:Microsoft.Web.WebView2.Core.dll /r:Microsoft.Web.WebView2.Wpf.dll Player.icy.cs IcyDemux.cs Mp3Timeline.cs MetadataEncoding.cs VolumeControl.cs TrayHoverPolicy.cs StationPreference.cs
exit /b %errorlevel%
