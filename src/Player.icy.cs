using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using System.Windows.Shell;
using System.Runtime.InteropServices;
using System.Windows.Interop;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using NetFmExperimental;
using MediaPlayer = NetFm.AdaptiveMediaPlayer;
using Forms = System.Windows.Forms;

namespace NetFm {
  sealed class StreamChoice { public string Url { get; set; } public string Label { get; set; } }
  sealed class Station { public string Id { get; set; } public string Name { get; set; } public string Url { get; set; } public List<StreamChoice> Streams { get; set; } public override string ToString() { return Name; } }
  sealed class TrackInfo { public string Artist, Title, Text, Key, ArtworkUrl, ArtworkData, ArtworkHash; public int? ListenerCount; public double Duration, Elapsed; public BitmapImage Artwork; }
  sealed class StreamBridge : IDisposable {
    readonly TcpListener listener; readonly string url, token = Guid.NewGuid().ToString("N");
    volatile bool stopped; HttpWebRequest upstream; HttpWebResponse response; TcpClient client; readonly Action<string> trace; readonly Action<double,string> marker;
    public StreamBridge(string source, Action<string> diagnostic, Action<double,string> onMarker) { url = source; trace = diagnostic; marker=onMarker; listener = new TcpListener(IPAddress.Loopback, 0); listener.Start(1); Task.Run((Action)Serve); }
    public Uri Address { get { return new Uri("http://127.0.0.1:" + ((IPEndPoint)listener.LocalEndpoint).Port + "/" + token + ".mp3"); } }
    void Serve() {
      try {
        client = listener.AcceptTcpClient(); trace("local-client"); client.ReceiveTimeout = 5000; var stream = client.GetStream(); var reader = new StreamReader(stream, Encoding.ASCII, false, 1024, true); string line = reader.ReadLine();
        if (line == null || !line.StartsWith("GET /" + token + ".mp3 HTTP/")) return;
        int length = line.Length; while (!String.IsNullOrEmpty(line = reader.ReadLine())) { length += line.Length; if (length > 8192) return; }
        upstream = (HttpWebRequest)WebRequest.Create(url); upstream.AllowAutoRedirect = false; upstream.Timeout = 8000; upstream.ReadWriteTimeout = 15000; upstream.Headers.Add("Icy-MetaData","1");
        response = (HttpWebResponse)upstream.GetResponse(); trace("upstream-headers"); if (response.StatusCode != HttpStatusCode.OK) return;
        byte[] header = Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: audio/mpeg\r\nConnection: close\r\nCache-Control: no-store\r\n\r\n"); stream.Write(header,0,header.Length);
        int interval; bool hasIcy=Int32.TryParse(response.Headers["icy-metaint"],out interval) && interval>0 && interval<=16*1024*1024;
        IcyDemux demux=hasIcy?new IcyDemux(interval):null; Mp3Timeline timeline=hasIcy?new Mp3Timeline((offset,seconds,title)=>marker(seconds,title)):null;
        using (var source = response.GetResponseStream()) { byte[] buffer = new byte[16384]; int n; bool first=true; while (!stopped && (n = source.Read(buffer,0,buffer.Length)) > 0) { if(first){ first=false; trace("first-audio-bytes"); } if(hasIcy) demux.Feed(buffer,0,n,(b,o,c)=>{ timeline.Feed(b,o,c); stream.Write(b,o,c); },(offset,title)=>timeline.Mark(offset,title)); else stream.Write(buffer,0,n); } }
      } catch {} finally { if (client != null) client.Close(); if (response != null) response.Close(); listener.Stop(); }
    }
    public void Dispose() { stopped = true; if (upstream != null) upstream.Abort(); if (response != null) response.Close(); if (client != null) client.Close(); listener.Stop(); }
  }
  sealed class TrayMenuColors : Forms.ProfessionalColorTable {
    static readonly System.Drawing.Color Background = System.Drawing.Color.FromArgb(246, 238, 222);
    static readonly System.Drawing.Color Highlight = System.Drawing.Color.FromArgb(225, 210, 179);
    static readonly System.Drawing.Color Border = System.Drawing.Color.FromArgb(178, 163, 133);
    public override System.Drawing.Color ToolStripDropDownBackground { get { return Background; } }
    public override System.Drawing.Color ImageMarginGradientBegin { get { return Background; } }
    public override System.Drawing.Color ImageMarginGradientMiddle { get { return Background; } }
    public override System.Drawing.Color ImageMarginGradientEnd { get { return Background; } }
    public override System.Drawing.Color MenuBorder { get { return Border; } }
    public override System.Drawing.Color MenuItemBorder { get { return Highlight; } }
    public override System.Drawing.Color MenuItemSelected { get { return Highlight; } }
    public override System.Drawing.Color MenuItemSelectedGradientBegin { get { return Highlight; } }
    public override System.Drawing.Color MenuItemSelectedGradientEnd { get { return Highlight; } }
    public override System.Drawing.Color MenuItemPressedGradientBegin { get { return Highlight; } }
    public override System.Drawing.Color MenuItemPressedGradientEnd { get { return Highlight; } }
    public override System.Drawing.Color CheckBackground { get { return Highlight; } }
    public override System.Drawing.Color CheckSelectedBackground { get { return Highlight; } }
    public override System.Drawing.Color CheckPressedBackground { get { return Highlight; } }
    public override System.Drawing.Color SeparatorDark { get { return Border; } }
    public override System.Drawing.Color SeparatorLight { get { return Background; } }
  }
  sealed class TrayVolumeControl : Forms.Control {
    int value=85;
    public event EventHandler Scroll;
    public int Value { get { return value; } set { this.value=Math.Max(0,Math.Min(100,value)); Invalidate(); } }
    public TrayVolumeControl() { Width=190; Height=32; BackColor=System.Drawing.Color.FromArgb(246,238,222); DoubleBuffered=true; TabStop=true; AccessibleName="Громкость"; }
    protected override void OnPaint(Forms.PaintEventArgs e) {
      base.OnPaint(e); var g=e.Graphics; g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
      float left=10, right=Width-10, y=Height/2f, x=left+(right-left)*value/100f;
      using(var pen=new System.Drawing.Pen(System.Drawing.Color.FromArgb(201,189,161),5)){pen.StartCap=pen.EndCap=System.Drawing.Drawing2D.LineCap.Round;g.DrawLine(pen,left,y,right,y);}
      using(var pen=new System.Drawing.Pen(System.Drawing.Color.FromArgb(22,136,75),5)){pen.StartCap=pen.EndCap=System.Drawing.Drawing2D.LineCap.Round;g.DrawLine(pen,left,y,x,y);}
      using(var b=new System.Drawing.SolidBrush(System.Drawing.Color.FromArgb(246,238,222))) g.FillEllipse(b,x-8,y-8,16,16);
      using(var b=new System.Drawing.SolidBrush(System.Drawing.Color.FromArgb(22,136,75))) g.FillEllipse(b,x-6,y-6,12,12);
    }
    void SetFromMouse(int x) { Value=(int)Math.Round((x-10)*100.0/Math.Max(1,Width-20)); if(Scroll!=null) Scroll(this,EventArgs.Empty); }
    protected override void OnMouseDown(Forms.MouseEventArgs e) { base.OnMouseDown(e); if(e.Button==Forms.MouseButtons.Left){Focus();SetFromMouse(e.X);} }
    protected override void OnMouseMove(Forms.MouseEventArgs e) { base.OnMouseMove(e); if(e.Button==Forms.MouseButtons.Left)SetFromMouse(e.X); }
    protected override bool IsInputKey(Forms.Keys key) { return key==Forms.Keys.Left || key==Forms.Keys.Right || base.IsInputKey(key); }
    protected override void OnKeyDown(Forms.KeyEventArgs e) { base.OnKeyDown(e); if(e.KeyCode==Forms.Keys.Left || e.KeyCode==Forms.Keys.Right){Value+=e.KeyCode==Forms.Keys.Left?-5:5;if(Scroll!=null)Scroll(this,EventArgs.Empty);e.Handled=true;} }
  }
  sealed class TrayMenuRenderer : Forms.ToolStripProfessionalRenderer {
    static readonly System.Drawing.Color Ink=System.Drawing.Color.FromArgb(43,35,27), Green=System.Drawing.Color.FromArgb(22,136,75);
    public TrayMenuRenderer() : base(new TrayMenuColors()) { RoundedEdges=false; }
    static System.Drawing.Drawing2D.GraphicsPath Rounded(System.Drawing.Rectangle r,int radius) { var p=new System.Drawing.Drawing2D.GraphicsPath();int d=radius*2;p.AddArc(r.Left,r.Top,d,d,180,90);p.AddArc(r.Right-d,r.Top,d,d,270,90);p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);p.AddArc(r.Left,r.Bottom-d,d,d,90,90);p.CloseFigure();return p; }
    protected override void OnRenderMenuItemBackground(Forms.ToolStripItemRenderEventArgs e) { if(!e.Item.Selected&&!e.Item.Pressed)return;var r=new System.Drawing.Rectangle(3,1,e.Item.Width-7,e.Item.Height-2);e.Graphics.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;using(var p=Rounded(r,6))using(var b=new System.Drawing.SolidBrush(System.Drawing.Color.FromArgb(226,213,185)))e.Graphics.FillPath(b,p); }
    protected override void OnRenderItemText(Forms.ToolStripItemTextRenderEventArgs e) { e.TextColor=e.Item.Enabled?Ink:System.Drawing.Color.FromArgb(105,93,76);base.OnRenderItemText(e); }
    protected override void OnRenderItemCheck(Forms.ToolStripItemImageRenderEventArgs e) { var r=e.ImageRectangle;e.Graphics.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;using(var pen=new System.Drawing.Pen(Green,2.2f)){pen.StartCap=pen.EndCap=System.Drawing.Drawing2D.LineCap.Round;e.Graphics.DrawLines(pen,new[]{new System.Drawing.Point(r.Left+2,r.Top+r.Height/2),new System.Drawing.Point(r.Left+6,r.Bottom-4),new System.Drawing.Point(r.Right-2,r.Top+3)});} }
    protected override void OnRenderArrow(Forms.ToolStripArrowRenderEventArgs e) { e.ArrowColor=Ink;base.OnRenderArrow(e); }
  }
  sealed class PlayerWindow : Window {
    sealed class TimedIcy { public double Position; public string Title; }
    sealed class PendingQuality { public MediaPlayer Player; public StreamBridge Bridge; public string Url; public int Attempt; public bool Committed; public readonly Queue<TimedIcy> Markers = new Queue<TimedIcy>(); public DispatcherTimer Timeout; public System.Diagnostics.Stopwatch Watch; }
    PendingQuality pendingQuality; string activeStreamUrl;
    readonly Queue<TimedIcy> experimentalMarkers = new Queue<TimedIcy>();
    TrackInfo apiTrack; string audibleTitle, audibleRaw; bool firstTrackTimingUnknown; double audibleMarker, audibleBaseElapsed; DateTimeOffset apiSampleTime;
    [DllImport("user32.dll")] static extern bool ReleaseCapture();
    [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr hWnd, int message, IntPtr wParam, IntPtr lParam);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
    const string Endpoint = "https://stream.net-fm.ru/api/nowplaying";
    MediaPlayer player = new MediaPlayer();
    readonly VolumeControl volume = VolumePreference.CreateForUser();
    readonly StationPreference stationPreference = StationPreference.ForUser();
    readonly StationPreference miniPlayerPreference = StationPreference.ForMiniPlayer();
    readonly ComboBox stations = new ComboBox();
    readonly Button play = new Button(), compact = new Button(), refresh = new Button();
    readonly TextBlock status = new TextBlock(), heading = new TextBlock();
    readonly TextBlock trackTitle = new TextBlock(), artist = new TextBlock(), metadataLabel = new TextBlock();
    readonly Image artwork = new Image();
    readonly Forms.NotifyIcon tray = new Forms.NotifyIcon();
    TrayWheel trayWheel;
    readonly Forms.ToolStripMenuItem trayPlay = new Forms.ToolStripMenuItem();
    readonly Forms.ContextMenuStrip trayMenu = new Forms.ContextMenuStrip();
    readonly Forms.ToolStripMenuItem trayMiniPlayer = new Forms.ToolStripMenuItem("Мини-плеер") { CheckOnClick=true };
    readonly Forms.ToolStripMenuItem trayStations = new Forms.ToolStripMenuItem("Станция");
    readonly Forms.ToolStripMenuItem trayQuality = new Forms.ToolStripMenuItem("Качество");
    readonly Forms.ToolStripMenuItem trayMute = new Forms.ToolStripMenuItem();
    readonly Forms.ToolStripMenuItem trayNow = new Forms.ToolStripMenuItem();
    readonly TrayVolumeControl trayVolume = new TrayVolumeControl();
    bool updatingTrayVolume;
    Window trayPanel;
    Button trayPanelPlay;
    TextBlock trayPanelStation;
    TextBlock trayPanelTrack;
    Border trayTrackViewport;
    TranslateTransform trayTrackTransform;
    Slider trayPanelVolume;
    Border trayVolumeFill;
    Grid trayVolumeTrack;
    bool updatingTrayPanel;
    readonly DispatcherTimer trayHoverTimer = new DispatcherTimer();
    readonly DispatcherTimer trayHoverDelay = new DispatcherTimer();
    readonly DispatcherTimer trayClickTimer = new DispatcherTimer();
    DateTime trayHoverSeen;
    DateTime trayDoubleClickAt;
    System.Drawing.Point trayHoverPoint;
    System.Drawing.Point trayLastMouse;
    bool trayMenuOpen;
    readonly DispatcherTimer retry = new DispatcherTimer();
    readonly DispatcherTimer catalogueRetry = new DispatcherTimer();
    readonly DispatcherTimer metadataTimer = new DispatcherTimer();
    UpdateSchedule updateSchedule;
    readonly WebView2 web = new WebView2();
    readonly TextBlock startupMessage = new TextBlock { Foreground=Brushes.DimGray, FontSize=18, TextAlignment=TextAlignment.Center, HorizontalAlignment=HorizontalAlignment.Center, VerticalAlignment=VerticalAlignment.Center };
    readonly StackPanel startupContent = new StackPanel { HorizontalAlignment=HorizontalAlignment.Center, VerticalAlignment=VerticalAlignment.Center };
    readonly StackPanel startupIndicator = new StackPanel { Orientation=Orientation.Horizontal, HorizontalAlignment=HorizontalAlignment.Center, Margin=new Thickness(0,14,0,0) };
    readonly Button startupClose = new Button { Content="×", FontSize=20, Width=40, Height=32, HorizontalAlignment=HorizontalAlignment.Right, VerticalAlignment=VerticalAlignment.Top, Visibility=Visibility.Collapsed, ToolTip="Закрыть" };
    bool startupStarted;
    void ShowStartupError() { startupMessage.Text="Не удалось загрузить плеер. Перезапустите приложение."; startupIndicator.Visibility=Visibility.Collapsed; startupClose.Visibility=Visibility.Visible; }
    readonly JavaScriptSerializer messageSerializer = new JavaScriptSerializer();
    UpdateResult updateResult = new UpdateResult { State="idle" };
    bool updateChecking, updateManualRequested, updateDownloading;
    bool webReady, audioPlaying, pendingTrayAbout; string streamUrl, stationArt = "", lastArtStamp = null; int stationArtRequest;
    int metadataRequest, metadataSample; TrackInfo currentTrack;
    bool wanted, exiting, isCompact, catalogueLoading; int attempts, attemptId; StreamBridge bridge; System.Diagnostics.Stopwatch attemptWatch;

    public PlayerWindow() {
      Title = "NET FM — радио"; Width = 510; Height = 535; MinWidth = 340; MinHeight = 390;
      WindowStartupLocation = WindowStartupLocation.CenterScreen; Background = new SolidColorBrush(Color.FromRgb(22,35,31)); Foreground = Brushes.White;
      var panel = new StackPanel { Margin = new Thickness(24) }; Content = panel;
      heading.Text = "NET FM"; heading.FontSize = 25; heading.FontWeight = FontWeights.Bold; heading.Foreground = new SolidColorBrush(Color.FromRgb(166,226,170)); panel.Children.Add(heading);
      var caption = new TextBlock { Text = "Выберите станцию", Margin = new Thickness(0,20,0,8) }; panel.Children.Add(caption);
      stations.MinHeight = 32; stations.DisplayMemberPath = "Name"; stations.Foreground = Brushes.Black; stations.Background = Brushes.White;
      var stationStyle = new Style(typeof(ComboBoxItem));
      stationStyle.Setters.Add(new Setter(Control.ForegroundProperty, Brushes.Black));
      stationStyle.Setters.Add(new Setter(Control.BackgroundProperty, Brushes.White));
      stations.ItemContainerStyle = stationStyle; panel.Children.Add(stations);
      var info = new DockPanel { Margin = new Thickness(0,16,0,0), LastChildFill = true }; panel.Children.Add(info);
      var cover = new Grid { Margin = new Thickness(0,0,14,0), Background = new SolidColorBrush(Color.FromRgb(43,65,54)) }; DockPanel.SetDock(cover, Dock.Left); info.Children.Add(cover);
      cover.Children.Add(new TextBlock { Text = "NET FM", Foreground = new SolidColorBrush(Color.FromRgb(166,226,170)), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, FontWeight = FontWeights.Bold });
      artwork.Width = 108; artwork.Height = 108; artwork.Stretch = Stretch.UniformToFill; cover.Children.Add(artwork);
      var words = new StackPanel(); info.Children.Add(words);
      metadataLabel.Text = "ПО ДАННЫМ СТАНЦИИ"; metadataLabel.Foreground = new SolidColorBrush(Color.FromRgb(166,226,170)); metadataLabel.FontSize = 10; words.Children.Add(metadataLabel);
      trackTitle.Text = "Загрузка данных эфира…"; trackTitle.FontSize = 17; trackTitle.FontWeight = FontWeights.SemiBold; trackTitle.TextWrapping = TextWrapping.Wrap; trackTitle.MaxHeight = 50; trackTitle.TextTrimming = TextTrimming.CharacterEllipsis; trackTitle.Margin = new Thickness(0,6,0,0); words.Children.Add(trackTitle);
      artist.TextWrapping = TextWrapping.Wrap; artist.MaxHeight = 42; artist.TextTrimming = TextTrimming.CharacterEllipsis; artist.Margin = new Thickness(0,5,0,0); words.Children.Add(artist);
      var buttons = new WrapPanel { Margin = new Thickness(0,14,0,0) }; panel.Children.Add(buttons);
      play.Content = "▶ Слушать"; play.Padding = new Thickness(12,7,12,7); play.IsEnabled = false; buttons.Children.Add(play);
      compact.Content = "Компактно"; compact.Margin = new Thickness(8,0,0,0); compact.Padding = new Thickness(10,7,10,7); buttons.Children.Add(compact);
      refresh.Content = "Обновить"; refresh.Margin = new Thickness(8,0,0,0); refresh.Padding = new Thickness(10,7,10,7); buttons.Children.Add(refresh);
      status.Margin = new Thickness(0,18,0,0); status.TextWrapping = TextWrapping.Wrap; status.Text = "Загрузка каталога…"; panel.Children.Add(status);
      play.Click += delegate { Toggle(); }; refresh.Click += async delegate { await LoadCatalogue(); }; compact.Click += delegate { SetCompact(!isCompact); };
      catalogueRetry.Interval = TimeSpan.FromSeconds(15);
      catalogueRetry.Tick += async delegate { catalogueRetry.Stop(); if (!exiting && !catalogueLoading && stations.Items.Count == 0) await LoadCatalogue(); };
      stations.SelectionChanged += delegate { var selected = stations.SelectedItem as Station; if (selected != null) { streamUrl = PreferredStream(selected); stationArt = ""; currentTrack = null; apiTrack=null; audibleTitle=null; metadataSample++; trackTitle.Text = "Загрузка данных эфира…"; artist.Text = ""; artwork.Source = null; RefreshStationArt(); RefreshMetadata(); if (wanted) { attempts = 0; StartStream(); } PushState(); } };
      BindPlayer(player);
      retry.Tick += delegate { retry.Stop(); if (wanted) StartStream(); };
      metadataTimer.Interval = TimeSpan.FromSeconds(20); metadataTimer.Tick += delegate { RefreshMetadata(); }; metadataTimer.Start();
      trayMenu.Renderer = new TrayMenuRenderer();
      trayMenu.BackColor = System.Drawing.Color.FromArgb(246, 238, 222);
      trayMenu.ForeColor = System.Drawing.Color.FromArgb(43, 35, 27);
      trayMenu.Font = new System.Drawing.Font("Segoe UI", 9F);
      trayMenu.Padding = new Forms.Padding(8,7,8,7);
      trayMenu.ShowImageMargin = true; trayMenu.ShowCheckMargin = false;
      trayVolume.BackColor = trayMenu.BackColor;
      trayNow.Enabled = false; trayNow.Font = new System.Drawing.Font("Segoe UI", 9F, System.Drawing.FontStyle.Bold); trayMenu.Items.Add(trayNow);
      trayPlay.Click += delegate { Toggle(); }; trayMenu.Items.Add(trayPlay);
      trayMenu.Items.Add(trayStations); trayMenu.Items.Add(trayQuality);
      trayMenu.Items.Add(new Forms.ToolStripLabel("Громкость"));
      trayMenu.Items.Add(new Forms.ToolStripControlHost(trayVolume) { AutoSize=false, Size=new System.Drawing.Size(190, 36) });
      trayVolume.Scroll += delegate { if (!updatingTrayVolume) { volume.SetLevel(trayVolume.Value / 100.0); TraceAttempt(attemptId,"tray-volume-change"); PushState(); } };
      trayMute.Click += delegate { volume.ToggleMute(); TraceAttempt(attemptId,"tray-mute-change"); PushState(); };
      trayMenu.Items.Add(trayMute); trayMenu.Items.Add(new Forms.ToolStripSeparator());
      trayMiniPlayer.Checked = miniPlayerPreference.Read() != "off";
      trayMiniPlayer.CheckedChanged += delegate { miniPlayerPreference.Save(trayMiniPlayer.Checked ? "on" : "off"); if (!trayMiniPlayer.Checked) HideTrayPanel(); };
      trayMenu.Items.Add(trayMiniPlayer);
      trayMenu.Items.Add("Открыть плеер", null, delegate { ShowPlayer(); });
      trayMenu.Items.Add("О приложении", null, delegate { ShowPlayer(); if (webReady && web.CoreWebView2 != null) web.CoreWebView2.PostWebMessageAsJson("{\"kind\":\"show-about\"}"); else pendingTrayAbout=true; });
      trayMenu.Items.Add("Выход", null, delegate { exiting = true; Close(); });
      trayMenu.Opening += delegate { trayMenuOpen=true; HideTrayPanel(); RefreshTrayMenu(); };
      trayMenu.Closed += delegate { trayMenuOpen=false; };
      trayMenu.Opened += delegate { var work=Forms.Screen.FromPoint(Forms.Cursor.Position).WorkingArea; int x=Math.Max(work.Left,Math.Min(trayMenu.Left,work.Right-trayMenu.Width)); int y=Math.Max(work.Top,Math.Min(trayMenu.Top,work.Bottom-trayMenu.Height-10)); trayMenu.Location=new System.Drawing.Point(x,y); };
      foreach (Forms.ToolStripItem item in trayMenu.Items) if (item is Forms.ToolStripMenuItem) item.Padding = new Forms.Padding(4,5,12,5);
      var iconPath = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"netfm.ico");
      if (File.Exists(iconPath)) { Icon = BitmapFrame.Create(new Uri(iconPath)); tray.Icon = new System.Drawing.Icon(iconPath); } else tray.Icon = System.Drawing.SystemIcons.Application;
      tray.Text = String.Empty; tray.ContextMenuStrip = trayMenu; tray.Visible = true;
      trayWheel = new TrayWheel(tray, delta => AdjustVolume(delta / 120.0));
      trayHoverDelay.Interval=TimeSpan.FromMilliseconds(800);
      trayHoverDelay.Tick += delegate { trayHoverDelay.Stop(); var cursor=Forms.Cursor.Position; if (trayMiniPlayer.Checked && !trayMenuOpen && !trayMenu.Visible && Math.Abs(cursor.X-trayHoverPoint.X)<16 && Math.Abs(cursor.Y-trayHoverPoint.Y)<16) ShowTrayPanel(); };
      tray.MouseMove += delegate { if (!trayMiniPlayer.Checked || trayMenuOpen || trayMenu.Visible) return; trayHoverPoint=Forms.Cursor.Position; trayHoverSeen=DateTime.UtcNow; if ((trayPanel==null || !trayPanel.IsVisible) && !trayHoverDelay.IsEnabled) trayHoverDelay.Start(); };
      tray.MouseDown += delegate(object sender, Forms.MouseEventArgs e) { if (e.Button==Forms.MouseButtons.Right) { trayMenuOpen=true; HideTrayPanel(); } };
      trayClickTimer.Interval=TimeSpan.FromMilliseconds(Forms.SystemInformation.DoubleClickTime);
      trayClickTimer.Tick += delegate { trayClickTimer.Stop(); trayHoverPoint=Forms.Cursor.Position; trayHoverSeen=DateTime.UtcNow; if (trayMiniPlayer.Checked && !trayMenuOpen && !trayMenu.Visible) ShowTrayPanel(); };
      tray.MouseClick += delegate(object sender, Forms.MouseEventArgs e) { if (e.Button==Forms.MouseButtons.Left && (DateTime.UtcNow-trayDoubleClickAt).TotalMilliseconds>=Forms.SystemInformation.DoubleClickTime) { trayClickTimer.Stop(); trayClickTimer.Start(); } };
      tray.MouseDoubleClick += delegate(object sender, Forms.MouseEventArgs e) { if (e.Button==Forms.MouseButtons.Left) { trayDoubleClickAt=DateTime.UtcNow; HideTrayPanel(); ShowPlayer(); } };
      trayHoverTimer.Interval=TimeSpan.FromMilliseconds(40); trayHoverTimer.Tick += delegate { CheckTrayHover(); }; UpdateButtons();
      StateChanged += delegate { if (WindowState == WindowState.Minimized) HideToTray(); };
      Closing += delegate(object sender, System.ComponentModel.CancelEventArgs e) { if (!exiting) { e.Cancel = true; HideToTray(); } else { wanted = false; CancelPendingQuality(); metadataRequest++; metadataTimer.Stop(); retry.Stop(); catalogueRetry.Stop(); if (updateSchedule != null) updateSchedule.Stop(); player.Close(); if (bridge != null) bridge.Dispose(); if (trayPanel != null) trayPanel.Close(); if (trayWheel != null) trayWheel.Dispose(); tray.Visible = false; tray.Dispose(); trayMenu.Dispose(); } };
      var startupGrid = new Grid { Background=TrayBrush("#D8CAAD") }; web.Visibility=Visibility.Hidden; startupGrid.Children.Add(web); startupMessage.Inlines.Add(new System.Windows.Documents.Run("NET FM") { FontWeight=FontWeights.Bold }); startupMessage.Inlines.Add(new System.Windows.Documents.LineBreak()); startupMessage.Inlines.Add(new System.Windows.Documents.Run("Подготовка плеера")); startupContent.Children.Add(startupMessage); for(int i=0;i<3;i++) { var dot=new System.Windows.Shapes.Ellipse { Width=8, Height=8, Margin=new Thickness(4,0,4,0), Fill=TrayBrush("#16884B"), Opacity=.25 }; var pulse=new DoubleAnimation(.25,1,TimeSpan.FromMilliseconds(420)) { AutoReverse=true, RepeatBehavior=RepeatBehavior.Forever, BeginTime=TimeSpan.FromMilliseconds(i*140) }; dot.BeginAnimation(UIElement.OpacityProperty,pulse); startupIndicator.Children.Add(dot); } startupContent.Children.Add(startupIndicator); startupGrid.Children.Add(startupContent); startupGrid.Children.Add(startupClose); startupClose.Click += delegate { exiting=true; Close(); }; Content = startupGrid; Width = 1020; Height = 500; MinWidth = 0; MinHeight = 0;
      WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize;
      WindowChrome.SetWindowChrome(this,new WindowChrome { CaptionHeight=0, ResizeBorderThickness=new Thickness(0), CornerRadius=new CornerRadius(0), GlassFrameThickness=new Thickness(0) });
      if (Array.IndexOf(Environment.GetCommandLineArgs(), "--verify-window") >= 0) { LocationChanged += delegate { LogWindowPosition(); }; Loaded += delegate { LogWindowPosition(); }; }
      if (Array.IndexOf(Environment.GetCommandLineArgs(), "--verify-clock") >= 0) { var probe = new DispatcherTimer(); probe.Interval = TimeSpan.FromSeconds(1); probe.Tick += delegate { try { if (wanted) File.AppendAllText(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"playback-clock.log"),DateTimeOffset.Now.ToString("o")+" position="+player.Position.TotalSeconds.ToString(System.Globalization.CultureInfo.InvariantCulture)+" buffering="+player.BufferingProgress.ToString(System.Globalization.CultureInfo.InvariantCulture)+" volume="+player.Volume.ToString(System.Globalization.CultureInfo.InvariantCulture)+Environment.NewLine); } catch {} }; probe.Start(); }
      var markerTimer=new DispatcherTimer(); markerTimer.Interval=TimeSpan.FromMilliseconds(50); markerTimer.Tick += delegate { while(experimentalMarkers.Count>0 && audioPlaying && player.Position.TotalSeconds>=experimentalMarkers.Peek().Position) { var mark=experimentalMarkers.Dequeue(); TraceAttempt(attemptId,"icy-reached-"+mark.Position.ToString("F3",System.Globalization.CultureInfo.InvariantCulture)); PublishIcy(mark); } if (audioPlaying && audibleTitle != null && currentTrack != null) PushProgress(); }; markerTimer.Start();
      Loaded += async delegate { if (startupStarted) return; startupStarted=true; SetCompact(isCompact); var catalogueTask=LoadCatalogue(); try { await InitializeWeb(); CheckUpdates(false); updateSchedule = new UpdateSchedule(TimeSpan.FromHours(3), () => CheckUpdates(false)); updateSchedule.Start(); await catalogueTask; if(Array.IndexOf(Environment.GetCommandLineArgs(),"--resume-update")>=0 && !wanted && stations.SelectedItem!=null)Toggle(); PushState(); } catch { ShowStartupError(); } };
    }
    async void CheckUpdates(bool manual) {
      if (updateDownloading) return;
      if (manual) updateManualRequested=true;
      if (updateChecking) { if (manual) PublishUpdate(new UpdateResult { State="checking" }); return; }
      updateChecking=true; if (manual) PublishUpdate(new UpdateResult { State="checking" });
      var result=await Task.Run(() => UpdateChecker.Check()); bool requested=updateManualRequested; updateManualRequested=false; updateChecking=false;
      if (exiting || updateDownloading) return;
      updateResult=(result.State=="available" || requested) ? result : new UpdateResult { State="idle" };
      PublishUpdate(updateResult);
    }
    void PublishUpdate(UpdateResult result) {
      if (!webReady || web.CoreWebView2==null || exiting) return;
      web.CoreWebView2.PostWebMessageAsJson(messageSerializer.Serialize(new { kind="update", state=result.State, version=result.Version, urlAvailable=UpdateChecker.IsReleaseUrl(result.Url) }));
    }
    async void InstallUpdate() {
      if(updateDownloading || updateResult.State!="available" || !UpdateChecker.IsReleaseUrl(updateResult.Url))return;
      var selected=updateResult;updateDownloading=true;PublishUpdate(new UpdateResult { State="downloading", Version=selected.Version });
      string installer=null, runnerCopy=null;
      try {
        int last=-1;
        installer=await Task.Run(()=>UpdateDownload.Download(selected,percent=>{ if(percent==last)return;last=percent;Dispatcher.BeginInvoke(new Action(()=>{if(!exiting&&updateDownloading&&webReady&&web.CoreWebView2!=null)web.CoreWebView2.PostWebMessageAsJson(messageSerializer.Serialize(new { kind="update",state="downloading",progress=percent }));})); }));
        if(exiting){try{File.Delete(installer);}catch{}return;}
        string basePath=AppDomain.CurrentDomain.BaseDirectory, runner=System.IO.Path.Combine(basePath,"UpdateRunner.exe"), player=System.IO.Path.Combine(basePath,"NET-FM.exe");
        if(!File.Exists(runner)||!File.Exists(player))throw new InvalidOperationException("Не найден компонент обновления.");
        runnerCopy=System.IO.Path.Combine(System.IO.Path.GetTempPath(),"NET-FM-updater-"+Guid.NewGuid().ToString("N")+".exe");File.Copy(runner,runnerCopy,false);
        PublishUpdate(new UpdateResult { State="installing",Version=selected.Version });
        var start=new System.Diagnostics.ProcessStartInfo { FileName=runnerCopy, Arguments="\""+installer+"\" \""+player+"\" "+(wanted?"play":"pause"), UseShellExecute=false, CreateNoWindow=true, WindowStyle=System.Diagnostics.ProcessWindowStyle.Hidden };
        using(var helper=System.Diagnostics.Process.Start(start)) {
          if(helper==null)throw new InvalidOperationException("Не удалось запустить обновление.");
          await Task.Run(()=>helper.WaitForExit());
          if(!exiting)PublishUpdate(new UpdateResult { State="error" });
        }
      } catch {
        try{if(installer!=null&&File.Exists(installer))File.Delete(installer);}catch{}
        try{if(runnerCopy!=null&&File.Exists(runnerCopy))File.Delete(runnerCopy);}catch{}
        if(!exiting)PublishUpdate(new UpdateResult { State="error" });
      } finally { updateDownloading=false; }
    }
    void LogWindowPosition() { try { File.AppendAllText(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"window-geometry.log"),DateTimeOffset.Now.ToString("o")+" left="+Left.ToString(System.Globalization.CultureInfo.InvariantCulture)+" top="+Top.ToString(System.Globalization.CultureInfo.InvariantCulture)+Environment.NewLine); } catch {} }
    void SetStatus(string value) { status.Text = value; PushState(); }
    void UpdateButtons() { play.Content = wanted ? "❚❚ Пауза" : "▶ Слушать"; trayPlay.Text = wanted ? "Пауза" : "Слушать"; UpdateTrayPanel(); PushState(); }
    void HideToTray() { ShowInTaskbar = false; Hide(); }
    void HideTrayPanel() { trayHoverDelay.Stop(); trayClickTimer.Stop(); trayHoverTimer.Stop(); if (trayPanel!=null && trayPanel.IsVisible) trayPanel.Hide(); }
    void ShowPlayer() { HideTrayPanel(); WindowRestore.Show(this,true); }
    public void ActivateFromShortcut() { ShowPlayer(); }
    public void ExitForUpdate() { exiting=true; Close(); }
    static SolidColorBrush TrayBrush(string color) { return (SolidColorBrush)new BrushConverter().ConvertFromString(color); }
    static Button TrayButton(string label, string name, string background, double width) {
      var border = new FrameworkElementFactory(typeof(Border)); border.SetValue(Border.CornerRadiusProperty, new CornerRadius(10)); border.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding("Background") { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent) });
      var content = new FrameworkElementFactory(typeof(ContentPresenter)); content.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center); content.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center); border.AppendChild(content);
      var button = new Button { Content=label, Width=width, Height=32, Margin=new Thickness(0,0,5,0), Background=TrayBrush(background), Foreground=Brushes.White, FontSize=15, FontWeight=FontWeights.Bold, Cursor=System.Windows.Input.Cursors.Hand, Template=new ControlTemplate(typeof(Button)) { VisualTree=border } };
      System.Windows.Automation.AutomationProperties.SetName(button,name); button.ToolTip=name; return button;
    }
    void CreateTrayPanel() {
      trayPanel = new Window { Title="NET FM — управление", Width=300, Height=68, WindowStyle=WindowStyle.None, ResizeMode=ResizeMode.NoResize, ShowInTaskbar=false, ShowActivated=false, Topmost=true, Background=Brushes.Transparent, AllowsTransparency=true };
      var frame=new Border { Background=TrayBrush("#D8CAAD"), CornerRadius=new CornerRadius(10), BorderBrush=TrayBrush("#AA9A7E"), BorderThickness=new Thickness(1), Padding=new Thickness(7,5,7,5) }; trayPanel.Content=frame;
      var body=new DockPanel { LastChildFill=true }; frame.Child=body;
      var titleRow=new Grid { Margin=new Thickness(3,0,3,7) }; titleRow.ColumnDefinitions.Add(new ColumnDefinition { Width=GridLength.Auto, MaxWidth=92 }); titleRow.ColumnDefinitions.Add(new ColumnDefinition { Width=new GridLength(1,GridUnitType.Star) }); DockPanel.SetDock(titleRow,Dock.Top); body.Children.Add(titleRow);
      trayPanelStation=new TextBlock { FontSize=12, FontWeight=FontWeights.SemiBold, Foreground=TrayBrush("#322A20"), TextTrimming=TextTrimming.CharacterEllipsis, Margin=new Thickness(0,0,10,0) }; titleRow.Children.Add(trayPanelStation);
      trayTrackTransform=new TranslateTransform(); trayTrackViewport=new Border { ClipToBounds=true }; Grid.SetColumn(trayTrackViewport,1); titleRow.Children.Add(trayTrackViewport);
      trayPanelTrack=new TextBlock { FontSize=12, FontWeight=FontWeights.Medium, Foreground=TrayBrush("#3D3428"), TextWrapping=TextWrapping.NoWrap, HorizontalAlignment=HorizontalAlignment.Left, RenderTransform=trayTrackTransform }; trayTrackViewport.Child=trayPanelTrack;
      trayTrackViewport.SizeChanged += delegate { UpdateTrayMarquee(); };
      var controls=new DockPanel { LastChildFill=true }; body.Children.Add(controls);
      trayPanelPlay=TrayButton("▶","Воспроизвести","#16884B",34); trayPanelPlay.Height=34;
      DockPanel.SetDock(trayPanelPlay,Dock.Left); controls.Children.Add(trayPanelPlay);
      trayPanelPlay.Click += delegate { trayHoverSeen=DateTime.UtcNow; Toggle(); };
      trayVolumeTrack=new Grid { VerticalAlignment=VerticalAlignment.Center, Height=22 }; controls.Children.Add(trayVolumeTrack);
      var rail=new Border { Background=TrayBrush("#BEAD8E"), CornerRadius=new CornerRadius(4), Height=6, Margin=new Thickness(8,0,8,0), VerticalAlignment=VerticalAlignment.Center }; trayVolumeTrack.Children.Add(rail);
      trayVolumeFill=new Border { Background=TrayBrush("#16884B"), CornerRadius=new CornerRadius(4), Height=6, Margin=new Thickness(8,0,0,0), HorizontalAlignment=HorizontalAlignment.Left, VerticalAlignment=VerticalAlignment.Center, IsHitTestVisible=false }; trayVolumeTrack.Children.Add(trayVolumeFill);
      trayPanelVolume=new Slider { Minimum=0, Maximum=1, IsMoveToPointEnabled=true, VerticalAlignment=VerticalAlignment.Center, Height=22, ToolTip="Громкость" };
      trayPanelVolume.Template=(ControlTemplate)System.Windows.Markup.XamlReader.Parse(@"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='{x:Type Slider}'><Track Name='PART_Track' VerticalAlignment='Center'><Track.DecreaseRepeatButton><RepeatButton Command='{x:Static Slider.DecreaseLarge}' Opacity='0'/></Track.DecreaseRepeatButton><Track.Thumb><Thumb Width='16' Height='16'><Thumb.Template><ControlTemplate TargetType='{x:Type Thumb}'><Ellipse Fill='#16884B' Stroke='#F8E9C9' StrokeThickness='2'/></ControlTemplate></Thumb.Template></Thumb></Track.Thumb><Track.IncreaseRepeatButton><RepeatButton Command='{x:Static Slider.IncreaseLarge}' Opacity='0'/></Track.IncreaseRepeatButton></Track></ControlTemplate>");
      System.Windows.Automation.AutomationProperties.SetName(trayPanelVolume,"Громкость"); trayVolumeTrack.Children.Add(trayPanelVolume);
      trayVolumeTrack.PreviewMouseWheel += delegate(object sender, System.Windows.Input.MouseWheelEventArgs e) { AdjustVolume(e.Delta / 120.0); e.Handled=true; };
      trayVolumeTrack.SizeChanged += delegate { UpdateTrayVolumeFill(); };
      trayPanelVolume.ValueChanged += delegate { UpdateTrayVolumeFill(); if (!updatingTrayPanel) { trayHoverSeen=DateTime.UtcNow; volume.SetLevel(trayPanelVolume.Value); TraceAttempt(attemptId,"tray-volume-change"); PushState(); } };
    }
    void UpdateTrayPanel() {
      if (trayPanel == null) return; updatingTrayPanel=true;
      var selected=stations.SelectedItem as Station; trayPanelStation.Text=selected==null ? "NET FM" : selected.Name;
      string title=(trackTitle.Text ?? "").Trim(), performer=(artist.Text ?? "").Trim(); string metadata=String.IsNullOrEmpty(performer)?title:title+" — "+performer;
      if (trayPanelTrack.Text!=metadata) { trayPanelTrack.Text=metadata; UpdateTrayMarquee(); }
      trayPanelPlay.IsEnabled=selected!=null; trayPanelPlay.Opacity=trayPanelPlay.IsEnabled?1:.45; trayPanelPlay.Content=wanted?"■":"▶";
      string label=wanted?"Остановить":"Воспроизвести"; trayPanelPlay.ToolTip=label; System.Windows.Automation.AutomationProperties.SetName(trayPanelPlay,label);
      trayPanelVolume.Value=volume.Level; updatingTrayPanel=false;
    }
    void UpdateTrayMarquee() {
      if (trayPanelTrack==null || trayTrackViewport==null || trayTrackTransform==null) return;
      trayTrackTransform.BeginAnimation(TranslateTransform.XProperty,null); trayTrackTransform.X=0;
      trayPanelTrack.Measure(new Size(Double.PositiveInfinity,Double.PositiveInfinity)); double distance=trayPanelTrack.DesiredSize.Width-trayTrackViewport.ActualWidth;
      if (distance<=1 || trayTrackViewport.ActualWidth<=0 || !SystemParameters.ClientAreaAnimation) return;
      double travel=Math.Max(2,distance/32); var animation=new DoubleAnimationUsingKeyFrames { RepeatBehavior=RepeatBehavior.Forever };
      animation.KeyFrames.Add(new DiscreteDoubleKeyFrame(0,KeyTime.FromTimeSpan(TimeSpan.Zero)));
      animation.KeyFrames.Add(new DiscreteDoubleKeyFrame(0,KeyTime.FromTimeSpan(TimeSpan.FromSeconds(1.2))));
      animation.KeyFrames.Add(new LinearDoubleKeyFrame(-distance,KeyTime.FromTimeSpan(TimeSpan.FromSeconds(1.2+travel))));
      animation.KeyFrames.Add(new DiscreteDoubleKeyFrame(-distance,KeyTime.FromTimeSpan(TimeSpan.FromSeconds(2.4+travel))));
      animation.KeyFrames.Add(new LinearDoubleKeyFrame(0,KeyTime.FromTimeSpan(TimeSpan.FromSeconds(2.7+travel))));
      trayTrackTransform.BeginAnimation(TranslateTransform.XProperty,animation);
    }
    void UpdateTrayVolumeFill() { if (trayVolumeFill!=null && trayVolumeTrack!=null && trayPanelVolume!=null) trayVolumeFill.Width=Math.Max(0,trayVolumeTrack.ActualWidth-16)*trayPanelVolume.Value; }
    void ShowTrayPanel() {
      if (!trayMiniPlayer.Checked || trayMenuOpen || trayMenu.Visible) return;
      if (trayPanel==null) CreateTrayPanel(); if (trayPanel.IsVisible) return; UpdateTrayPanel();
      var cursor=Forms.Cursor.Position; var screen=Forms.Screen.FromPoint(cursor).WorkingArea; var source=PresentationSource.FromVisual(this); var matrix=source!=null && source.CompositionTarget!=null ? source.CompositionTarget.TransformFromDevice : System.Windows.Media.Matrix.Identity;
      var point=matrix.Transform(new System.Windows.Point(cursor.X,cursor.Y)); var topLeft=matrix.Transform(new System.Windows.Point(screen.Left,screen.Top)); var bottomRight=matrix.Transform(new System.Windows.Point(screen.Right,screen.Bottom));
      trayHoverPoint=cursor; trayLastMouse=cursor; trayHoverSeen=DateTime.UtcNow;
      trayPanel.Left=Math.Max(topLeft.X,Math.Min(point.X-trayPanel.Width/2,bottomRight.X-trayPanel.Width)); trayPanel.Top=Math.Max(topLeft.Y,Math.Min(point.Y-trayPanel.Height-28,bottomRight.Y-trayPanel.Height)); trayPanel.Show();
      trayHoverTimer.Start();
    }
    void CheckTrayHover() {
      if (trayPanel==null || !trayPanel.IsVisible) { trayHoverTimer.Stop(); return; }
      var cursor=Forms.Cursor.Position; var corner=trayPanel.PointToScreen(new System.Windows.Point(0,0)); var opposite=trayPanel.PointToScreen(new System.Windows.Point(trayPanel.ActualWidth,trayPanel.ActualHeight));
      bool inPanel=cursor.X>=corner.X && cursor.X<=opposite.X && cursor.Y>=corner.Y && cursor.Y<=opposite.Y;
      bool nearIcon=Math.Abs(cursor.X-trayHoverPoint.X)<16 && Math.Abs(cursor.Y-trayHoverPoint.Y)<16;
      bool pressed=(GetAsyncKeyState(1) & 0x8000)!=0 || (GetAsyncKeyState(2) & 0x8000)!=0;
      if ((inPanel || nearIcon) && (cursor!=trayLastMouse || pressed)) trayHoverSeen=DateTime.UtcNow;
      trayLastMouse=cursor;
      if (TrayHoverPolicy.ShouldHide(inPanel,pressed,(DateTime.UtcNow-trayHoverSeen).TotalSeconds)) { trayPanel.Hide(); trayHoverTimer.Stop(); }
    }

    void RefreshTrayMenu() {
      var current = stations.SelectedItem as Station;
      trayNow.Text = current == null ? "NET FM" : current.Name;
      trayPlay.Enabled = current != null; trayPlay.Text = wanted ? "Пауза" : "Слушать";
      trayStations.DropDownItems.Clear();
      foreach (Station station in stations.Items) { var item = new Forms.ToolStripMenuItem(station.Name) { Checked = station == current }; item.Click += delegate { stations.SelectedItem = station; }; trayStations.DropDownItems.Add(item); }
      trayStations.Enabled = trayStations.DropDownItems.Count > 0;
      trayQuality.DropDownItems.Clear();
      if (current != null) foreach (StreamChoice choice in current.Streams) { var item = new Forms.ToolStripMenuItem(choice.Label) { Checked = choice.Url == streamUrl }; item.Click += delegate { SelectQuality(choice.Url); }; trayQuality.DropDownItems.Add(item); }
      trayQuality.Enabled = trayQuality.DropDownItems.Count > 0;
      updatingTrayVolume = true; trayVolume.Value = (int)Math.Round(volume.Level * 100); updatingTrayVolume = false;
      trayMute.Text = volume.Muted ? "Включить звук" : "Выключить звук";
    }
    void SetCompact(bool value) { isCompact = value; double targetWidth = value ? 430 : 1020, targetHeight = value ? 800 : 500; var area = SystemParameters.WorkArea; double scale = Math.Min(1.0, Math.Min(area.Width / 1020.0, area.Height / 800.0)); if (Array.IndexOf(Environment.GetCommandLineArgs(), "--verify-small") >= 0) scale=Math.Min(scale,.65); Width = targetWidth * scale; Height = targetHeight * scale; web.ZoomFactor = scale; compact.Content = value ? "Горизонтально" : "Вертикально"; PushState(); }
    void AdjustVolume(double steps) { if (Double.IsNaN(steps) || Double.IsInfinity(steps) || steps==0) return; volume.SetLevel(volume.Level + steps * .05); trayHoverSeen=DateTime.UtcNow; PushState(); }
    void Toggle() { if (wanted) { wanted = false; CancelPendingQuality(); audioPlaying = false; attemptId++; experimentalMarkers.Clear(); retry.Stop(); volume.Detach(); player.Close(); if (bridge != null) { bridge.Dispose(); bridge = null; } SetStatus("Пауза"); } else if (stations.SelectedItem != null) { wanted = true; attempts = 0; StartStream(); } UpdateButtons(); }
    void TraceAttempt(int id,string phase) { if(Array.IndexOf(Environment.GetCommandLineArgs(), "--verify-clock") < 0 || id!=attemptId || attemptWatch==null)return; try { File.AppendAllText(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"icy-playback-test.log"),DateTimeOffset.Now.ToString("o")+" attempt="+id+" "+phase+" ms="+attemptWatch.ElapsedMilliseconds+" position="+player.Position.TotalSeconds.ToString("F3",System.Globalization.CultureInfo.InvariantCulture)+" desired="+volume.Level.ToString("F2",System.Globalization.CultureInfo.InvariantCulture)+" muted="+volume.Muted+" effective="+volume.Effective.ToString("F2",System.Globalization.CultureInfo.InvariantCulture)+" player="+player.Volume.ToString("F2",System.Globalization.CultureInfo.InvariantCulture)+Environment.NewLine); } catch {} }
    void BindPlayer(MediaPlayer target) {
      target.MediaOpened += delegate(object sender,EventArgs e) { if (!Object.ReferenceEquals(target,player) || !wanted) return; volume.Attach(value => target.Volume=value); target.Play(); var played=stations.SelectedItem as Station; if (played!=null) stationPreference.Save(played.Id); TraceAttempt(attemptId,"media-opened"); audioPlaying=true; attempts=0; SetStatus("В эфире"); };
      target.MediaFailed += delegate(object sender,FastMediaFailureEventArgs e) { if(!Object.ReferenceEquals(target,player)) return; audioPlaying=false; ScheduleRetry(e.ErrorException.Message); };
      target.MediaEnded += delegate { if(!Object.ReferenceEquals(target,player)) return; audioPlaying=false; ScheduleRetry(); };
    }
    void StartStream() { var s = stations.SelectedItem as Station; if (!wanted || s == null) return; CancelPendingQuality(); activeStreamUrl = streamUrl ?? s.Url; audioPlaying = false; retry.Stop(); volume.Detach(); player.Close(); if (bridge != null) bridge.Dispose(); player=new MediaPlayer(); BindPlayer(player); experimentalMarkers.Clear(); audibleTitle=null; audibleMarker=0; audibleBaseElapsed=0; int thisAttempt=++attemptId; attemptWatch=System.Diagnostics.Stopwatch.StartNew(); TraceAttempt(thisAttempt,"start-"+s.Id); SetStatus("Подключение: " + s.Name); try { bridge = new StreamBridge(streamUrl ?? s.Url,phase => Dispatcher.BeginInvoke(new Action(() => TraceAttempt(thisAttempt,phase))), (seconds,title) => Dispatcher.BeginInvoke(new Action(() => { if(thisAttempt!=attemptId)return; TraceAttempt(thisAttempt,"icy-arrived-"+seconds.ToString("F3",System.Globalization.CultureInfo.InvariantCulture)); if(experimentalMarkers.Count<64)experimentalMarkers.Enqueue(new TimedIcy { Position=seconds, Title=title }); }))); player.Open(bridge.Address); } catch (Exception ex) { TraceAttempt(thisAttempt,"error"); ScheduleRetry(ex.Message); } }
    void CancelPendingQuality() {
      var pending=pendingQuality; pendingQuality=null; if(pending==null)return;
      if(pending.Timeout!=null)pending.Timeout.Stop();
      pending.Player.Close(); if(pending.Bridge!=null)pending.Bridge.Dispose();
    }
    string PreferredStream(Station station) {
      string label=StationPreference.ForQuality().Read();
      var choice=station.Streams.Find(s => s.Label==label);
      return choice == null ? station.Url : choice.Url;
    }
    void SelectQuality(string url) {
      if(String.IsNullOrEmpty(url))return;
      var station=stations.SelectedItem as Station;
      var choice=station == null ? null : station.Streams.Find(s => s.Url==url);
      if(choice != null && choice.Label.EndsWith(" kbps",StringComparison.Ordinal)) StationPreference.ForQuality().Save(choice.Label);
      if(pendingQuality!=null && pendingQuality.Url==url)return;
      CancelPendingQuality(); streamUrl=url;
      if(!wanted) { PushState(); return; }
      if(!audioPlaying) { StartStream(); PushState(); return; }
      if(url==activeStreamUrl) { SetStatus("В эфире"); PushState(); return; }
      var pending=new PendingQuality { Player=new MediaPlayer(), Url=url, Watch=System.Diagnostics.Stopwatch.StartNew() };
      pendingQuality=pending;
      pending.Player.MediaOpened += delegate {
        if(!Object.ReferenceEquals(pendingQuality,pending) || !wanted)return;
        pending.Timeout.Stop(); pendingQuality=null;
        volume.Detach(); player.Close(); if(bridge!=null)bridge.Dispose();
        player=pending.Player; bridge=pending.Bridge; activeStreamUrl=pending.Url;
        pending.Attempt=++attemptId; pending.Committed=true; attemptWatch=pending.Watch;
        experimentalMarkers.Clear(); while(pending.Markers.Count>0)experimentalMarkers.Enqueue(pending.Markers.Dequeue());
        audibleTitle=null; audibleRaw=null; audibleMarker=0; audibleBaseElapsed=0;
        BindPlayer(player); volume.Attach(value => player.Volume=value); player.Play();
        audioPlaying=true; attempts=0; SetStatus("В эфире"); TraceAttempt(attemptId,"quality-committed"); PushState();
      };
      pending.Player.MediaFailed += delegate { FailPendingQuality(pending); };
      pending.Timeout=new DispatcherTimer { Interval=TimeSpan.FromSeconds(20) };
      pending.Timeout.Tick += delegate { FailPendingQuality(pending); };
      try {
        pending.Bridge=new StreamBridge(url, phase => Dispatcher.BeginInvoke(new Action(() => { if(Object.ReferenceEquals(pendingQuality,pending))TraceAttempt(attemptId,"quality-pending-"+phase); })),
          (seconds,title) => Dispatcher.BeginInvoke(new Action(() => {
            var marker=new TimedIcy { Position=seconds, Title=title };
            if(Object.ReferenceEquals(pendingQuality,pending)) { if(pending.Markers.Count<64)pending.Markers.Enqueue(marker); }
            else if(pending.Committed && pending.Attempt==attemptId && Object.ReferenceEquals(player,pending.Player)) { if(experimentalMarkers.Count<64)experimentalMarkers.Enqueue(marker); }
          })));
        pending.Timeout.Start(); pending.Player.Open(pending.Bridge.Address); TraceAttempt(attemptId,"quality-pending-start");
        SetStatus("Переключение качества…"); PushState();
      } catch { FailPendingQuality(pending); }
    }
    void FailPendingQuality(PendingQuality pending) {
      if(!Object.ReferenceEquals(pendingQuality,pending))return;
      CancelPendingQuality(); streamUrl=activeStreamUrl; SetStatus("Не удалось переключить качество"); PushState();
    }
    void ScheduleRetry(string detail = null) { if (!wanted || retry.IsEnabled) return; SetStatus("Ошибка потока. Повторное подключение…" + (detail == null ? "" : " " + detail)); retry.Interval = TimeSpan.FromSeconds(Math.Min(30, 2 * Math.Pow(2, Math.Min(attempts++, 4)))); retry.Start(); }
    static string GetCatalogue() {
      var req = (HttpWebRequest)WebRequest.Create(Endpoint); req.Timeout = 8000; req.ReadWriteTimeout = 8000; req.AllowAutoRedirect = false; req.Accept = "application/json";
      using (var response = (HttpWebResponse)req.GetResponse()) using (var input = response.GetResponseStream()) using (var output = new MemoryStream()) {
        byte[] buffer = new byte[8192]; int n; while ((n = input.Read(buffer,0,buffer.Length)) > 0) { if (output.Length + n > 262144) throw new Exception("Catalogue too large"); output.Write(buffer,0,n); }
        return Encoding.UTF8.GetString(output.ToArray());
      }
    }
    static List<Station> Parse(string json) {
      var serializer = new JavaScriptSerializer(); serializer.MaxJsonLength = 262144;
      var list = serializer.DeserializeObject(json) as object[]; if (list == null || list.Length > 200) throw new Exception("Invalid catalogue");
      var result = new List<Station>(); var ids = new HashSet<string>();
      foreach (var item in list) {
        var root = item as Dictionary<string,object>; if (root == null || !root.ContainsKey("station")) continue;
        var s = root["station"] as Dictionary<string,object>; if (s == null || !s.ContainsKey("shortcode") || !s.ContainsKey("name") || !s.ContainsKey("mounts")) continue;
        string id = s["shortcode"] as string, name = s["name"] as string; if (String.IsNullOrWhiteSpace(id) || !System.Text.RegularExpressions.Regex.IsMatch(id, "^[A-Za-z0-9_-]{1,128}$") || String.IsNullOrWhiteSpace(name) || name.Length > 200 || !ids.Add(id)) continue;
        var mounts = s["mounts"] as object[]; if (mounts == null) continue; string url = null, fallback = null; int count = 0; var choices = new List<StreamChoice>();
        foreach (var m0 in mounts) { if (++count > 50) break; var m = m0 as Dictionary<string,object>; if (m == null || !m.ContainsKey("url") || !m.ContainsKey("format")) continue;
          Uri u; string raw = m["url"] as string, format = (m["format"] as string ?? "").ToLowerInvariant();
          if (!Uri.TryCreate(raw, UriKind.Absolute, out u) || u.Scheme != "https" || u.Host != "stream.net-fm.ru" || !u.IsDefaultPort || u.UserInfo.Length != 0 || format != "mp3") continue;
          if (fallback == null) fallback = raw; if (m.ContainsKey("is_default") && m["is_default"] is bool && (bool)m["is_default"]) url = raw;
          int bitrate = 0; if (m.ContainsKey("bitrate")) Int32.TryParse(Convert.ToString(m["bitrate"]),out bitrate);
          if (!choices.Exists(c => c.Url == raw)) choices.Add(new StreamChoice { Url = raw, Label = bitrate > 0 ? bitrate + " kbps" : "Поток " + (choices.Count+1) });
        }
        if (url == null) url = fallback; if (url != null) result.Add(new Station { Id=id, Name=name.Trim(), Url=url, Streams=choices });
      }
      if (result.Count == 0 && list.Length != 0) throw new Exception("Invalid catalogue"); return result.OrderBy(s => StationOrder.Rank(s.Id,s.Name)).ToList();
    }
    async Task LoadCatalogue() {
      if (exiting || catalogueLoading) return;
      catalogueRetry.Stop();
      catalogueLoading = true; refresh.IsEnabled = false; string selected = (stations.SelectedItem as Station == null) ? stationPreference.Read() : ((Station)stations.SelectedItem).Id;
      try { var list = await Task.Run(() => Parse(GetCatalogue())); if (exiting) return; if (list.Count == 0) { if (wanted) Toggle(); stations.ItemsSource = list; play.IsEnabled = false; SetStatus("Нет доступных станций"); return; } bool wasWanted = wanted; wanted = false; stations.ItemsSource = list; Station target = list.Find(s => s.Id == selected) ?? list.Find(s => String.Equals(s.Id,"upwaveradio",StringComparison.OrdinalIgnoreCase)) ?? list[0]; stations.SelectedItem = target; wanted = wasWanted; play.IsEnabled = true; if (!wanted) SetStatus("Выберите станцию и нажмите «Слушать»"); }
      catch (Exception ex) { if (!exiting) { SetStatus("Каталог недоступен: " + ex.Message); if (stations.Items.Count == 0) catalogueRetry.Start(); } }
      finally { catalogueLoading = false; refresh.IsEnabled = true; PushState(); }
    }
    static byte[] FetchLimited(string address, int limit) {
      var req = (HttpWebRequest)WebRequest.Create(address); req.Timeout = 8000; req.ReadWriteTimeout = 8000; req.AllowAutoRedirect = false;
      using (var response = (HttpWebResponse)req.GetResponse()) using (var input = response.GetResponseStream()) using (var output = new MemoryStream()) {
        byte[] buffer = new byte[8192]; int n; while ((n = input.Read(buffer,0,buffer.Length)) > 0) { if (output.Length + n > limit) throw new Exception("Ответ слишком велик"); output.Write(buffer,0,n); } return output.ToArray();
      }
    }
    static string StationArtUrl(string id) {
      string address = "https://stream.net-fm.ru/api/station/" + Uri.EscapeDataString(id) + "/art/00000000000000000000000000000000";
      var request = (HttpWebRequest)WebRequest.Create(address); request.Timeout = 8000; request.AllowAutoRedirect = false;
      using (var response = (HttpWebResponse)request.GetResponse()) {
        string location = response.Headers["Location"]; if ((int)response.StatusCode < 300 || (int)response.StatusCode >= 400 || String.IsNullOrEmpty(location)) return "";
        var uri = new Uri(new Uri(address),location); string expected = "/static/uploads/" + id + "/";
        if (uri.Scheme != "https" || uri.Host != "stream.net-fm.ru" || !uri.IsDefaultPort || uri.UserInfo.Length != 0 || !uri.AbsolutePath.StartsWith(expected,StringComparison.Ordinal)) return "";
        return uri.AbsoluteUri;
      }
    }
    async void RefreshStationArt() {
      var s = stations.SelectedItem as Station; if (s == null) return; var id=s.Id; int request=++stationArtRequest;
      try { string url = await Task.Run(() => StationArtUrl(id)); var current=stations.SelectedItem as Station; if (!exiting && request==stationArtRequest && current!=null && current.Id==id) { stationArt=url; PushState(); } } catch { }
    }
    static TrackInfo FetchTrack(string id) {
      string json = Encoding.UTF8.GetString(FetchLimited(Endpoint + "/" + Uri.EscapeDataString(id), 262144));
      var serializer = new JavaScriptSerializer(); serializer.MaxJsonLength = 262144;
      var data = serializer.DeserializeObject(json) as Dictionary<string,object>; var np = data["now_playing"] as Dictionary<string,object>; var song = np["song"] as Dictionary<string,object>;
      double duration=0, elapsed=0; if (np.ContainsKey("duration")) Double.TryParse(Convert.ToString(np["duration"],System.Globalization.CultureInfo.InvariantCulture),System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out duration); if (np.ContainsKey("elapsed")) Double.TryParse(Convert.ToString(np["elapsed"],System.Globalization.CultureInfo.InvariantCulture),System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out elapsed);
      var result = new TrackInfo { Artist = song.ContainsKey("artist") ? song["artist"] as string : "", Title = song.ContainsKey("title") ? song["title"] as string : "", Text = song.ContainsKey("text") ? song["text"] as string : "", Key = np.ContainsKey("sh_id") ? Convert.ToString(np["sh_id"]) : "", Duration = duration, Elapsed = elapsed };
      var listeners = data.ContainsKey("listeners") ? data["listeners"] as Dictionary<string,object> : null; int listenerCount;
      if (listeners != null && listeners.ContainsKey("current") && Int32.TryParse(Convert.ToString(listeners["current"]), out listenerCount) && listenerCount >= 0) result.ListenerCount = listenerCount;
      string art = song.ContainsKey("art") ? song["art"] as string : null; Uri uri;
      if (Uri.TryCreate(art, UriKind.Absolute, out uri) && uri.Scheme == "https" && uri.Host == "stream.net-fm.ru" && uri.IsDefaultPort && uri.UserInfo.Length == 0) result.ArtworkUrl = uri.AbsoluteUri;
      return result;
    }
    static TrackInfo FetchArtwork(string address) {
      var result = new TrackInfo();
        try { byte[] bytes = FetchLimited(address, 2 * 1024 * 1024); string mime = bytes.Length > 3 && bytes[0]==0xFF && bytes[1]==0xD8 ? "image/jpeg" : bytes.Length > 8 && bytes[0]==0x89 && bytes[1]==0x50 && bytes[2]==0x4E && bytes[3]==0x47 ? "image/png" : bytes.Length > 6 && bytes[0]==0x47 && bytes[1]==0x49 && bytes[2]==0x46 ? "image/gif" : null;
          if (mime != null) { using (var stream = new MemoryStream(bytes)) { var bitmap = new BitmapImage(); bitmap.BeginInit(); bitmap.CacheOption = BitmapCacheOption.OnLoad; bitmap.DecodePixelWidth = 256; bitmap.StreamSource = stream; bitmap.EndInit(); bitmap.Freeze(); result.Artwork = bitmap; } using (var sha=System.Security.Cryptography.SHA256.Create()) result.ArtworkHash = Convert.ToBase64String(sha.ComputeHash(bytes)); result.ArtworkData = "data:"+mime+";base64,"+Convert.ToBase64String(bytes); }
        } catch {}
      return result;
    }
    static string NormalizeIcy(string text) { return System.Text.RegularExpressions.Regex.Replace((text??"").Trim(),"\\s+"," ").ToLowerInvariant(); }
    bool ApiMatches(string title) { if (apiTrack==null)return false; string full=String.IsNullOrWhiteSpace(apiTrack.Artist)?apiTrack.Title:(apiTrack.Artist+" - "+apiTrack.Title); string normalized=NormalizeIcy(title); return normalized.Length>0 && (NormalizeIcy(full)==normalized || NormalizeIcy(apiTrack.Text)==normalized); }
    void EstimateInitialPosition() {
      if (!firstTrackTimingUnknown || !ApiMatches(audibleRaw) || apiTrack.Duration<=0 || attemptWatch==null) return;
      double apiNow=apiTrack.Elapsed+Math.Max(0,(DateTimeOffset.UtcNow-apiSampleTime).TotalSeconds);
      double markerBehind=Math.Max(0,attemptWatch.Elapsed.TotalSeconds-audibleMarker);
      audibleBaseElapsed=Math.Max(0,Math.Min(apiTrack.Duration,apiNow-markerBehind));
      firstTrackTimingUnknown=false;
    }
    void PublishIcy(TimedIcy mark) {
      string normalized=NormalizeIcy(mark.Title); if(String.IsNullOrEmpty(normalized)||normalized==audibleTitle)return;
      bool first=audibleTitle==null; audibleTitle=normalized; audibleRaw=mark.Title; audibleMarker=mark.Position; audibleBaseElapsed=0; firstTrackTimingUnknown=first; EstimateInitialPosition();
      TraceAttempt(attemptId,"icy-match-"+ApiMatches(mark.Title)+"-duration-"+(apiTrack==null?0:apiTrack.Duration).ToString(System.Globalization.CultureInfo.InvariantCulture)+"-initial-"+audibleBaseElapsed.ToString("F1",System.Globalization.CultureInfo.InvariantCulture));
      RenderIcy(mark.Title);
      var station=stations.SelectedItem as Station; if(station!=null) RefreshAfterIcy(station.Id,normalized);
    }
    async void RefreshAfterIcy(string stationId,string track) {
      for(int i=0;i<5;i++) {
        if(i>0) await Task.Delay(i*1000);
        var station=stations.SelectedItem as Station;
        if(exiting || !wanted || station==null || station.Id!=stationId || audibleTitle!=track) return;
        if(i>0 && ApiMatches(audibleRaw) && apiTrack.Duration>0 && !String.IsNullOrEmpty(apiTrack.ArtworkUrl)) return;
        RefreshMetadata();
      }
    }
    void RenderIcy(string raw) {
      bool matched=ApiMatches(raw); string[] parts=raw.Split(new string[]{" - "},2,StringSplitOptions.None); string key="icy:"+NormalizeIcy(raw);
      var info=new TrackInfo { Key=key, Artist=matched?apiTrack.Artist:(parts.Length==2?parts[0]:""), Title=matched?apiTrack.Title:(parts.Length==2?parts[1]:raw), ArtworkUrl=matched?apiTrack.ArtworkUrl:null, Duration=matched&&!firstTrackTimingUnknown?apiTrack.Duration:0, Elapsed=matched&&!firstTrackTimingUnknown?Math.Max(0,Math.Min(apiTrack.Duration,audibleBaseElapsed+Math.Max(0,player.Position.TotalSeconds-audibleMarker))):0, ListenerCount=apiTrack==null?null:apiTrack.ListenerCount };
      if(currentTrack!=null && currentTrack.Key==key && currentTrack.ArtworkUrl==info.ArtworkUrl){info.Artwork=currentTrack.Artwork;info.ArtworkData=currentTrack.ArtworkData;info.ArtworkHash=currentTrack.ArtworkHash;}
      currentTrack=info; metadataSample++; trackTitle.Text=String.IsNullOrWhiteSpace(info.Title)?"Нет названия трека":info.Title.Trim(); artist.Text=info.Artist??""; artwork.Source=info.Artwork; PushState();
      var station=stations.SelectedItem as Station; if(station!=null&&!String.IsNullOrEmpty(info.ArtworkUrl)&&info.ArtworkData==null)LoadArtwork(station.Id,key,info.ArtworkUrl);
    }
    async void RefreshMetadata() {
      var station = stations.SelectedItem as Station; if (station == null) return; int request = ++metadataRequest; string id = station.Id;
      try { var info = await Task.Run(() => FetchTrack(id)); var current = stations.SelectedItem as Station; if (request != metadataRequest || current == null || current.Id != id || exiting) return;
        apiTrack=info; apiSampleTime=DateTimeOffset.UtcNow;
        if(wanted && audioPlaying && audibleTitle==null && currentTrack!=null && experimentalMarkers.Count>0) return;
        if(wanted && audibleTitle!=null) { EstimateInitialPosition(); double left=info.Duration-info.Elapsed; metadataTimer.Interval=TimeSpan.FromSeconds(info.Duration>0?Math.Max(2,Math.Min(20,left-1)):20); RenderIcy(audibleRaw); return; }
        if (currentTrack != null && currentTrack.Key == info.Key && currentTrack.ArtworkUrl == info.ArtworkUrl) { info.Artwork=currentTrack.Artwork; info.ArtworkData=currentTrack.ArtworkData; info.ArtworkHash=currentTrack.ArtworkHash; }
        currentTrack = info; metadataSample++; trackTitle.Text = String.IsNullOrWhiteSpace(info.Title) ? "Нет названия трека" : info.Title.Trim(); artist.Text = info.Artist ?? ""; artwork.Source = info.Artwork;
        double remaining = info.Duration - info.Elapsed; metadataTimer.Interval = TimeSpan.FromSeconds(info.Duration > 0 ? Math.Max(2,Math.Min(20,remaining - 1)) : 20); PushState();
        if (!String.IsNullOrEmpty(info.ArtworkUrl) && info.ArtworkData == null) LoadArtwork(id,info.Key,info.ArtworkUrl);
      } catch { if (request == metadataRequest && !exiting && !(wanted && (audibleTitle != null || (audioPlaying && currentTrack != null && experimentalMarkers.Count > 0)))) { currentTrack = null; metadataSample++; trackTitle.Text = "Данные эфира недоступны"; artist.Text = ""; artwork.Source = null; PushState(); } }
    }
    async void LoadArtwork(string id, string key, string url) {
      var loaded = await Task.Run(() => FetchArtwork(url)); var station = stations.SelectedItem as Station;
      if (exiting || station == null || station.Id != id || currentTrack == null || currentTrack.Key != key || currentTrack.ArtworkUrl != url) return;
      currentTrack.Artwork=loaded.Artwork; currentTrack.ArtworkData=loaded.ArtworkData; currentTrack.ArtworkHash=loaded.ArtworkHash; artwork.Source=loaded.Artwork; PushState();
    }
    async Task InitializeWeb() {
      var directory = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"web-vinyl");
      var userData = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"NET-FM","WindowsPlayer","webview2-profile");
      var env = await CoreWebView2Environment.CreateAsync(null,userData); await web.EnsureCoreWebView2Async(env);
      web.CoreWebView2.Settings.AreDevToolsEnabled = false; web.CoreWebView2.Settings.AreDefaultContextMenusEnabled = false; web.CoreWebView2.Settings.IsZoomControlEnabled = false;
      web.CoreWebView2.SetVirtualHostNameToFolderMapping("netfm.local",directory,CoreWebView2HostResourceAccessKind.DenyCors);
      web.CoreWebView2.NavigationStarting += delegate(object sender, CoreWebView2NavigationStartingEventArgs e) { Uri u; if (!Uri.TryCreate(e.Uri,UriKind.Absolute,out u) || u.Scheme != "https" || u.Host != "netfm.local") e.Cancel = true; };
      web.CoreWebView2.NavigationCompleted += delegate(object sender, CoreWebView2NavigationCompletedEventArgs e) { if (!e.IsSuccess && !webReady && !exiting) ShowStartupError(); };
      web.CoreWebView2.NewWindowRequested += delegate(object sender, CoreWebView2NewWindowRequestedEventArgs e) { e.Handled = true; };
      web.CoreWebView2.WebMessageReceived += delegate(object sender, CoreWebView2WebMessageReceivedEventArgs e) { HandleMessage(e.WebMessageAsJson); };
      web.Source = new Uri("https://netfm.local/index.html");
    }
    void HandleMessage(string json) {
      try { var m = messageSerializer.DeserializeObject(json) as Dictionary<string,object>; if (m == null || !m.ContainsKey("action")) return; string action = m["action"] as string;
        if (action == "ready") { webReady = true; var fade = new DoubleAnimation(1,0,TimeSpan.FromMilliseconds(180)); fade.Completed += delegate { if (exiting) return; startupContent.Visibility=Visibility.Collapsed; web.Visibility=Visibility.Visible; web.CoreWebView2.PostWebMessageAsJson("{\"kind\":\"startup-reveal\"}"); }; startupContent.BeginAnimation(UIElement.OpacityProperty,fade); PushState(); PublishUpdate(updateResult); if (pendingTrayAbout) { pendingTrayAbout=false; web.CoreWebView2.PostWebMessageAsJson("{\"kind\":\"show-about\"}"); } }
        else if (action == "layout-metrics" && Array.IndexOf(Environment.GetCommandLineArgs(), "--verify-layout") >= 0 && m.ContainsKey("data")) { File.AppendAllText(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"layout-verification.jsonl"),messageSerializer.Serialize(m["data"])+Environment.NewLine); }
        else if (action == "drag") BeginMoveOrResize(2);
        else if (action == "minimize") WindowState = WindowState.Minimized;
        else if (action == "hide") { exiting=true; Close(); }
        else if (action == "toggle") Toggle();
        else if (action == "compact") SetCompact(!isCompact);
        else if (action == "station" && m.ContainsKey("id")) { string id = m["id"] as string; foreach (Station station in stations.Items) if (station.Id == id) { stations.SelectedItem = station; break; } PushState(); }
        else if (action == "stream" && m.ContainsKey("index")) { var selected = stations.SelectedItem as Station; int index = Convert.ToInt32(m["index"]); if (selected != null && index >= 0 && index < selected.Streams.Count) { SelectQuality(selected.Streams[index].Url); } }
        else if (action == "volume" && m.ContainsKey("value")) { double v = Convert.ToDouble(m["value"],System.Globalization.CultureInfo.InvariantCulture); if (!Double.IsNaN(v) && !Double.IsInfinity(v)) { volume.SetLevel(v); TraceAttempt(attemptId,"volume-change"); PushState(); } }
        else if (action == "volume-step" && m.ContainsKey("value")) { double step = Convert.ToDouble(m["value"],System.Globalization.CultureInfo.InvariantCulture); if (step >= -1 && step <= 1) AdjustVolume(step); }
        else if (action == "mute") { volume.ToggleMute(); TraceAttempt(attemptId,"mute-change"); PushState(); }
        else if (action == "check-update") CheckUpdates(true);
        else if (action == "open-update") InstallUpdate();
        else if (action == "open-notice-url" && m.ContainsKey("url")) { Uri uri; string raw=m["url"] as string; if (Uri.TryCreate(raw,UriKind.Absolute,out uri) && uri.Scheme==Uri.UriSchemeHttps && String.IsNullOrEmpty(uri.UserInfo)) System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo { FileName=uri.AbsoluteUri, UseShellExecute=true }); }
        else if (action == "open-site") { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo { FileName="https://net-fm.ru", UseShellExecute=true }); }
        else if (action == "open-donation") { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo { FileName="https://donate.stream/radiodonate", UseShellExecute=true }); }
        else if (action == "copy-track" && currentTrack != null) { string text = String.Join(" — ",new string[] { currentTrack.Artist ?? "", currentTrack.Title ?? "" }).Trim(' ','—'); if (!String.IsNullOrWhiteSpace(text)) { Clipboard.SetText(text); if (Array.IndexOf(Environment.GetCommandLineArgs(), "--verify-layout") >= 0) File.AppendAllText(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"copy-verification.log"),"readback_matches="+(Clipboard.GetText()==text)+Environment.NewLine); } }
      } catch {}
    }
    void BeginMoveOrResize(int hit) { if ((GetAsyncKeyState(1) & 0x8000)==0) return; ReleaseCapture(); SendMessage(new WindowInteropHelper(this).Handle,0xA1,new IntPtr(hit),IntPtr.Zero); }
    void PushProgress() {
      if (!webReady || web.CoreWebView2 == null || exiting || currentTrack == null) return;
      var station = stations.SelectedItem as Station; if (station == null) return;
      double position=currentTrack.Duration>0?Math.Max(0,Math.Min(currentTrack.Duration,audibleBaseElapsed+Math.Max(0,player.Position.TotalSeconds-audibleMarker))):0;
      string nextKey="";
      if(experimentalMarkers.Count>0) { var next=experimentalMarkers.Peek(); double remaining=next.Position-player.Position.TotalSeconds; string name=NormalizeIcy(next.Title); if(remaining>0 && remaining<=0.9 && name!=audibleTitle)nextKey="icy:"+name; }
      web.CoreWebView2.PostWebMessageAsJson(messageSerializer.Serialize(new { kind="progress",id=station.Id,trackKey=currentTrack.Key,trackElapsed=position,upcomingTrackKey=nextKey }));
    }
    void PushState() {
      UpdateTrayPanel();
      if (!webReady || web.CoreWebView2 == null || exiting) return;
      var current = stations.SelectedItem as Station; var items = new List<object>(); foreach (Station s in stations.Items) items.Add(new { s.Id, s.Name });
      var streams = new List<object>(); if (current != null) for (int i=0;i<current.Streams.Count;i++) streams.Add(new { index=i, label=current.Streams[i].Label, active=current.Streams[i].Url == streamUrl });
      string id = current == null ? "" : current.Id, key = currentTrack == null ? "" : currentTrack.Key;
      double position = currentTrack == null ? 0 : currentTrack.Elapsed;
      bool positionFromPlayer = wanted && audibleTitle != null && currentTrack != null;
      if (positionFromPlayer && currentTrack.Duration > 0) position = Math.Max(0,Math.Min(currentTrack.Duration,audibleBaseElapsed + Math.Max(0,player.Position.TotalSeconds-audibleMarker)));
      string upcomingKey = "";
      if (audioPlaying && audibleTitle != null && experimentalMarkers.Count > 0) { var next=experimentalMarkers.Peek(); double remaining=next.Position-player.Position.TotalSeconds; string nextTitle=NormalizeIcy(next.Title); if (remaining>0 && remaining<=0.9 && nextTitle!=audibleTitle) upcomingKey="icy:"+nextTitle; }
      web.CoreWebView2.PostWebMessageAsJson(messageSerializer.Serialize(new { id = id, station = current == null ? "" : current.Name, stationArt=stationArt, stations = items, streams=streams, title = trackTitle.Text, artist = artist.Text, status = status.Text, playing = wanted, audibleState=audioPlaying, switching=pendingQuality != null, ready = current != null, compact = isCompact, volume = volume.Level, muted = volume.Muted, trackKey = key, upcomingTrackKey=upcomingKey, listeners = currentTrack == null ? null : currentTrack.ListenerCount, trackDuration = currentTrack == null ? 0 : currentTrack.Duration, trackElapsed = position, positionFromPlayer=positionFromPlayer, trackSample = metadataSample, verifyLayout=Array.IndexOf(Environment.GetCommandLineArgs(), "--verify-layout") >= 0 }));
      string stamp = id + ":" + key + ":" + (currentTrack == null ? "" : currentTrack.ArtworkHash ?? "");
      if (stamp != lastArtStamp) { lastArtStamp=stamp; messageSerializer.MaxJsonLength=3*1024*1024; web.CoreWebView2.PostWebMessageAsJson(messageSerializer.Serialize(new { kind="cover", id=id, trackKey=key, data=currentTrack == null ? "" : currentTrack.ArtworkData ?? "" })); }
    }
  }
  static class Program {
    [STAThread] static void Main() {
      ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
      string mutexName="Local\\NetFmWindowsPrototype";
      bool created; using (var mutex = new Mutex(true, mutexName, out created)) {
        if (!created) { if (!InstanceSignals.ActivateExisting()) MessageBox.Show("Не удалось открыть работающий NET FM. Откройте его через значок в трее.", "NET FM"); return; }
        var app = new Application(); app.ShutdownMode = ShutdownMode.OnMainWindowClose; var window = new PlayerWindow();
        using (var signals = new InstanceSignals(delegate { app.Dispatcher.BeginInvoke((Action)window.ActivateFromShortcut); }, delegate { app.Dispatcher.BeginInvoke((Action)window.ExitForUpdate); })) app.Run(window);
      }
    }
  }
}
