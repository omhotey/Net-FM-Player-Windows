using System;
using System.Threading;
using System.Diagnostics;
namespace NetFm {
  static class InstanceSignalsTest {
    static int Main(string[] args) {
      if(args.Length==3 && args[0]=="activate") return InstanceSignals.ActivateExisting(args[1],args[2])?0:1;
      string suffix=Guid.NewGuid().ToString("N"), open=@"Local\NETFM-TEST-OPEN-"+suffix, exit=@"Local\NETFM-TEST-EXIT-"+suffix;
      using(var opened=new ManualResetEvent(false)) using(var exited=new ManualResetEvent(false)) using(var signals=new InstanceSignals(open,exit,()=>opened.Set(),()=>exited.Set())) {
        var exe=Process.GetCurrentProcess().MainModule.FileName;
        using(var child=Process.Start(new ProcessStartInfo(exe,"activate "+open+" "+suffix) { UseShellExecute=false, CreateNoWindow=true })) {
          if(!child.WaitForExit(5000) || child.ExitCode!=0 || !opened.WaitOne(2000)) throw new Exception("activation not received from second process");
        }
        using(var request=EventWaitHandle.OpenExisting(exit)) request.Set();
        if(!exited.WaitOne(2000)) throw new Exception("shutdown not received");
      }
      Console.WriteLine("PASS: cross-process activation and update shutdown"); return 0;
    }
  }
}
