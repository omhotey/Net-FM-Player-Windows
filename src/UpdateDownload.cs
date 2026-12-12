using System;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
namespace NetFm {
  static class UpdateDownload {
    const long MaxBytes=200L*1024*1024;
    public static bool AllowedDownloadUri(Uri uri) {
      if(uri==null || uri.Scheme!=Uri.UriSchemeHttps || !uri.IsDefaultPort || !String.IsNullOrEmpty(uri.UserInfo)) return false;
      return String.Equals(uri.Host,"github.com",StringComparison.OrdinalIgnoreCase) || String.Equals(uri.Host,"release-assets.githubusercontent.com",StringComparison.OrdinalIgnoreCase) || String.Equals(uri.Host,"objects.githubusercontent.com",StringComparison.OrdinalIgnoreCase) || String.Equals(uri.Host,"github-releases.githubusercontent.com",StringComparison.OrdinalIgnoreCase);
    }
    public static string Download(UpdateResult result, Action<int> progress) {
      if(result==null || !UpdateChecker.IsReleaseUrl(result.Url) || !Regex.IsMatch(result.Digest??"",@"^[a-fA-F0-9]{64}$")) throw new InvalidOperationException("Данные обновления недоступны.");
      string path=Path.Combine(Path.GetTempPath(),"NET-FM-update-"+Guid.NewGuid().ToString("N")+".exe");
      try {
        Uri uri=new Uri(result.Url);
        for(int redirects=0; redirects<6; redirects++) {
          if(!AllowedDownloadUri(uri)) throw new InvalidOperationException("Недопустимый адрес обновления.");
          var req=(HttpWebRequest)WebRequest.Create(uri);req.AllowAutoRedirect=false;req.Timeout=15000;req.ReadWriteTimeout=30000;req.UserAgent="NET-FM-Windows/"+UpdateChecker.BuildVersion;
          using(var response=(HttpWebResponse)req.GetResponse()) {
            int status=(int)response.StatusCode;
            if(status>=300&&status<400){string location=response.Headers[HttpResponseHeader.Location];if(String.IsNullOrEmpty(location))throw new InvalidOperationException("Нет адреса загрузки.");uri=new Uri(uri,location);continue;}
            if(status!=200 || response.ContentLength>MaxBytes)throw new InvalidOperationException("Не удалось загрузить обновление.");
            using(var input=response.GetResponseStream()) using(var output=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None)) CopyVerified(input,output,result.Digest,response.ContentLength,progress);
            return path;
          }
        }
        throw new InvalidOperationException("Слишком много перенаправлений.");
      } catch { try { if(File.Exists(path))File.Delete(path); } catch {} throw; }
    }
    internal static void CopyVerified(Stream input,Stream output,string expected,long total,Action<int> progress) {
      if(total>MaxBytes)throw new InvalidOperationException("Слишком большой файл обновления.");
      using(var sha=SHA256.Create()) {
        byte[] buffer=new byte[32768];long count=0;int n,last=-1;
        while((n=input.Read(buffer,0,buffer.Length))>0){count+=n;if(count>MaxBytes)throw new InvalidOperationException("Слишком большой файл обновления.");output.Write(buffer,0,n);sha.TransformBlock(buffer,0,n,buffer,0);if(progress!=null && total>0){int value=(int)Math.Min(100,count*100/total);if(value!=last){last=value;progress(value);}}}
        sha.TransformFinalBlock(new byte[0],0,0);var hex=new StringBuilder();foreach(byte b in sha.Hash)hex.Append(b.ToString("x2"));
        if(count==0 || (total>=0&&count!=total) || !String.Equals(hex.ToString(),expected,StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Не удалось проверить файл обновления.");
      }
    }
  }
}
