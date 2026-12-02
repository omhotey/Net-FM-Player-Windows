using System;
using System.Windows.Media;
namespace NetFm {
  class VolumeControlTest {
    static void Eq(double actual,double expected,string label) { if(Math.Abs(actual-expected)>0.0001) throw new Exception(label+": "+actual+" expected "+expected); }
    [STAThread] static int Main() {
      var old=new MediaPlayer(); old.Volume=1; old.Close(); Console.WriteLine("WPF after Close: "+old.Volume);
      var volume=new VolumeControl(.85); var first=new MediaPlayer(); Eq(first.Volume,.5,"new unopened default"); volume.SetLevel(1); Eq(first.Volume,.5,"no early player write"); volume.Attach(v=>first.Volume=v); Eq(first.Volume,1,"attach after open");
      volume.SetLevel(1); Eq(first.Volume,1,"maximum");
      volume.Detach(); first.Close(); var second=new MediaPlayer(); volume.Attach(v=>second.Volume=v); Eq(second.Volume,1,"switch at maximum");
      volume.SetLevel(.37); Eq(second.Volume,.37,"intermediate");
      volume.Detach(); second.Close(); var third=new MediaPlayer(); volume.Attach(v=>third.Volume=v); Eq(third.Volume,.37,"switch intermediate");
      volume.ToggleMute(); Eq(third.Volume,0,"mute");
      volume.Detach(); third.Close(); var fourth=new MediaPlayer(); volume.Attach(v=>fourth.Volume=v); Eq(fourth.Volume,0,"switch while muted");
      volume.ToggleMute(); Eq(fourth.Volume,.37,"unmute restores level");
      volume.Detach(); fourth.Close(); var fifth=new MediaPlayer(); volume.Attach(v=>fifth.Volume=v); Eq(fifth.Volume,.37,"resume");
      volume.SetLevel(Double.NaN); Eq(fifth.Volume,.37,"invalid level ignored");
      volume.SetLevel(2); Eq(volume.Level,1,"upper bound");
      volume.SetLevel(-1); Eq(volume.Level,0,"lower bound");
      volume.SetLevel(.4); volume.ToggleMute(); volume.SetLevel(.45); Eq(volume.Effective,.45,"volume change unmutes");
      fifth.Close(); Console.WriteLine("PASS: level, switch, mute, resume with real WPF MediaPlayer properties; no audio-output measurement");return 0;
    }
  }
}
