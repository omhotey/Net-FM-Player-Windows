using System;
using System.Text;
namespace NetFm {
  static class StationOrder {
    static string Normalize(string value) { var s=new StringBuilder(); foreach (char c in value ?? "") if (Char.IsLetterOrDigit(c)) s.Append(Char.ToLowerInvariant(c)); return s.ToString(); }
    public static int Rank(string id, string name) {
      string a=Normalize(id), b=Normalize(name);
      if (a=="upwaveradio" || a=="upwave" || b=="upwaveradio" || b=="upwave") return 0;
      if (a=="theprotonsradio" || a=="protonradio" || b=="theprotonsradio" || b=="protonradio") return 1;
      if (a=="gangstashitradio" || a=="gangstashit" || b=="gangstashitradio" || b=="gangstashit") return 2;
      if (a=="steelballsradio" || a=="steelballs" || b=="steelballsradio" || b=="steelballs") return 3;
      if (a=="mirobyte" || a=="mirobyteradio" || b=="mirobyte" || b=="mirobyteradio") return 4;
      if (a=="jah" || a=="jahradio" || b=="jah" || b=="jahradio") return 5;
      return 6;
    }
  }
}
