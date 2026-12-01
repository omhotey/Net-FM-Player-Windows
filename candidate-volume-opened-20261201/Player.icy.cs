using System;
using System.Collections.Generic;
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
using System.Windows.Threading;
using System.Windows.Shell;
using System.Runtime.InteropServices;
using System.Windows.Interop;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using NetFmExperimental;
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
  sealed class PlayerWindow : Window {
    sealed class TimedIcy { public double Position; public string Title; }
    readonly Queue<TimedIcy> experimentalMarkers = new Queue<TimedIcy>();
    TrackInfo apiTrack; string audibleTitle, audibleRaw; bool firstTrackTimingUnknown; double audibleMarker, audibleBaseElapsed; DateTimeOffset apiSampleTime;
    [DllImport("user32.dll")] static extern bool ReleaseCapture();
    [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr hWnd, int message, IntPtr wParam, IntPtr lParam);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
    const string Endpoint = "https://stream.net-fm.ru/api/nowplaying";
    MediaPlayer player = new MediaPlayer();
    readonly VolumeControl volume = new VolumeControl(.85);
    readonly ComboBox stations = new ComboBox();
    readonly Button play = new Button(), compact = new Button(), refresh = new Button();
    readonly TextBlock status = new TextBlock(), heading = new TextBlock();
    readonly TextBlock trackTitle = new TextBlock(), artist = new TextBlock(), metadataLabel = new TextBlock();
    readonly Image artwork = new Image();
    readonly Forms.NotifyIcon tray = new Forms.NotifyIcon();
    readonly Forms.ToolStripMenuItem trayPlay = new Forms.ToolStripMenuItem();
    readonly DispatcherTimer retry = new DispatcherTimer();
    readonly DispatcherTimer metadataTimer = new DispatcherTimer();
    readonly WebView2 web = new WebView2();
    readonly JavaScriptSerializer messageSerializer = new JavaScriptSerializer();
    bool webReady, audioPlaying; string streamUrl, stationArt = "", lastArtStamp = null; int stationArtRequest;
    int metadataRequest, metadataSample; TrackInfo currentTrack;
    bool wanted, exiting, isCompact; int attempts, attemptId; StreamBridge bridge; System.Diagnostics.Stopwatch attemptWatch;

    public PlayerWindow() {
      Title = "NET FM — Windows (проверочная сборка)"; Width = 510; Height = 535; MinWidth = 340; MinHeight = 390;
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
      stations.SelectionChanged += delegate { var selected = stations.SelectedItem as Station; if (selected != null) { streamUrl = selected.Url; stationArt = ""; currentTrack = null; apiTrack=null; audibleTitle=null; metadataSample++; trackTitle.Text = "Загрузка данных эфира…"; artist.Text = ""; artwork.Source = null; RefreshStationArt(); RefreshMetadata(); if (wanted) { attempts = 0; StartStream(); } PushState(); } };
      BindPlayer(player);
      retry.Tick += delegate { retry.Stop(); if (wanted) StartStream(); };
      metadataTimer.Interval = TimeSpan.FromSeconds(20); metadataTimer.Tick += delegate { RefreshMetadata(); }; metadataTimer.Start();
      var menu = new Forms.ContextMenuStrip();
      menu.Items.Add("Открыть", null, delegate { ShowPlayer(); });
      trayPlay.Click += delegate { Toggle(); }; menu.Items.Add(trayPlay);
      menu.Items.Add("Вертикальная компоновка", null, delegate { SetCompact(true); ShowPlayer(); });
      menu.Items.Add("Горизонтальная компоновка", null, delegate { SetCompact(false); ShowPlayer(); });
      menu.Items.Add("Выход", null, delegate { exiting = true; Close(); });
      var iconPath = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"netfm.ico");
      if (File.Exists(iconPath)) { Icon = BitmapFrame.Create(new Uri(iconPath)); tray.Icon = new System.Drawing.Icon(iconPath); } else tray.Icon = System.Drawing.SystemIcons.Application;
      tray.Text = "NET FM"; tray.ContextMenuStrip = menu; tray.Visible = true;
      tray.DoubleClick += delegate { ShowPlayer(); }; UpdateButtons();
      Closing += delegate(object sender, System.ComponentModel.CancelEventArgs e) { if (!exiting) { e.Cancel = true; Hide(); } else { wanted = false; metadataRequest++; metadataTimer.Stop(); retry.Stop(); player.Close(); if (bridge != null) bridge.Dispose(); tray.Visible = false; tray.Dispose(); } };
      Content = web; Width = 1020; Height = 500; MinWidth = 0; MinHeight = 0;
      WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize;
      WindowChrome.SetWindowChrome(this,new WindowChrome { CaptionHeight=0, ResizeBorderThickness=new Thickness(0), CornerRadius=new CornerRadius(0), GlassFrameThickness=new Thickness(0) });
      if (Array.IndexOf(Environment.GetCommandLineArgs(), "--verify-window") >= 0) { LocationChanged += delegate { LogWindowPosition(); }; Loaded += delegate { LogWindowPosition(); }; }
      if (Array.IndexOf(Environment.GetCommandLineArgs(), "--verify-clock") >= 0) { var probe = new DispatcherTimer(); probe.Interval = TimeSpan.FromSeconds(1); probe.Tick += delegate { try { if (wanted) File.AppendAllText(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"playback-clock.log"),DateTimeOffset.Now.ToString("o")+" position="+player.Position.TotalSeconds.ToString(System.Globalization.CultureInfo.InvariantCulture)+" buffering="+player.BufferingProgress.ToString(System.Globalization.CultureInfo.InvariantCulture)+" volume="+player.Volume.ToString(System.Globalization.CultureInfo.InvariantCulture)+Environment.NewLine); } catch {} }; probe.Start(); }
      var markerTimer=new DispatcherTimer(); markerTimer.Interval=TimeSpan.FromMilliseconds(50); markerTimer.Tick += delegate { while(experimentalMarkers.Count>0 && audioPlaying && player.Position.TotalSeconds>=experimentalMarkers.Peek().Position) { var mark=experimentalMarkers.Dequeue(); TraceAttempt(attemptId,"icy-reached-"+mark.Position.ToString("F3",System.Globalization.CultureInfo.InvariantCulture)); PublishIcy(mark); } if (audioPlaying && audibleTitle != null && currentTrack != null) PushProgress(); }; markerTimer.Start();
      Loaded += async delegate { SetCompact(isCompact); await InitializeWeb(); await LoadCatalogue(); PushState(); };
    }
    void LogWindowPosition() { try { File.AppendAllText(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"window-geometry.log"),DateTimeOffset.Now.ToString("o")+" left="+Left.ToString(System.Globalization.CultureInfo.InvariantCulture)+" top="+Top.ToString(System.Globalization.CultureInfo.InvariantCulture)+Environment.NewLine); } catch {} }
    void SetStatus(string value) { status.Text = value; tray.Text = "NET FM — " + (value.Length > 40 ? value.Substring(0,40) : value); PushState(); }
    void UpdateButtons() { play.Content = wanted ? "❚❚ Пауза" : "▶ Слушать"; trayPlay.Text = wanted ? "Пауза" : "Слушать"; PushState(); }
    void ShowPlayer() { Show(); WindowState = WindowState.Normal; Activate(); }
    void SetCompact(bool value) { isCompact = value; double targetWidth = value ? 430 : 1020, targetHeight = value ? 800 : 500; var area = SystemParameters.WorkArea; double scale = Math.Min(1.0, Math.Min(area.Width / 1020.0, area.Height / 800.0)); if (Array.IndexOf(Environment.GetCommandLineArgs(), "--verify-small") >= 0) scale=Math.Min(scale,.65); Width = targetWidth * scale; Height = targetHeight * scale; web.ZoomFactor = scale; compact.Content = value ? "Горизонтально" : "Вертикально"; PushState(); }
    void Toggle() { if (wanted) { wanted = false; audioPlaying = false; attemptId++; experimentalMarkers.Clear(); retry.Stop(); volume.Detach(); player.Close(); if (bridge != null) { bridge.Dispose(); bridge = null; } SetStatus("Пауза"); } else if (stations.SelectedItem != null) { wanted = true; attempts = 0; StartStream(); } UpdateButtons(); }
    void TraceAttempt(int id,string phase) { if(id!=attemptId || attemptWatch==null)return; try { File.AppendAllText(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"icy-playback-test.log"),DateTimeOffset.Now.ToString("o")+" attempt="+id+" "+phase+" ms="+attemptWatch.ElapsedMilliseconds+" position="+player.Position.TotalSeconds.ToString("F3",System.Globalization.CultureInfo.InvariantCulture)+" desired="+volume.Level.ToString("F2",System.Globalization.CultureInfo.InvariantCulture)+" muted="+volume.Muted+" effective="+volume.Effective.ToString("F2",System.Globalization.CultureInfo.InvariantCulture)+" player="+player.Volume.ToString("F2",System.Globalization.CultureInfo.InvariantCulture)+Environment.NewLine); } catch {} }
    void BindPlayer(MediaPlayer target) {
      target.MediaOpened += delegate(object sender,EventArgs e) { if (!Object.ReferenceEquals(target,player) || !wanted) return; volume.Attach(value => target.Volume=value); target.Play(); TraceAttempt(attemptId,"media-opened"); audioPlaying=true; attempts=0; SetStatus("В эфире"); };
      target.MediaFailed += delegate(object sender,ExceptionEventArgs e) { if(!Object.ReferenceEquals(target,player)) return; audioPlaying=false; ScheduleRetry(e.ErrorException.Message); };
      target.MediaEnded += delegate { if(!Object.ReferenceEquals(target,player)) return; audioPlaying=false; ScheduleRetry(); };
    }
    void StartStream() { var s = stations.SelectedItem as Station; if (!wanted || s == null) return; audioPlaying = false; retry.Stop(); volume.Detach(); player.Close(); if (bridge != null) bridge.Dispose(); player=new MediaPlayer(); BindPlayer(player); experimentalMarkers.Clear(); audibleTitle=null; audibleMarker=0; audibleBaseElapsed=0; int thisAttempt=++attemptId; attemptWatch=System.Diagnostics.Stopwatch.StartNew(); TraceAttempt(thisAttempt,"start-"+s.Id); SetStatus("Подключение: " + s.Name); try { bridge = new StreamBridge(streamUrl ?? s.Url,phase => Dispatcher.BeginInvoke(new Action(() => TraceAttempt(thisAttempt,phase))), (seconds,title) => Dispatcher.BeginInvoke(new Action(() => { if(thisAttempt!=attemptId)return; TraceAttempt(thisAttempt,"icy-arrived-"+seconds.ToString("F3",System.Globalization.CultureInfo.InvariantCulture)); if(experimentalMarkers.Count<64)experimentalMarkers.Enqueue(new TimedIcy { Position=seconds, Title=title }); }))); player.Open(bridge.Address); } catch (Exception ex) { TraceAttempt(thisAttempt,"error"); ScheduleRetry(ex.Message); } }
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
      if (result.Count == 0) throw new Exception("Empty catalogue"); return result;
    }
    async Task LoadCatalogue() {
      refresh.IsEnabled = false; string selected = (stations.SelectedItem as Station == null) ? null : ((Station)stations.SelectedItem).Id;
      try { var list = await Task.Run(() => Parse(GetCatalogue())); bool wasWanted = wanted; wanted = false; stations.ItemsSource = list; Station target = list.Find(s => s.Id == selected) ?? list[0]; stations.SelectedItem = target; wanted = wasWanted; play.IsEnabled = true; if (!wanted) SetStatus("Выберите станцию и нажмите «Слушать»"); }
      catch (Exception ex) { SetStatus("Каталог недоступен: " + ex.Message); }
      finally { refresh.IsEnabled = true; PushState(); }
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
        if(wanted && audibleTitle!=null) { EstimateInitialPosition(); double left=info.Duration-info.Elapsed; metadataTimer.Interval=TimeSpan.FromSeconds(info.Duration>0?Math.Max(2,Math.Min(20,left-1)):20); RenderIcy(audibleRaw); return; }
        if (currentTrack != null && currentTrack.Key == info.Key && currentTrack.ArtworkUrl == info.ArtworkUrl) { info.Artwork=currentTrack.Artwork; info.ArtworkData=currentTrack.ArtworkData; info.ArtworkHash=currentTrack.ArtworkHash; }
        currentTrack = info; metadataSample++; trackTitle.Text = String.IsNullOrWhiteSpace(info.Title) ? "Нет названия трека" : info.Title.Trim(); artist.Text = info.Artist ?? ""; artwork.Source = info.Artwork;
        double remaining = info.Duration - info.Elapsed; metadataTimer.Interval = TimeSpan.FromSeconds(info.Duration > 0 ? Math.Max(2,Math.Min(20,remaining - 1)) : 20); PushState();
        if (!String.IsNullOrEmpty(info.ArtworkUrl) && info.ArtworkData == null) LoadArtwork(id,info.Key,info.ArtworkUrl);
      } catch { if (request == metadataRequest && !exiting && !(wanted && audibleTitle != null)) { currentTrack = null; metadataSample++; trackTitle.Text = "Данные эфира недоступны"; artist.Text = ""; artwork.Source = null; PushState(); } }
    }
    async void LoadArtwork(string id, string key, string url) {
      var loaded = await Task.Run(() => FetchArtwork(url)); var station = stations.SelectedItem as Station;
      if (exiting || station == null || station.Id != id || currentTrack == null || currentTrack.Key != key || currentTrack.ArtworkUrl != url) return;
      currentTrack.Artwork=loaded.Artwork; currentTrack.ArtworkData=loaded.ArtworkData; currentTrack.ArtworkHash=loaded.ArtworkHash; artwork.Source=loaded.Artwork; PushState();
    }
    async Task InitializeWeb() {
      var directory = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"web-vinyl");
      var userData = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"webview2-profile");
      var env = await CoreWebView2Environment.CreateAsync(null,userData); await web.EnsureCoreWebView2Async(env);
      web.CoreWebView2.Settings.AreDevToolsEnabled = false; web.CoreWebView2.Settings.AreDefaultContextMenusEnabled = false; web.CoreWebView2.Settings.IsZoomControlEnabled = false;
      web.CoreWebView2.SetVirtualHostNameToFolderMapping("netfm.local",directory,CoreWebView2HostResourceAccessKind.DenyCors);
      web.CoreWebView2.NavigationStarting += delegate(object sender, CoreWebView2NavigationStartingEventArgs e) { Uri u; if (!Uri.TryCreate(e.Uri,UriKind.Absolute,out u) || u.Scheme != "https" || u.Host != "netfm.local") e.Cancel = true; };
      web.CoreWebView2.NewWindowRequested += delegate(object sender, CoreWebView2NewWindowRequestedEventArgs e) { e.Handled = true; };
      web.CoreWebView2.WebMessageReceived += delegate(object sender, CoreWebView2WebMessageReceivedEventArgs e) { HandleMessage(e.WebMessageAsJson); };
      web.Source = new Uri("https://netfm.local/index.html");
    }
    void HandleMessage(string json) {
      try { var m = messageSerializer.DeserializeObject(json) as Dictionary<string,object>; if (m == null || !m.ContainsKey("action")) return; string action = m["action"] as string;
        if (action == "ready") { webReady = true; PushState(); }
        else if (action == "layout-metrics" && Array.IndexOf(Environment.GetCommandLineArgs(), "--verify-layout") >= 0 && m.ContainsKey("data")) { File.AppendAllText(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"layout-verification.jsonl"),messageSerializer.Serialize(m["data"])+Environment.NewLine); }
        else if (action == "drag") BeginMoveOrResize(2);
        else if (action == "minimize") WindowState = WindowState.Minimized;
        else if (action == "hide") Hide();
        else if (action == "toggle") Toggle();
        else if (action == "compact") SetCompact(!isCompact);
        else if (action == "station" && m.ContainsKey("id")) { string id = m["id"] as string; foreach (Station station in stations.Items) if (station.Id == id) { stations.SelectedItem = station; break; } PushState(); }
        else if (action == "stream" && m.ContainsKey("index")) { var selected = stations.SelectedItem as Station; int index = Convert.ToInt32(m["index"]); if (selected != null && index >= 0 && index < selected.Streams.Count) { streamUrl = selected.Streams[index].Url; if (wanted) StartStream(); PushState(); } }
        else if (action == "volume" && m.ContainsKey("value")) { double v = Convert.ToDouble(m["value"],System.Globalization.CultureInfo.InvariantCulture); if (!Double.IsNaN(v) && !Double.IsInfinity(v)) { volume.SetLevel(v); TraceAttempt(attemptId,"volume-change"); PushState(); } }
        else if (action == "mute") { volume.ToggleMute(); TraceAttempt(attemptId,"mute-change"); PushState(); }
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
      if (!webReady || web.CoreWebView2 == null || exiting) return;
      var current = stations.SelectedItem as Station; var items = new List<object>(); foreach (Station s in stations.Items) items.Add(new { s.Id, s.Name });
      var streams = new List<object>(); if (current != null) for (int i=0;i<current.Streams.Count;i++) streams.Add(new { index=i, label=current.Streams[i].Label, active=current.Streams[i].Url == streamUrl });
      string id = current == null ? "" : current.Id, key = currentTrack == null ? "" : currentTrack.Key;
      double position = currentTrack == null ? 0 : currentTrack.Elapsed;
      bool positionFromPlayer = wanted && audibleTitle != null && currentTrack != null;
      if (positionFromPlayer && currentTrack.Duration > 0) position = Math.Max(0,Math.Min(currentTrack.Duration,audibleBaseElapsed + Math.Max(0,player.Position.TotalSeconds-audibleMarker)));
      string upcomingKey = "";
      if (audioPlaying && audibleTitle != null && experimentalMarkers.Count > 0) { var next=experimentalMarkers.Peek(); double remaining=next.Position-player.Position.TotalSeconds; string nextTitle=NormalizeIcy(next.Title); if (remaining>0 && remaining<=0.9 && nextTitle!=audibleTitle) upcomingKey="icy:"+nextTitle; }
      web.CoreWebView2.PostWebMessageAsJson(messageSerializer.Serialize(new { id = id, station = current == null ? "" : current.Name, stationArt=stationArt, stations = items, streams=streams, title = trackTitle.Text, artist = artist.Text, status = status.Text, playing = wanted, audibleState=audioPlaying, ready = current != null, compact = isCompact, volume = volume.Level, muted = volume.Muted, trackKey = key, upcomingTrackKey=upcomingKey, listeners = currentTrack == null ? null : currentTrack.ListenerCount, trackDuration = currentTrack == null ? 0 : currentTrack.Duration, trackElapsed = position, positionFromPlayer=positionFromPlayer, trackSample = metadataSample, verifyLayout=Array.IndexOf(Environment.GetCommandLineArgs(), "--verify-layout") >= 0 }));
      string stamp = id + ":" + key + ":" + (currentTrack == null ? "" : currentTrack.ArtworkHash ?? "");
      if (stamp != lastArtStamp) { lastArtStamp=stamp; messageSerializer.MaxJsonLength=3*1024*1024; web.CoreWebView2.PostWebMessageAsJson(messageSerializer.Serialize(new { kind="cover", id=id, trackKey=key, data=currentTrack == null ? "" : currentTrack.ArtworkData ?? "" })); }
    }
  }
  static class Program {
    [STAThread] static void Main() {
      ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
      string mutexName=Array.IndexOf(Environment.GetCommandLineArgs(), "--isolated-verification")>=0 ? "Local\\NetFmWindowsVerification2" : "Local\\NetFmWindowsPrototype";
      bool created; using (var mutex = new Mutex(true, mutexName, out created)) {
        if (!created) { MessageBox.Show("NET FM уже запущен. Откройте его через значок в трее.", "NET FM"); return; }
        var app = new Application(); app.ShutdownMode = ShutdownMode.OnMainWindowClose; app.Run(new PlayerWindow());
      }
    }
  }
}
