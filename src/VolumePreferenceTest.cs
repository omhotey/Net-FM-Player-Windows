using System;
using System.IO;
using System.Globalization;
namespace NetFm {
  static class VolumePreferenceTest {
    static void Check(bool value,string label) { if(!value) throw new Exception(label); }
    static int Main(string[] args) {
      string path=Path.Combine(args[0],"volume.txt"); var prefs=new VolumePreference(path); var v=prefs.Create();
      Check(Math.Abs(v.Level-.85)<.00001 && !v.Muted,"default");
      v.SetLevel(.37); v.ToggleMute(); v=prefs.Create();
      Check(Math.Abs(v.Level-.37)<.00001 && v.Muted && v.Effective==0,"restore muted level");
      v.ToggleMute(); v=prefs.Create(); Check(Math.Abs(v.Effective-.37)<.00001 && !v.Muted,"restore unmuted");
      v.SetLevel(1); Check(prefs.Create().Level==1,"maximum"); v.SetLevel(0); Check(prefs.Create().Level==0,"minimum");
      File.WriteAllText(path,"NaN|1"); v=prefs.Create(); Check(Math.Abs(v.Level-.85)<.00001 && !v.Muted,"invalid fallback");
      File.WriteAllText(path,"0.4|bad"); v=prefs.Create(); Check(Math.Abs(v.Level-.85)<.00001 && !v.Muted,"invalid mute fallback");
      CultureInfo.CurrentCulture=CultureInfo.GetCultureInfo("ru-RU"); v.SetLevel(.42); Check(Math.Abs(prefs.Create().Level-.42)<.00001,"culture-independent");
      Console.WriteLine("PASS: volume and mute survive recreation; bounds and invalid data"); return 0;
    }
  }
}
