using System;
using System.Diagnostics;
using System.IO;
using System.Windows.Forms;
namespace NetFm {
  static class UpdateRunner {
    [STAThread] static int Main(string[] args) { return Run(args,text=>MessageBox.Show(text,"NET FM",MessageBoxButtons.OK,MessageBoxIcon.Warning)); }
    internal static int Run(string[] args, Action<string> notify) {
      if(args.Length!=3 || !File.Exists(args[0]) || !File.Exists(args[1]) || (args[2]!="play" && args[2]!="pause")) return 2;
      string installer=Path.GetFullPath(args[0]), player=Path.GetFullPath(args[1]);
      bool success=false;
      try {
        string directory=Path.GetDirectoryName(player);
        var start=new ProcessStartInfo { FileName=installer, Arguments="/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /DIR=\""+directory+"\"", UseShellExecute=false, CreateNoWindow=true, WindowStyle=ProcessWindowStyle.Hidden };
        using(var setup=Process.Start(start)) { if(setup==null)throw new InvalidOperationException(); setup.WaitForExit(); success=setup.ExitCode==0; }
      } catch { success=false; }
      try { if(File.Exists(installer))File.Delete(installer); } catch {}
      try { if(!File.Exists(player))throw new FileNotFoundException(); if(Process.Start(new ProcessStartInfo { FileName=player, Arguments=args[2]=="play"?"--resume-update":"", WorkingDirectory=Path.GetDirectoryName(player),UseShellExecute=true })==null)throw new InvalidOperationException(); }
      catch { notify("Не удалось открыть NET FM. Запустите плеер из меню «Пуск».");return 1; }
      if(!success) notify("Не удалось установить обновление. Попробуйте ещё раз.");
      return success?0:1;
    }
  }
}
