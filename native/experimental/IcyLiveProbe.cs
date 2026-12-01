using System;
using System.Net;
using NetFmExperimental;
class IcyLiveProbe {
  static int Main() {
    ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
    var req=(HttpWebRequest)WebRequest.Create("https://stream.net-fm.ru/listen/upwaveradio/stream128"); req.Headers.Add("Icy-MetaData","1"); req.Timeout=10000; req.ReadWriteTimeout=10000; req.AllowAutoRedirect=false;
    using(var response=(HttpWebResponse)req.GetResponse()) { int n; if(!Int32.TryParse(response.Headers["icy-metaint"],out n) || n<=0)return 2;
      var demux=new IcyDemux(n); long audio=0; bool metadata=false; var timeline=new Mp3Timeline((offset,seconds,title)=>{metadata=true;Console.WriteLine("metadata byte="+offset+" estimated audio position="+seconds.ToString("F3")+"s title nonempty="+(title.Length>0));});
      using(var stream=response.GetResponseStream()) { byte[] buf=new byte[8192]; while(audio<256000&&!metadata) { int read=stream.Read(buf,0,buf.Length); if(read<=0)break; demux.Feed(buf,0,read,(b,o,c)=>{audio+=c;timeline.Feed(b,o,c);},(offset,title)=>timeline.Mark(offset,title)); } }
      Console.WriteLine("interval="+n+" demuxed_audio_bytes="+audio+" frames="+timeline.Frames); return metadata&&timeline.Frames>10?0:3;
    }
  }
}
