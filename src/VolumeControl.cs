using System;
using System.Globalization;
using System.IO;
using System.Text;

namespace NetFm {
  // The desired level and mute are the only state; the attached player is an output.
  sealed class VolumeControl {
    double level; bool muted; Action<double> output; readonly Action<double,bool> changed;
    public VolumeControl(double initial) : this(initial, false, null) { }
    internal VolumeControl(double initial, bool initialMuted, Action<double,bool> onChanged) { level=Math.Max(0,Math.Min(1,initial)); muted=initialMuted; changed=onChanged; }
    public double Level { get { return level; } }
    public bool Muted { get { return muted; } }
    public double Effective { get { return muted ? 0 : level; } }
    public void SetLevel(double value) {
      if (Double.IsNaN(value) || Double.IsInfinity(value)) return;
      level=Math.Max(0,Math.Min(1,value)); muted=false; Apply(); if(changed!=null) changed(level,muted);
    }
    public void ToggleMute() { muted=!muted; Apply(); if(changed!=null) changed(level,muted); }
    public void Attach(Action<double> sink) { output=sink; Apply(); }
    public void Detach() { output=null; }
    public void Apply() { if(output!=null) output(Effective); }
  }
  sealed class VolumePreference {
    readonly string path;
    public VolumePreference(string filePath) { path=filePath; }
    public static VolumeControl CreateForUser() {
      return new VolumePreference(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"NET-FM","WindowsPlayer","volume.txt")).Create();
    }
    public VolumeControl Create() {
      double level=.85; bool muted=false;
      try {
        if(File.Exists(path) && new FileInfo(path).Length<=128) {
          var parts=File.ReadAllText(path,Encoding.UTF8).Trim().Split('|'); double parsed;
          if(parts.Length==2 && Double.TryParse(parts[0],NumberStyles.Float,CultureInfo.InvariantCulture,out parsed) && !Double.IsNaN(parsed) && !Double.IsInfinity(parsed) && parsed>=0 && parsed<=1 && (parts[1]=="0" || parts[1]=="1")) { level=parsed; muted=parts[1]=="1"; }
        }
      } catch { }
      return new VolumeControl(level,muted,Save);
    }
    void Save(double level,bool muted) {
      try { Directory.CreateDirectory(Path.GetDirectoryName(path)); File.WriteAllText(path,level.ToString("R",CultureInfo.InvariantCulture)+"|"+(muted?"1":"0"),new UTF8Encoding(false)); } catch { }
    }
  }
}
