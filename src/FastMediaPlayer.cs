using System;
using System.Reflection;
using System.Windows.Threading;
using Windows.Foundation;
using Windows.Media.Core;
using WinPlayer=Windows.Media.Playback.MediaPlayer;
using WinFailure=Windows.Media.Playback.MediaPlayerFailedEventArgs;
namespace NetFm {
 sealed class FastMediaFailureEventArgs : EventArgs { public Exception ErrorException { get; private set; } public FastMediaFailureEventArgs(string message) { ErrorException=new InvalidOperationException(message); } }
 sealed class FastMediaPlayer {
  readonly Dispatcher dispatcher; readonly WinPlayer media;
  readonly EventInfo openedInfo, failedInfo, endedInfo; readonly object openedToken, failedToken, endedToken;
  bool closed; double desiredVolume=.5;
  public event EventHandler MediaOpened, MediaEnded;
  public event EventHandler<FastMediaFailureEventArgs> MediaFailed;
  public FastMediaPlayer() {
   dispatcher=Dispatcher.CurrentDispatcher; media=new WinPlayer();
   try {
   media.AutoPlay=false; media.RealTimePlayback=false; media.Volume=desiredVolume;
   openedInfo=typeof(WinPlayer).GetEvent("MediaOpened"); failedInfo=typeof(WinPlayer).GetEvent("MediaFailed"); endedInfo=typeof(WinPlayer).GetEvent("MediaEnded");
   TypedEventHandler<WinPlayer,object> opened=(p,e)=>Post(()=>{if(MediaOpened!=null)MediaOpened(this,EventArgs.Empty);});
   TypedEventHandler<WinPlayer,WinFailure> failed=(p,e)=>{string detail=e.ErrorMessage;Post(()=>{if(MediaFailed!=null)MediaFailed(this,new FastMediaFailureEventArgs(detail));});};
   TypedEventHandler<WinPlayer,object> ended=(p,e)=>Post(()=>{if(MediaEnded!=null)MediaEnded(this,EventArgs.Empty);});
   openedToken=openedInfo.GetAddMethod().Invoke(media,new object[]{opened}); failedToken=failedInfo.GetAddMethod().Invoke(media,new object[]{failed}); endedToken=endedInfo.GetAddMethod().Invoke(media,new object[]{ended});
   } catch { media.Dispose(); throw; }
  }
  void Post(Action action) { if(dispatcher.HasShutdownStarted)return; dispatcher.BeginInvoke(new Action(()=>{if(!closed)action();})); }
  public TimeSpan Position { get { return closed?TimeSpan.Zero:media.PlaybackSession.Position; } }
  public double BufferingProgress { get { return closed?0:media.PlaybackSession.BufferingProgress; } }
  public double Volume { get { return closed?desiredVolume:media.Volume; } set { desiredVolume=Math.Max(0,Math.Min(1,value)); if(!closed)media.Volume=desiredVolume; } }
  public void Open(Uri uri) { if(closed)throw new ObjectDisposedException("FastMediaPlayer"); media.Source=MediaSource.CreateFromUri(uri); }
  public void Play() { if(!closed)media.Play(); }
  public void Close() { if(closed)return; closed=true; try { openedInfo.GetRemoveMethod().Invoke(media,new[]{openedToken}); failedInfo.GetRemoveMethod().Invoke(media,new[]{failedToken}); endedInfo.GetRemoveMethod().Invoke(media,new[]{endedToken}); } finally { media.Dispose(); } }
 }
}
