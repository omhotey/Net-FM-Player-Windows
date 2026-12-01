using System;
using System.Collections.Generic;
using System.Text;
using NetFmExperimental;
class IcyDemuxTest {
  static int Main() {
    byte[] m=new byte[32]; byte[] text=Encoding.UTF8.GetBytes("StreamTitle='A - B';"); Array.Copy(text,m,text.Length);
    var wire=new List<byte>(); wire.AddRange(new byte[]{1,2,3,4}); wire.Add(2); wire.AddRange(m); wire.AddRange(new byte[]{5,6,7,8}); wire.Add(0); wire.AddRange(new byte[]{9,10});
    for(int chunk=1;chunk<=wire.Count;chunk++) { var d=new IcyDemux(4); var audio=new List<byte>(); var events=new List<string>(); var bytes=wire.ToArray();
      for(int p=0;p<bytes.Length;p+=chunk) d.Feed(bytes,p,Math.Min(chunk,bytes.Length-p),(b,o,n)=>{for(int i=0;i<n;i++)audio.Add(b[o+i]);},(pos,title)=>events.Add(pos+":"+title));
      if(BitConverter.ToString(audio.ToArray())!="01-02-03-04-05-06-07-08-09-0A" || events.Count!=1 || events[0]!="4:A - B") return 1;
    }
    Console.WriteLine("PASS: ICY framing across all chunk sizes, audio preserved, metadata offset captured"); return 0;
  }
}
