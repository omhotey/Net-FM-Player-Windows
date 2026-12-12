using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
namespace NetFm {
 class UpdateDownloadTest {
  static string Hash(byte[] bytes){using(var sha=SHA256.Create()){var s=new StringBuilder();foreach(var b in sha.ComputeHash(bytes))s.Append(b.ToString("x2"));return s.ToString();}}
  static void ExpectFailure(Action action){try{action();}catch(InvalidOperationException){return;}throw new Exception("expected failure");}
  static int Main(){
   var bytes=Encoding.UTF8.GetBytes("verified update");var hash=Hash(bytes);int progress=0;
   using(var output=new MemoryStream()){UpdateDownload.CopyVerified(new MemoryStream(bytes),output,hash,bytes.Length,p=>progress=p);if(progress!=100||!Convert.ToBase64String(output.ToArray()).Equals(Convert.ToBase64String(bytes)))throw new Exception("download");}
   ExpectFailure(()=>UpdateDownload.CopyVerified(new MemoryStream(bytes),new MemoryStream(),new string('0',64),bytes.Length,null));
   ExpectFailure(()=>UpdateDownload.CopyVerified(new MemoryStream(bytes),new MemoryStream(),hash,bytes.Length+1,null));
   if(!UpdateDownload.AllowedDownloadUri(new Uri("https://release-assets.githubusercontent.com/file"))||UpdateDownload.AllowedDownloadUri(new Uri("https://github.com.evil.example/file"))||UpdateDownload.AllowedDownloadUri(new Uri("http://github.com/file")))throw new Exception("redirect policy");
   Console.WriteLine("PASS: digest, truncated download, progress and redirect policy");return 0;
  }
 }
}
