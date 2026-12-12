@echo off
setlocal
cd /d "%~dp0"
"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /codepage:65001 /target:winexe /platform:x64 /win32icon:netfm.ico /out:NET-FM-ICY-candidate.exe /lib:"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\WPF" /r:WindowsBase.dll /r:PresentationCore.dll /r:PresentationFramework.dll /r:System.Xaml.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Web.Extensions.dll /r:Microsoft.Web.WebView2.Core.dll /r:Microsoft.Web.WebView2.Wpf.dll /r:"%WINDIR%\System32\WinMetadata\Windows.Media.winmd" /r:"%WINDIR%\System32\WinMetadata\Windows.Foundation.winmd" /r:System.Runtime.dll /r:System.Runtime.WindowsRuntime.dll VersionInfo.cs FastMediaPlayer.cs AdaptiveMediaPlayer.cs Player.icy.cs IcyDemux.cs Mp3Timeline.cs MetadataEncoding.cs VolumeControl.cs TrayWheel.cs TrayHoverPolicy.cs StationPreference.cs WindowRestore.cs InstanceSignals.cs StationOrder.cs UpdateChecker.cs UpdateDownload.cs UpdateSchedule.cs
if errorlevel 1 exit /b %errorlevel%
"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /codepage:65001 /target:winexe /platform:x64 /out:LegacyClose.exe /lib:"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\WPF" /r:UIAutomationClient.dll /r:UIAutomationTypes.dll /r:WindowsBase.dll LegacyClose.cs
if errorlevel 1 exit /b %errorlevel%
"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /codepage:65001 /target:winexe /platform:x64 /out:UpdateRunner.exe /r:System.Windows.Forms.dll UpdateRunner.cs
exit /b %errorlevel%
