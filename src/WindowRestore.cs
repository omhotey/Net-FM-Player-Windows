using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
namespace NetFm {
  static class WindowRestore {
    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr window, int command);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr window);
    public static void Show(Window window, bool activate) {
      window.ShowInTaskbar=true;
      window.Show();
      window.WindowState=WindowState.Normal;
      var handle=new WindowInteropHelper(window).Handle;
      if (activate && handle!=IntPtr.Zero) { ShowWindow(handle,9); SetForegroundWindow(handle); }
      if (activate) window.Activate();
    }
  }
}
