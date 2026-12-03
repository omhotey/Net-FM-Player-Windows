using System;
using System.Runtime.CompilerServices;
using System.Windows;
using LegacyPlayer=System.Windows.Media.MediaPlayer;
namespace NetFm {
 sealed class AdaptiveMediaPlayer {
  FastMediaPlayer fast; LegacyPlayer legacy; bool closed;
  public event EventHandler MediaOpened, MediaEnded;
  public event EventHandler<FastMediaFailureEventArgs> MediaFailed;
  public string Backend { get { return fast!=null?"fast":"legacy"; } }
  [MethodImpl(MethodImplOptions.NoInlining)] static FastMediaPlayer CreateFast() { if(Array.IndexOf(Environment.GetCommandLineArgs(),"--verify-fast-unavailable")>=0)throw new PlatformNotSupportedException("test"); return new FastMediaPlayer(); }
  public AdaptiveMediaPlayer() {
   if(Array.IndexOf(Environment.GetCommandLineArgs(),"--verify-fast-audio")>=0 && Array.IndexOf(Environment.GetCommandLineArgs(),"--verify-legacy-audio")<0) {
    try { fast=CreateFast(); } catch { fast=null; }
   }
   if(fast!=null) {
    fast.MediaOpened+=(s,e)=>{if(!closed && MediaOpened!=null)MediaOpened(this,e);};
    fast.MediaEnded+=(s,e)=>{if(!closed && MediaEnded!=null)MediaEnded(this,e);};
    fast.MediaFailed+=(s,e)=>{if(!closed && MediaFailed!=null)MediaFailed(this,e);};
   } else {
    legacy=new LegacyPlayer();
    legacy.MediaOpened+=(s,e)=>{if(!closed && MediaOpened!=null)MediaOpened(this,e);};
    legacy.MediaEnded+=(s,e)=>{if(!closed && MediaEnded!=null)MediaEnded(this,e);};
    legacy.MediaFailed+=(s,e)=>{if(!closed && MediaFailed!=null)MediaFailed(this,new FastMediaFailureEventArgs(e.ErrorException.Message));};
   }
  }
  public TimeSpan Position { get { return fast!=null?fast.Position:legacy.Position; } }
  public double BufferingProgress { get { return fast!=null?fast.BufferingProgress:legacy.BufferingProgress; } }
  public double Volume { get { return fast!=null?fast.Volume:legacy.Volume; } set { if(fast!=null)fast.Volume=value; else legacy.Volume=value; } }
  public void Open(Uri uri) { if(fast!=null)fast.Open(uri); else legacy.Open(uri); }
  public void Play() { if(fast!=null)fast.Play(); else legacy.Play(); }
  public void Close() { if(closed)return;closed=true;if(fast!=null)fast.Close();else legacy.Close(); }
 }
}
