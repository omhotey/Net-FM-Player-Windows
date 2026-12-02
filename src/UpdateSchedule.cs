using System;
using System.Windows.Threading;
namespace NetFm {
  sealed class UpdateSchedule {
    readonly DispatcherTimer timer;
    public UpdateSchedule(TimeSpan interval, Action check) {
      if (interval <= TimeSpan.Zero) throw new ArgumentOutOfRangeException("interval");
      if (check == null) throw new ArgumentNullException("check");
      timer = new DispatcherTimer { Interval=interval };
      timer.Tick += delegate { check(); };
    }
    public void Start() { timer.Start(); }
    public void Stop() { timer.Stop(); }
  }
}
