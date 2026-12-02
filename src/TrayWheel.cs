using System;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace NetFm {
  // NotifyIcon does not expose wheel messages; hit-test its actual shell rectangle.
  sealed class TrayWheel : IDisposable {
    [StructLayout(LayoutKind.Sequential)] struct Rect { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)] struct Identifier { public int Size; public IntPtr Window; public uint Id; public Guid Guid; }
    [StructLayout(LayoutKind.Sequential)] struct Point { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] struct MouseData { public Point Point; public uint Data, Flags, Time; public UIntPtr ExtraInfo; }
    delegate IntPtr HookProc(int code, IntPtr message, IntPtr data);
    [DllImport("user32.dll", SetLastError=true)] static extern IntPtr SetWindowsHookEx(int kind, HookProc callback, IntPtr module, uint thread);
    [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr hook);
    [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr message, IntPtr data);
    [DllImport("kernel32.dll", CharSet=CharSet.Unicode)] static extern IntPtr GetModuleHandle(string name);
    [DllImport("shell32.dll")] static extern int Shell_NotifyIconGetRect(ref Identifier id, out Rect rect);
    readonly NotifyIcon icon; readonly Action<int> change; readonly HookProc callback; IntPtr hook;
    public TrayWheel(NotifyIcon icon, Action<int> change) { this.icon=icon; this.change=change; callback=OnMouse; hook=SetWindowsHookEx(14,callback,GetModuleHandle(null),0); }
    IntPtr OnMouse(int code, IntPtr message, IntPtr data) {
      if(code>=0 && message.ToInt64()==0x20A) try {
        var flags=BindingFlags.Instance|BindingFlags.NonPublic;
        var idField=typeof(NotifyIcon).GetField("id",flags); var windowField=typeof(NotifyIcon).GetField("window",flags);
        var window=windowField==null?null:windowField.GetValue(icon) as NativeWindow;
        if(idField!=null && window!=null && window.Handle!=IntPtr.Zero) {
          var id=new Identifier { Size=Marshal.SizeOf(typeof(Identifier)), Window=window.Handle, Id=unchecked((uint)(int)idField.GetValue(icon)) };
          Rect r; var m=(MouseData)Marshal.PtrToStructure(data,typeof(MouseData));
          if(Shell_NotifyIconGetRect(ref id,out r)==0 && m.Point.X>=r.Left && m.Point.X<r.Right && m.Point.Y>=r.Top && m.Point.Y<r.Bottom) {
            int delta=(short)(m.Data>>16); if(delta!=0) { change(delta); return (IntPtr)1; }
          }
        }
      } catch { }
      return CallNextHookEx(hook,code,message,data);
    }
    public void Dispose() { if(hook!=IntPtr.Zero) { UnhookWindowsHookEx(hook); hook=IntPtr.Zero; } }
  }
}
