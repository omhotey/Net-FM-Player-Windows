using System;
using System.IO;
using System.Text;

namespace NetFmExperimental {
  // ICY metadata occupies one length byte plus length*16 bytes every metaint audio bytes.
  // This class does not infer playback time: AudioBytes is a stream offset only.
  public sealed class IcyDemux {
    readonly int interval; int remaining, metadataRemaining; bool lengthPending; readonly MemoryStream metadata = new MemoryStream();
    public long AudioBytes { get; private set; }
    public IcyDemux(int interval) { if (interval <= 0 || interval > 16 * 1024 * 1024) throw new ArgumentOutOfRangeException("interval"); this.interval=interval; remaining=interval; }
    public void Feed(byte[] input, int offset, int count, Action<byte[],int,int> audio, Action<long,string> title) {
      if (input==null || offset<0 || count<0 || offset>input.Length-count) throw new ArgumentOutOfRangeException();
      int end=offset+count;
      while(offset<end) {
        if(metadataRemaining>0) { int n=Math.Min(metadataRemaining,end-offset); metadata.Write(input,offset,n); offset+=n; metadataRemaining-=n; if(metadataRemaining==0) { Emit(title); remaining=interval; } continue; }
        if(lengthPending) { metadataRemaining=input[offset++]*16; lengthPending=false; metadata.SetLength(0); if(metadataRemaining==0) remaining=interval; continue; }
        int size=Math.Min(remaining,end-offset); if(size>0) { audio(input,offset,size); offset+=size; remaining-=size; AudioBytes+=size; }
        if(remaining==0) lengthPending=true;
      }
    }
    void Emit(Action<long,string> title) {
      byte[] bytes=metadata.ToArray(); int end=Array.IndexOf(bytes,(byte)0); if(end<0)end=bytes.Length; if(end==0)return;
      string s; try { s=new UTF8Encoding(false,true).GetString(bytes,0,end); } catch(DecoderFallbackException) { s=Encoding.GetEncoding(1251).GetString(bytes,0,end); }
      const string marker="StreamTitle='"; int start=s.IndexOf(marker,StringComparison.OrdinalIgnoreCase); if(start<0)return; start+=marker.Length; int stop=s.IndexOf("';",start,StringComparison.Ordinal); if(stop<0)return;
      string value=s.Substring(start,stop-start).Trim(); if(value.Length>0)title(AudioBytes,MetadataEncoding.Repair(value));
    }
  }
}
