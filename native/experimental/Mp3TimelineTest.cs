using System;
using System.Collections.Generic;
using NetFmExperimental;
class Mp3TimelineTest {
  static int Main() {
    int len,samples,rate; if(!Mp3Timeline.Header(0xff,0xfb,0x90,0,out len,out samples,out rate) || len!=417 || samples!=1152 || rate!=44100)return 1;
    byte[] frame=new byte[len]; frame[0]=0xff;frame[1]=0xfb;frame[2]=0x90; var wire=new byte[len*3]; for(int i=0;i<3;i++)Array.Copy(frame,0,wire,i*len,len);
    for(int chunk=1;chunk<70;chunk++) { var events=new List<double>(); var timeline=new Mp3Timeline((offset,time,title)=>events.Add(time)); int split=500;
      for(int p=0;p<split;p+=chunk)timeline.Feed(wire,p,Math.Min(chunk,split-p)); timeline.Mark(split,"track");
      for(int p=split;p<wire.Length;p+=chunk)timeline.Feed(wire,p,Math.Min(chunk,wire.Length-p));
      double expected=(1152.0/44100.0)*(1.0+(500.0-417)/417); if(events.Count!=1 || Math.Abs(events[0]-expected)>.00001 || timeline.Frames!=3)return 2;
    }
    Console.WriteLine("PASS: MP3 frame duration and fragmented metadata position"); return 0;
  }
}
