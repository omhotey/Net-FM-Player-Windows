using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
namespace NetFm {
  static class WindowRestoreTest {
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr window);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr window);
    [STAThread] static int Main() {
      var app=new Application { ShutdownMode=ShutdownMode.OnExplicitShutdown };
      var window=new Window { Opacity=0, ShowActivated=false, Width=100, Height=100, WindowStyle=WindowStyle.None };
      window.Show(); window.WindowState=WindowState.Minimized; window.ShowInTaskbar=false; window.Hide();
      if (window.IsVisible) throw new Exception("window should be hidden");
      WindowRestore.Show(window,false);
      var handle=new WindowInteropHelper(window).Handle;
      if (!window.IsVisible || !IsWindowVisible(handle) || IsIconic(handle) || window.WindowState!=WindowState.Normal || !window.ShowInTaskbar) throw new Exception("window was not restored");
      window.Close(); app.Shutdown(); Console.WriteLine("PASS: hidden minimized window restored visibly and normally"); return 0;
    }
  }
}
