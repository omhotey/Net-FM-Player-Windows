using System;
using System.Windows.Threading;
using NetFm;
class AdaptiveFailureTest {
 [STAThread] static int Main(string[] args) {
  var p=new AdaptiveMediaPlayer(); bool failed=false; string backend=p.Backend;
  var timer=new DispatcherTimer { Interval=TimeSpan.FromSeconds(8) };
  timer.Tick+=(s,e)=>{timer.Stop();Dispatcher.CurrentDispatcher.BeginInvokeShutdown(DispatcherPriority.Background);};
  p.MediaOpened+=(s,e)=>{Console.WriteLine("unexpected open");Dispatcher.CurrentDispatcher.BeginInvokeShutdown(DispatcherPriority.Background);};
  p.MediaFailed+=(s,e)=>{failed=true;timer.Stop();Console.WriteLine("PASS: "+backend+" reports connection failure");Dispatcher.CurrentDispatcher.BeginInvokeShutdown(DispatcherPriority.Background);};
  try { p.Open(new Uri("http://127.0.0.1:1/unreachable.mp3")); timer.Start(); Dispatcher.Run(); }
  finally { p.Close(); }
  if(!failed)Console.WriteLine("FAIL: "+backend+" did not report failure");return failed?0:1;
 }
}
