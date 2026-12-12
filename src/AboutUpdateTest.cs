using System;
using System.Linq;
namespace NetFm {
  static class AboutUpdateTest {
    static void Assert(bool value,string label) { if (!value) throw new Exception(label); }
    static int Main() {
      string[] input={"MiroByte Radio","UpWave Radio","Jah Radio","SteelBalls Radio","GangstaShit Radio","The Protons Radio","Other A","Other B"};
      string[] expected={"UpWave Radio","The Protons Radio","GangstaShit Radio","SteelBalls Radio","MiroByte Radio","Jah Radio","Other A","Other B"};
      Assert(input.OrderBy(s=>StationOrder.Rank("",s)).SequenceEqual(expected),"station order / stable unknowns");
      Assert(StationOrder.Rank("upwaveradio","")==0 && StationOrder.Rank("theprotonsradio","")==1,"station ids");
      Assert(UpdateChecker.Evaluate("{\"tag_name\":\"v1.0.0\",\"draft\":false,\"prerelease\":false}").State=="current","older version is current");
      Assert(UpdateChecker.Evaluate("{\"tag_name\":\"v0.9.9\",\"draft\":false,\"prerelease\":false}").State=="current","older version is not an update");
      Assert(UpdateChecker.Evaluate("{\"tag_name\":\"v1.0.5\",\"draft\":false,\"prerelease\":false}").State=="current","same version is current");
      var valid=UpdateChecker.Evaluate("{\"tag_name\":\"v1.2.3\",\"draft\":false,\"prerelease\":false,\"assets\":[{\"name\":\"NET-FM-Setup.exe\",\"state\":\"uploaded\",\"browser_download_url\":\"https://github.com/omhotey/Net-FM-Player-Windows/releases/download/v1.2.3/NET-FM-Setup.exe\",\"digest\":\"sha256:0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef\"}]}");
      Assert(valid.State=="available" && valid.Version=="v1.2.3" && UpdateChecker.IsReleaseUrl(valid.Url),"stable release");
      Assert(UpdateChecker.Evaluate("{\"tag_name\":\"v1.2.3\",\"draft\":false,\"prerelease\":false,\"assets\":[]}").State=="error","missing installer");
      Assert(UpdateChecker.Evaluate("{\"tag_name\":\"v1.2.3\",\"draft\":false,\"prerelease\":false,\"assets\":[{\"name\":\"NET-FM-Setup.exe\",\"state\":\"uploaded\",\"browser_download_url\":\"https://github.com/omhotey/Net-FM-Player-Windows/releases/download/v1.2.3/NET-FM-Setup.exe\"}]}").State=="error","missing digest");
      Assert(UpdateChecker.Evaluate("{\"tag_name\":\"v1.2.3\",\"draft\":false,\"prerelease\":false,\"assets\":[{\"name\":\"NET-FM-Setup.exe\",\"state\":\"uploaded\",\"browser_download_url\":\"https://evil.example/NET-FM-Setup.exe\"}]}").State=="error","untrusted asset");
      Assert(UpdateChecker.Evaluate("{\"tag_name\":\"v1.2.3-rc1\",\"draft\":false,\"prerelease\":true}").State=="error","prerelease");
      Assert(UpdateChecker.Evaluate("{\"tag_name\":\"v1.2.3\",\"draft\":true,\"prerelease\":false}").State=="error","draft");
      Assert(UpdateChecker.Evaluate("{\"tag_name\":\"v1.2.3/../../evil\",\"draft\":false,\"prerelease\":false}").State=="error","unsafe tag");
      Assert(!UpdateChecker.IsReleaseUrl("https://github.com.evil.test/omhotey/Net-FM-Player-Windows/releases/tag/v1.2.3"),"untrusted host");
      Assert(!UpdateChecker.IsReleaseUrl("https://github.com/omhotey/Net-FM-Player-Windows/releases/tag/v1.2.3?x=1"),"unexpected query");
      Console.WriteLine("PASS: station order, stable releases and allowed release URLs"); return 0;
    }
  }
}
