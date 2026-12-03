using System;
using System.IO;
using System.Text;
namespace NetFm {
  sealed class StationPreference {
    readonly string path;
    public StationPreference(string filePath) { path=filePath; }
    public static StationPreference ForUser() {
      return new StationPreference(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"NET-FM","WindowsPlayer","last-station.txt"));
    }
    public static StationPreference ForMiniPlayer() {
      return new StationPreference(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"NET-FM","WindowsPlayer","mini-player.txt"));
    }
    public static StationPreference ForQuality() {
      return new StationPreference(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"NET-FM","WindowsPlayer","preferred-quality.txt"));
    }
    public string Read() {
      try { if (!File.Exists(path)) return null; var info=new FileInfo(path); if (info.Length>512) return null; string value=File.ReadAllText(path,Encoding.UTF8).Trim(); return Valid(value)?value:null; } catch { return null; }
    }
    public void Save(string id) {
      if (!Valid(id)) return;
      try { Directory.CreateDirectory(Path.GetDirectoryName(path)); File.WriteAllText(path,id,new UTF8Encoding(false)); } catch { }
    }
    static bool Valid(string value) { return !String.IsNullOrWhiteSpace(value) && value.Length<=128 && value.IndexOfAny(new char[]{'\r','\n','\0'})<0; }
  }
}
