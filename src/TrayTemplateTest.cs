using System;
using System.IO;
using System.Windows.Controls;
using System.Windows.Markup;
namespace NetFm {
  static class TrayTemplateTest {
    [STAThread] static int Main() {
      var source=File.ReadAllText("Player.icy.cs");
      string marker="System.Windows.Markup.XamlReader.Parse(@\"";
      int start=source.IndexOf(marker,StringComparison.Ordinal);
      if (start<0) throw new Exception("template not found"); start+=marker.Length;
      int end=source.IndexOf("\");",start,StringComparison.Ordinal);
      if (end<0) throw new Exception("template end not found");
      var template=XamlReader.Parse(source.Substring(start,end-start)) as ControlTemplate;
      if (template==null || template.TargetType!=typeof(Slider)) throw new Exception("invalid slider template");
      var slider=new Slider { Template=template, Minimum=0, Maximum=1, Value=.5 };
      slider.ApplyTemplate();
      if (slider.Template.FindName("PART_Track",slider)==null) throw new Exception("slider track missing");
      Console.WriteLine("PASS: tray slider template loads and contains a track"); return 0;
    }
  }
}
