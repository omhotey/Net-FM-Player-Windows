using System;
using System.Threading;
using System.Runtime.InteropServices;
namespace NetFm {
  sealed class InstanceSignals : IDisposable {
    const string OpenName = @"Local\NetFmWindowsActivate";
    const string ExitName = @"Local\NetFmWindowsExitForUpdate";
    readonly EventWaitHandle open, exit;
    readonly Thread worker;
    volatile bool stopped;
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] static extern IntPtr FindWindow(string cls, string title);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint processId);
    [DllImport("user32.dll")] static extern bool AllowSetForegroundWindow(uint processId);
    public InstanceSignals(Action onOpen, Action onExit) : this(OpenName, ExitName, onOpen, onExit) {}
    internal InstanceSignals(string openName, string exitName, Action onOpen, Action onExit) {
      open = new EventWaitHandle(false,EventResetMode.AutoReset,openName);
      exit = new EventWaitHandle(false,EventResetMode.AutoReset,exitName);
      worker = new Thread(delegate() { try { while (!stopped) { int n=WaitHandle.WaitAny(new WaitHandle[]{open,exit}); if(stopped) break; if(n==0) onOpen(); else onExit(); } } catch (ObjectDisposedException) {} });
      worker.IsBackground=true; worker.Start();
    }
    public static bool ActivateExisting() { return ActivateExisting(OpenName, "NET FM — радио"); }
    internal static bool ActivateExisting(string eventName, string title) {
      var hwnd=FindWindow(null,title); uint pid;
      if(hwnd!=IntPtr.Zero) { GetWindowThreadProcessId(hwnd,out pid); if(pid!=0) AllowSetForegroundWindow(pid); }
      for(int i=0;i<20;i++) { EventWaitHandle signal; if(EventWaitHandle.TryOpenExisting(eventName,out signal)) { using(signal) return signal.Set(); } Thread.Sleep(100); }
      return false;
    }
    public void Dispose() { stopped=true; open.Set(); worker.Join(1000); open.Dispose(); exit.Dispose(); }
  }
}
