using System;
using System.IO;
namespace NetFm {
  static class StationPreferenceTest {
    static int Main() {
      string path=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"test-data",Guid.NewGuid().ToString("N"),"last-station.txt");
      var first=new StationPreference(path);
      if (first.Read()!=null) throw new Exception("missing file must not select a station");
      first.Save("upwaveradio");
      var restarted=new StationPreference(path);
      if (restarted.Read()!="upwaveradio") throw new Exception("station was not restored");
      restarted.Save("jah_radio");
      if (new StationPreference(path).Read()!="jah_radio") throw new Exception("station change was not saved");
      restarted.Save("invalid\nline");
      if (restarted.Read()!="jah_radio") throw new Exception("invalid ID replaced valid data");
      string togglePath=Path.Combine(Path.GetDirectoryName(path),"mini-player.txt");
      var toggle=new StationPreference(togglePath);
      if (toggle.Read()=="off") throw new Exception("mini-player must be enabled by default");
      toggle.Save("off");
      if (new StationPreference(togglePath).Read()!="off") throw new Exception("disabled state not restored");
      toggle.Save("on");
      if (new StationPreference(togglePath).Read()!="on") throw new Exception("enabled state not restored");
      Console.WriteLine("PASS: missing preference, saved station, restart, change, invalid input"); return 0;
    }
  }
}
