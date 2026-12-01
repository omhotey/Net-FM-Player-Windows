using System;
using System.Collections.Generic;
using System.Text;
using NetFmExperimental;
class IcyEncodingIntegrationTest {
  static string Read(string text, Encoding encoding) {
    byte[] value=encoding.GetBytes("StreamTitle='"+text+"';"); int blocks=(value.Length+15)/16;
    var bytes=new List<byte>(new byte[]{1,2,3,4,(byte)blocks}); bytes.AddRange(value);
    while(bytes.Count<5+blocks*16)bytes.Add(0);
    var demux=new IcyDemux(4); string title=null; byte[] input=bytes.ToArray();
    for(int i=0;i<input.Length;i++) demux.Feed(input,i,1,(b,o,n)=>{},(offset,t)=>title=t);
    return title;
  }
  static int Main() {
    string text="Э. Успенский - Голубой вагон";
    string wrong=Encoding.GetEncoding(1252).GetString(Encoding.GetEncoding(1251).GetBytes(text));
    if(Read(wrong,Encoding.UTF8)!=text || Read(text,Encoding.UTF8)!=text || Read(text,Encoding.GetEncoding(1251))!=text || Read("Björk - Jóga",Encoding.UTF8)!="Björk - Jóga") return 1;
    Console.WriteLine("PASS: ICY fragmented UTF-8 mojibake, UTF-8 Cyrillic, CP1251 and Latin metadata");return 0;
  }
}
