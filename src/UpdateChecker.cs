using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
namespace NetFm {
  sealed class UpdateResult { public string State, Version, Url, Digest; }
  static class UpdateChecker {
    public const string BuildVersion="1.0.4";
    const string Endpoint="https://api.github.com/repos/omhotey/Net-FM-Player-Windows/releases/latest";
    public static UpdateResult Check() {
      try {
        var req=(HttpWebRequest)WebRequest.Create(Endpoint); req.UserAgent="NET-FM-Windows/"+BuildVersion; req.Accept="application/vnd.github+json"; req.Timeout=8000; req.ReadWriteTimeout=8000; req.AllowAutoRedirect=false;
        using (var response=(HttpWebResponse)req.GetResponse()) using (var stream=response.GetResponseStream()) using (var data=new MemoryStream()) {
          byte[] buffer=new byte[8192]; int n; while ((n=stream.Read(buffer,0,buffer.Length))>0) { if (data.Length+n>524288) return new UpdateResult { State="error" }; data.Write(buffer,0,n); }
          return Evaluate(Encoding.UTF8.GetString(data.ToArray()));
        }
      } catch (WebException e) { var response=e.Response as HttpWebResponse; if (response!=null) { int status=(int)response.StatusCode; response.Dispose(); if (status==404) return new UpdateResult { State="unavailable" }; } return new UpdateResult { State="error" }; }
      catch { return new UpdateResult { State="error" }; }
    }
    public static UpdateResult Evaluate(string json) {
      try {
        var data=new JavaScriptSerializer().DeserializeObject(json) as Dictionary<string,object>;
        if (data==null || !data.ContainsKey("draft") || !(data["draft"] is bool) || (bool)data["draft"] || !data.ContainsKey("prerelease") || !(data["prerelease"] is bool) || (bool)data["prerelease"] || !data.ContainsKey("tag_name")) return new UpdateResult { State="error" };
        string tag=data["tag_name"] as string; if (tag==null || !Regex.IsMatch(tag,@"^v?(0|[1-9][0-9]{0,7})\.(0|[1-9][0-9]{0,7})\.(0|[1-9][0-9]{0,7})$",RegexOptions.CultureInvariant)) return new UpdateResult { State="error" };
        Version latest; if (!Version.TryParse(tag.TrimStart('v'),out latest)) return new UpdateResult { State="error" };
        int suffix=BuildVersion.IndexOf('-'); string numeric=suffix<0?BuildVersion:BuildVersion.Substring(0,suffix); Version current;
        if (!Version.TryParse(numeric,out current)) return new UpdateResult { State="error" };
        int comparison=latest.CompareTo(current); bool newer=comparison>0 || (comparison==0 && suffix>=0);
        if (!newer) return new UpdateResult { State="current", Version=tag };
        object rawAssets; object[] assets;
        if (!data.TryGetValue("assets",out rawAssets) || (assets=rawAssets as object[])==null) return new UpdateResult { State="error" };
        string expected="https://github.com/omhotey/Net-FM-Player-Windows/releases/download/"+Uri.EscapeDataString(tag)+"/NET-FM-Setup.exe";
        foreach (object raw in assets) { var asset=raw as Dictionary<string,object>; object name, url, state, digest; if (asset!=null && asset.TryGetValue("name",out name) && (name as string)=="NET-FM-Setup.exe" && asset.TryGetValue("state",out state) && (state as string)=="uploaded" && asset.TryGetValue("browser_download_url",out url) && String.Equals(url as string,expected,StringComparison.Ordinal) && asset.TryGetValue("digest",out digest) && digest is string && Regex.IsMatch((string)digest,@"^sha256:[0-9a-fA-F]{64}$",RegexOptions.CultureInvariant)) return new UpdateResult { State="available", Version=tag, Url=expected, Digest=((string)digest).Substring(7).ToLowerInvariant() }; }
        return new UpdateResult { State="error" };
      } catch { return new UpdateResult { State="error" }; }
    }
    public static bool IsReleaseUrl(string url) {
      Uri u; return Uri.TryCreate(url,UriKind.Absolute,out u) && u.Scheme==Uri.UriSchemeHttps && u.Host.Equals("github.com",StringComparison.OrdinalIgnoreCase) && u.IsDefaultPort && String.IsNullOrEmpty(u.UserInfo) && String.IsNullOrEmpty(u.Query) && String.IsNullOrEmpty(u.Fragment) && Regex.IsMatch(u.AbsolutePath,@"^/omhotey/Net-FM-Player-Windows/releases/download/v?(0|[1-9][0-9]{0,7})\.(0|[1-9][0-9]{0,7})\.(0|[1-9][0-9]{0,7})/NET-FM-Setup\.exe$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    }
  }
}
