using System;

namespace NetFm {
  // The desired level and mute are the only state; the attached player is an output.
  sealed class VolumeControl {
    double level; bool muted; Action<double> output;
    public VolumeControl(double initial) { SetLevel(initial); }
    public double Level { get { return level; } }
    public bool Muted { get { return muted; } }
    public double Effective { get { return muted ? 0 : level; } }
    public void SetLevel(double value) {
      if (Double.IsNaN(value) || Double.IsInfinity(value)) return;
      level=Math.Max(0,Math.Min(1,value)); muted=false; Apply();
    }
    public void ToggleMute() { muted=!muted; Apply(); }
    public void Attach(Action<double> sink) { output=sink; Apply(); }
    public void Detach() { output=null; }
    public void Apply() { if(output!=null) output(Effective); }
  }
}
