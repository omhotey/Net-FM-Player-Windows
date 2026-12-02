using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Automation;
namespace NetFm {
  static class LegacyClose {
    delegate bool EnumProc(IntPtr hwnd, IntPtr state);
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc callback, IntPtr state);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr hwnd, int command);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr hwnd, System.Text.StringBuilder text, int max);
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr hwnd, System.Text.StringBuilder text, int max);
    [STAThread] static int Main(string[] args) {
      if(args.Length<1 || args.Length>2) return 2;
      Action<string> log = delegate(string message) { if(args.Length==2 && args[1]=="--debug") try { File.AppendAllText(Path.Combine(Path.GetDirectoryName(args[0]),"close-debug.log"),message+Environment.NewLine); } catch {} };
      string expected; try { expected=Path.GetFullPath(args[0]); } catch { return 2; }
      foreach(var process in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(expected))) {
        using(process) { try {
          log("path="+process.MainModule.FileName); if(!String.Equals(Path.GetFullPath(process.MainModule.FileName),expected,StringComparison.OrdinalIgnoreCase)) continue;
          IntPtr target=IntPtr.Zero;
          EnumWindows(delegate(IntPtr h,IntPtr state) { uint pid; GetWindowThreadProcessId(h,out pid); if(pid!=process.Id)return true; var title=new System.Text.StringBuilder(256); GetWindowText(h,title,title.Capacity); log("window="+title.ToString()+" hwnd="+h); if(title.ToString()=="NET FM — Windows (проверочная сборка)" || title.ToString()=="NET FM — радио") { target=h; return false; } return true; },IntPtr.Zero);
          if(target==IntPtr.Zero) { log("missing window"); return 3; }
          EnumWindows(delegate(IntPtr h,IntPtr state) { uint pid; GetWindowThreadProcessId(h,out pid); if(pid==process.Id) { var cls=new System.Text.StringBuilder(256); GetClassName(h,cls,cls.Capacity); log("class="+cls+" hwnd="+h); if(cls.ToString().StartsWith("WindowsForms10.Window",StringComparison.Ordinal)) PostMessage(h,0x800,IntPtr.Zero,(IntPtr)0x203); } return true; },IntPtr.Zero);
          Thread.Sleep(500);
          ShowWindow(target,9);
          for(int i=0;i<30;i++) { try {
            var root=AutomationElement.FromHandle(target); log("root="+(root==null?"null":root.Current.Name));
            var button=root.FindFirst(TreeScope.Descendants,new AndCondition(new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Button),new PropertyCondition(AutomationElement.AutomationIdProperty,"hide")));
            log("button="+(button==null?"null":button.Current.Name)); object pattern; if(button!=null && button.TryGetCurrentPattern(InvokePattern.Pattern,out pattern)) { ((InvokePattern)pattern).Invoke(); return process.WaitForExit(10000)?0:4; }
          } catch (ElementNotAvailableException) {} Thread.Sleep(100); }
          return 5;
        } catch(Exception e) { log("error="+e.GetType().Name+" "+e.Message); return 6; } }
      }
      return 0;
    }
  }
}
