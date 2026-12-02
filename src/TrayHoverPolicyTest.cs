using System;
namespace NetFm {
  static class TrayHoverPolicyTest {
    static void Check(bool actual, bool expected, string message) { if (actual != expected) throw new Exception(message); }
    static int Main() {
      Check(TrayHoverPolicy.ShouldHide(false,true,0),true,"outside click");
      Check(TrayHoverPolicy.ShouldHide(true,true,0),false,"interaction inside");
      Check(TrayHoverPolicy.ShouldHide(true,false,2.99),false,"less than three seconds");
      Check(TrayHoverPolicy.ShouldHide(true,false,3),true,"idle on panel");
      Check(TrayHoverPolicy.ShouldHide(false,false,3),true,"idle away from panel");
      Console.WriteLine("PASS: outside click, panel interaction and three-second idle"); return 0;
    }
  }
}
