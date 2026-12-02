using System;
using System.Windows.Threading;
namespace NetFm {
  static class UpdateScheduleTest {
    [STAThread] static int Main() {
      int checks=0; var frame=new DispatcherFrame();
      var schedule=new UpdateSchedule(TimeSpan.FromMilliseconds(50),()=>{ checks++; if(checks==2){scheduleStop();} });
      Action stop=null; stop=()=>{schedule.Stop(); frame.Continue=false;}; scheduleStop=stop;
      var timeout=new DispatcherTimer { Interval=TimeSpan.FromSeconds(3) }; timeout.Tick+=(s,e)=>{timeout.Stop();frame.Continue=false;}; timeout.Start();
      schedule.Start(); Dispatcher.PushFrame(frame); timeout.Stop();
      if(checks!=2)throw new Exception("periodic checks: "+checks);
      Console.WriteLine("PASS: scheduler invokes repeated checks and stops"); return 0;
    }
    static Action scheduleStop;
  }
}
