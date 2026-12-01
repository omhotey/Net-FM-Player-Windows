using System;
using System.Collections.Generic;

namespace NetFmExperimental {
  // Experimental MPEG Layer III frame timeline. It does not read or control an audio device.
  public sealed class Mp3Timeline {
    readonly List<byte> buffer=new List<byte>(); long baseOffset; double seconds;
    readonly Queue<Marker> markers=new Queue<Marker>(); readonly Action<long,double,string> onMarker;
    sealed class Marker { public long Offset; public string Title; }
    public int Frames { get; private set; }
    public double Seconds { get { return seconds; } }
    public Mp3Timeline(Action<long,double,string> callback) { onMarker=callback; }
    public void Mark(long offset,string title) { markers.Enqueue(new Marker { Offset=offset,Title=title }); Drain(); }
    public void Feed(byte[] data,int offset,int count) { for(int i=0;i<count;i++)buffer.Add(data[offset+i]); Drain(); }
    void Drain() {
      while(buffer.Count>=4) {
        int len,samples,rate;
        if(!Header(buffer[0],buffer[1],buffer[2],buffer[3],out len,out samples,out rate)) { buffer.RemoveAt(0); baseOffset++; continue; }
        if(buffer.Count<len) return;
        double duration=(double)samples/rate; long end=baseOffset+len;
        while(markers.Count>0 && markers.Peek().Offset<=end) { var mark=markers.Dequeue(); double fraction=Math.Max(0,Math.Min(1,(double)(mark.Offset-baseOffset)/len)); onMarker(mark.Offset,seconds+duration*fraction,mark.Title); }
        buffer.RemoveRange(0,len); baseOffset=end; seconds+=duration; Frames++;
      }
    }
    public static bool Header(byte a,byte b,byte c,byte d,out int length,out int samples,out int rate) {
      length=samples=rate=0; if(a!=0xff || (b&0xe0)!=0xe0)return false;
      int version=(b>>3)&3, layer=(b>>1)&3, bitrate=(c>>4)&15, frequency=(c>>2)&3, padding=(c>>1)&1;
      if(version==1 || layer!=1 || bitrate==0 || bitrate==15 || frequency==3)return false;
      int[] r={44100,48000,32000}; rate=r[frequency]/(version==3?1:version==2?2:4);
      int[] one={0,32,40,48,56,64,80,96,112,128,160,192,224,256,320}; int[] two={0,8,16,24,32,40,48,56,64,80,96,112,128,144,160};
      int kbps=version==3?one[bitrate]:two[bitrate]; samples=version==3?1152:576; length=(version==3?144000:72000)*kbps/rate+padding;
      return length>=4 && length<=4096;
    }
  }
}
