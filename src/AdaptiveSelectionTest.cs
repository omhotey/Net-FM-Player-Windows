using System;
using NetFm;
class AdaptiveSelectionTest {
 [STAThread] static void Main(string[] args) {
  var p=new AdaptiveMediaPlayer(); string expected=Array.IndexOf(args,"--verify-fast-audio")>=0 && Array.IndexOf(args,"--verify-fast-unavailable")<0 && Array.IndexOf(args,"--verify-legacy-audio")<0 ? "fast":"legacy";
  if(p.Backend!=expected)throw new Exception("backend="+p.Backend+" expected="+expected);
  p.Volume=.37; if(Math.Abs(p.Volume-.37)>.001)throw new Exception("volume readback");
  p.Volume=0; if(p.Volume!=0)throw new Exception("mute readback");
  p.Close();p.Close(); Console.WriteLine("PASS: "+expected+" selection, volume and repeated close");
 }
}
