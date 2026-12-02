using System;
using System.Text;
using System.Text.RegularExpressions;

namespace NetFmExperimental {
  // Port of NF Android metadata/MetadataEncoding.kt: only repair the conservative
  // signature of Windows-1251 bytes previously decoded as Windows-1252.
  public static class MetadataEncoding {
    public static string Repair(string value) {
      if (String.IsNullOrEmpty(value) || !Regex.IsMatch(value,"[\\u00c0-\\u00ff]{3}")) return value;
      try {
        var west=Encoding.GetEncoding(1252,EncoderFallback.ExceptionFallback,DecoderFallback.ExceptionFallback);
        var cyr=Encoding.GetEncoding(1251,EncoderFallback.ExceptionFallback,DecoderFallback.ExceptionFallback);
        string repaired=cyr.GetString(west.GetBytes(value)); int count=0;
        foreach(char c in repaired) if((c>='А' && c<='я') || c=='Ё' || c=='ё') count++;
        return count>=4?repaired:value;
      } catch(ArgumentException) { return value; }
    }
  }
}
