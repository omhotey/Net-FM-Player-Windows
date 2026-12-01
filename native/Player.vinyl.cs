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
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

namespace NetFm {
  sealed class Station { public string Id { get; set; } public string Name { get; set; } public string Url { get; set; } public override string ToString() { return Name; } }
  sealed class TrackInfo { public string Artist, Title; public BitmapImage Artwork; }
  // Vinyl geometry and colours adapted from NET FM Player 0.3.2, GPL-2.0-or-later.
  sealed class VinylScene : Viewbox {
    readonly RotateTransform rotation = new RotateTransform(0,160,160), armRotation = new RotateTransform(12,270,28);
    readonly Ellipse label = new Ellipse { Width = 150, Height = 150, Fill = new SolidColorBrush(Color.FromRgb(216,202,173)) };
    readonly Canvas disc = new Canvas { Width = 320, Height = 320 };
    public VinylScene() {
      Width = 320; Height = 320; Stretch = Stretch.Uniform;
      var scene = new Canvas { Width = 320, Height = 320 }; Child = scene;
      var platter = new Ellipse { Width = 316, Height = 316, Fill = new SolidColorBrush(Color.FromRgb(216,202,173)) }; Canvas.SetLeft(platter,2); Canvas.SetTop(platter,2); scene.Children.Add(platter);
      disc.RenderTransform = rotation; scene.Children.Add(disc);
      var record = new Ellipse { Width = 300, Height = 300, Stroke = new SolidColorBrush(Color.FromRgb(24,21,18)), StrokeThickness = 4, Fill = new RadialGradientBrush(Color.FromRgb(41,40,37), Color.FromRgb(5,5,5)) }; Canvas.SetLeft(record,10); Canvas.SetTop(record,10); disc.Children.Add(record);
      for (int d = 166; d <= 286; d += 9) { var groove = new Ellipse { Width = d, Height = d, Stroke = new SolidColorBrush(Color.FromArgb(25,255,255,255)), StrokeThickness = 1 }; Canvas.SetLeft(groove,(320-d)/2.0); Canvas.SetTop(groove,(320-d)/2.0); disc.Children.Add(groove); }
      Canvas.SetLeft(label,85); Canvas.SetTop(label,85); disc.Children.Add(label);
      var spindle = new Ellipse { Width = 27, Height = 27, Fill = new RadialGradientBrush(Color.FromRgb(43,39,33),Color.FromRgb(219,199,158)), Stroke = Brushes.Black, StrokeThickness = 1 }; Canvas.SetLeft(spindle,146.5); Canvas.SetTop(spindle,146.5); disc.Children.Add(spindle);
      var reflection = new Ellipse { Width = 300, Height = 300, Fill = new LinearGradientBrush(Color.FromArgb(65,255,253,235),Color.FromArgb(0,255,253,235),45) { Opacity = .45 }, IsHitTestVisible = false }; Canvas.SetLeft(reflection,10); Canvas.SetTop(reflection,10); scene.Children.Add(reflection);
      var arm = new Canvas { Width = 320, Height = 320, RenderTransform = armRotation, IsHitTestVisible = false };
      var shaft = new Line { X1 = 270, Y1 = 28, X2 = 246, Y2 = 208, Stroke = new SolidColorBrush(Color.FromRgb(150,146,136)), StrokeThickness = 6 }; arm.Children.Add(shaft);
      var head = new Rectangle { Width = 18, Height = 31, RadiusX = 3, RadiusY = 3, Fill = new SolidColorBrush(Color.FromRgb(128,123,112)), Stroke = new SolidColorBrush(Color.FromRgb(77,74,67)), StrokeThickness = 1 }; Canvas.SetLeft(head,235); Canvas.SetTop(head,199); head.RenderTransform = new RotateTransform(8,9,0); arm.Children.Add(head);
      for (int i=0; i<5; i++) { var rib = new Line { X1=238, X2=250, Y1=204+i*4, Y2=204+i*4, Stroke = new SolidColorBrush(Color.FromRgb(198,192,178)), StrokeThickness=1 }; arm.Children.Add(rib); }
      var pivot = new Ellipse { Width = 22, Height = 22, Fill = Brushes.Black, Stroke = new SolidColorBrush(Color.FromRgb(120,115,105)), StrokeThickness = 3 }; Canvas.SetLeft(pivot,259); Canvas.SetTop(pivot,17); arm.Children.Add(pivot); scene.Children.Add(arm);
    }
    public void SetStationArt(BitmapImage source) { label.Fill = source == null ? (Brush)new SolidColorBrush(Color.FromRgb(216,202,173)) : new ImageBrush(source) { Stretch = Stretch.UniformToFill }; }
    public void SetPlaying(bool playing) {
      if (playing) { var spin = new DoubleAnimation(0,360,TimeSpan.FromSeconds(4.6)) { RepeatBehavior = RepeatBehavior.Forever }; rotation.BeginAnimation(RotateTransform.AngleProperty,spin); }
      else { rotation.BeginAnimation(RotateTransform.AngleProperty,null); rotation.Angle = 0; }
      armRotation.BeginAnimation(RotateTransform.AngleProperty,new DoubleAnimation(playing ? 0 : 12,TimeSpan.FromMilliseconds(600)));
    }
  }
  sealed class StreamBridge : IDisposable {
    readonly TcpListener listener; readonly string url, token = Guid.NewGuid().ToString("N");
    volatile bool stopped; HttpWebRequest upstream; HttpWebResponse response; TcpClient client;
    public StreamBridge(string source) { url = source; listener = new TcpListener(IPAddress.Loopback, 0); listener.Start(1); Task.Run((Action)Serve); }
    public Uri Address { get { return new Uri("http://127.0.0.1:" + ((IPEndPoint)listener.LocalEndpoint).Port + "/" + token + ".mp3"); } }
    void Serve() {
      try {
        client = listener.AcceptTcpClient(); client.ReceiveTimeout = 5000; var stream = client.GetStream(); var reader = new StreamReader(stream, Encoding.ASCII, false, 1024, true); string line = reader.ReadLine();
        if (line == null || !line.StartsWith("GET /" + token + ".mp3 HTTP/")) return;
        int length = line.Length; while (!String.IsNullOrEmpty(line = reader.ReadLine())) { length += line.Length; if (length > 8192) return; }
        upstream = (HttpWebRequest)WebRequest.Create(url); upstream.AllowAutoRedirect = false; upstream.Timeout = 8000; upstream.ReadWriteTimeout = 15000;
        response = (HttpWebResponse)upstream.GetResponse(); if (response.StatusCode != HttpStatusCode.OK) return;
        byte[] header = Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: audio/mpeg\r\nConnection: close\r\nCache-Control: no-store\r\n\r\n"); stream.Write(header,0,header.Length);
        using (var source = response.GetResponseStream()) { byte[] buffer = new byte[16384]; int n; while (!stopped && (n = source.Read(buffer,0,buffer.Length)) > 0) { stream.Write(buffer,0,n); } }
      } catch {} finally { if (client != null) client.Close(); if (response != null) response.Close(); listener.Stop(); }
    }
    public void Dispose() { stopped = true; if (upstream != null) upstream.Abort(); if (response != null) response.Close(); if (client != null) client.Close(); listener.Stop(); }
  }
  sealed class PlayerWindow : Window {
    const string Endpoint = "https://stream.net-fm.ru/api/nowplaying";
    readonly MediaPlayer player = new MediaPlayer();
    readonly ComboBox stations = new ComboBox();
    readonly Button play = new Button(), compact = new Button(), refresh = new Button();
    readonly TextBlock status = new TextBlock(), heading = new TextBlock();
    readonly TextBlock trackTitle = new TextBlock(), artist = new TextBlock(), metadataLabel = new TextBlock();
    readonly Image artwork = new Image();
    readonly VinylScene vinyl = new VinylScene();
    readonly Forms.NotifyIcon tray = new Forms.NotifyIcon();
    readonly Forms.ToolStripMenuItem trayPlay = new Forms.ToolStripMenuItem();
    readonly DispatcherTimer retry = new DispatcherTimer();
    readonly DispatcherTimer metadataTimer = new DispatcherTimer();
    int metadataRequest, stationArtRequest;
    bool wanted, exiting, isCompact; int attempts; StreamBridge bridge;

    public PlayerWindow() {
      Title = "NET FM — Vinyl (проверочная сборка)"; Width = 800; Height = 510; MinWidth = 425; MinHeight = 350;
      WindowStartupLocation = WindowStartupLocation.CenterScreen; Background = new LinearGradientBrush(Color.FromRgb(234,223,201),Color.FromRgb(200,184,152),135); Foreground = new SolidColorBrush(Color.FromRgb(41,33,24));
      var panel = new StackPanel { Margin = new Thickness(24) }; Content = panel;
      heading.Text = "NET FM"; heading.FontSize = 19; heading.FontWeight = FontWeights.Bold; heading.Foreground = Foreground; panel.Children.Add(heading);
      var caption = new TextBlock { Text = "СТАНЦИЯ", Margin = new Thickness(0,10,0,6), FontWeight = FontWeights.Bold, FontSize = 11 }; panel.Children.Add(caption);
      stations.MinHeight = 32; stations.DisplayMemberPath = "Name"; stations.Foreground = Brushes.Black; stations.Background = Brushes.White;
      var stationStyle = new Style(typeof(ComboBoxItem));
      stationStyle.Setters.Add(new Setter(Control.ForegroundProperty, Brushes.Black));
      stationStyle.Setters.Add(new Setter(Control.BackgroundProperty, Brushes.White));
      stations.ItemContainerStyle = stationStyle; panel.Children.Add(stations);
      var info = new DockPanel { Margin = new Thickness(0,16,0,0), LastChildFill = true }; panel.Children.Add(info);
      vinyl.Margin = new Thickness(0,0,20,0); DockPanel.SetDock(vinyl,Dock.Left); info.Children.Add(vinyl);
      var words = new StackPanel(); info.Children.Add(words);
      metadataLabel.Text = "СЕЙЧАС ИГРАЕТ · ДАННЫЕ СТАНЦИИ"; metadataLabel.Foreground = new SolidColorBrush(Color.FromRgb(107,94,74)); metadataLabel.FontSize = 10; words.Children.Add(metadataLabel);
      trackTitle.Text = "Загрузка данных эфира…"; trackTitle.FontSize = 24; trackTitle.FontWeight = FontWeights.Bold; trackTitle.TextWrapping = TextWrapping.Wrap; trackTitle.MaxHeight = 80; trackTitle.TextTrimming = TextTrimming.CharacterEllipsis; trackTitle.Margin = new Thickness(0,8,0,0); words.Children.Add(trackTitle);
      artist.TextWrapping = TextWrapping.Wrap; artist.MaxHeight = 42; artist.TextTrimming = TextTrimming.CharacterEllipsis; artist.Margin = new Thickness(0,5,0,0); words.Children.Add(artist);
      var buttons = new WrapPanel { Margin = new Thickness(0,18,0,0) }; words.Children.Add(buttons);
      play.Content = "▶ Слушать"; play.Padding = new Thickness(12,7,12,7); play.IsEnabled = false; buttons.Children.Add(play);
      compact.Content = "Компактно"; compact.Margin = new Thickness(8,0,0,0); compact.Padding = new Thickness(10,7,10,7); buttons.Children.Add(compact);
      refresh.Content = "Обновить"; refresh.Margin = new Thickness(8,0,0,0); refresh.Padding = new Thickness(10,7,10,7); buttons.Children.Add(refresh);
      status.Margin = new Thickness(0,18,0,0); status.TextWrapping = TextWrapping.Wrap; status.Text = "Загрузка каталога…"; words.Children.Add(status);
      play.Click += delegate { Toggle(); }; refresh.Click += async delegate { await LoadCatalogue(); }; compact.Click += delegate { SetCompact(!isCompact); };
      stations.SelectionChanged += delegate { if (stations.SelectedItem != null) { trackTitle.Text = "Загрузка данных эфира…"; artist.Text = ""; vinyl.SetStationArt(null); RefreshStationArt(); RefreshMetadata(); if (wanted) { attempts = 0; StartStream(); } } };
      player.MediaOpened += delegate { if (wanted) { attempts = 0; vinyl.SetPlaying(true); SetStatus("В эфире"); } };
      player.MediaFailed += delegate(object sender, ExceptionEventArgs e) { vinyl.SetPlaying(false); ScheduleRetry(e.ErrorException.Message); };
      player.MediaEnded += delegate { ScheduleRetry(); };
      retry.Tick += delegate { retry.Stop(); if (wanted) StartStream(); };
      metadataTimer.Interval = TimeSpan.FromSeconds(20); metadataTimer.Tick += delegate { RefreshMetadata(); }; metadataTimer.Start();
      var menu = new Forms.ContextMenuStrip();
      menu.Items.Add("Открыть", null, delegate { ShowPlayer(); });
      trayPlay.Click += delegate { Toggle(); }; menu.Items.Add(trayPlay);
      menu.Items.Add("Компактное окно", null, delegate { SetCompact(true); ShowPlayer(); });
      menu.Items.Add("Выход", null, delegate { exiting = true; Close(); });
      tray.Icon = System.Drawing.SystemIcons.Application; tray.Text = "NET FM"; tray.ContextMenuStrip = menu; tray.Visible = true;
      tray.DoubleClick += delegate { ShowPlayer(); }; UpdateButtons();
      Closing += delegate(object sender, System.ComponentModel.CancelEventArgs e) { if (!exiting) { e.Cancel = true; Hide(); } else { wanted = false; metadataRequest++; metadataTimer.Stop(); retry.Stop(); player.Close(); if (bridge != null) bridge.Dispose(); tray.Visible = false; tray.Dispose(); } };
      Loaded += async delegate { await LoadCatalogue(); };
    }
    void SetStatus(string value) { status.Text = value; tray.Text = "NET FM — " + (value.Length > 40 ? value.Substring(0,40) : value); }
    void UpdateButtons() { play.Content = wanted ? "❚❚ Пауза" : "▶ Слушать"; trayPlay.Text = wanted ? "Пауза" : "Слушать"; }
    void ShowPlayer() { Show(); WindowState = WindowState.Normal; Activate(); }
    void SetCompact(bool value) { isCompact = value; Width = value ? 450 : 800; Height = value ? 390 : 510; vinyl.Width = vinyl.Height = value ? 160 : 320; vinyl.Margin = new Thickness(0,0,value ? 10 : 20,0); trackTitle.FontSize = value ? 16 : 24; compact.Content = value ? "Развернуть" : "Компактно"; }
    void Toggle() { if (wanted) { wanted = false; retry.Stop(); player.Close(); vinyl.SetPlaying(false); if (bridge != null) { bridge.Dispose(); bridge = null; } SetStatus("Пауза"); } else if (stations.SelectedItem != null) { wanted = true; attempts = 0; StartStream(); } UpdateButtons(); }
    void StartStream() { var s = stations.SelectedItem as Station; if (!wanted || s == null) return; retry.Stop(); player.Close(); if (bridge != null) bridge.Dispose(); SetStatus("Подключение: " + s.Name); try { bridge = new StreamBridge(s.Url); player.Open(bridge.Address); player.Play(); } catch (Exception ex) { ScheduleRetry(ex.Message); } }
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
        var mounts = s["mounts"] as object[]; if (mounts == null) continue; string url = null, fallback = null; int count = 0;
        foreach (var m0 in mounts) { if (++count > 50) break; var m = m0 as Dictionary<string,object>; if (m == null || !m.ContainsKey("url") || !m.ContainsKey("format")) continue;
          Uri u; string raw = m["url"] as string, format = (m["format"] as string ?? "").ToLowerInvariant();
          if (!Uri.TryCreate(raw, UriKind.Absolute, out u) || u.Scheme != "https" || u.Host != "stream.net-fm.ru" || !u.IsDefaultPort || u.UserInfo.Length != 0 || format != "mp3") continue;
          if (fallback == null) fallback = raw; if (m.ContainsKey("is_default") && m["is_default"] is bool && (bool)m["is_default"]) { url = raw; break; }
        }
        if (url == null) url = fallback; if (url != null) result.Add(new Station { Id=id, Name=name.Trim(), Url=url });
      }
      if (result.Count == 0) throw new Exception("Empty catalogue"); return result;
    }
    async Task LoadCatalogue() {
      refresh.IsEnabled = false; string selected = (stations.SelectedItem as Station == null) ? null : ((Station)stations.SelectedItem).Id;
      try { var list = await Task.Run(() => Parse(GetCatalogue())); bool wasWanted = wanted; wanted = false; stations.ItemsSource = list; Station target = list.Find(s => s.Id == selected) ?? list[0]; stations.SelectedItem = target; wanted = wasWanted; play.IsEnabled = true; if (!wanted) SetStatus("Выберите станцию и нажмите «Слушать»"); }
      catch (Exception ex) { SetStatus("Каталог недоступен: " + ex.Message); }
      finally { refresh.IsEnabled = true; }
    }
    static byte[] FetchLimited(string address, int limit) {
      var req = (HttpWebRequest)WebRequest.Create(address); req.Timeout = 8000; req.ReadWriteTimeout = 8000; req.AllowAutoRedirect = false;
      using (var response = (HttpWebResponse)req.GetResponse()) using (var input = response.GetResponseStream()) using (var output = new MemoryStream()) {
        byte[] buffer = new byte[8192]; int n; while ((n = input.Read(buffer,0,buffer.Length)) > 0) { if (output.Length + n > limit) throw new Exception("Ответ слишком велик"); output.Write(buffer,0,n); } return output.ToArray();
      }
    }
    static BitmapImage LoadStationArt(string id) {
      string address = "https://stream.net-fm.ru/api/station/" + Uri.EscapeDataString(id) + "/art/00000000000000000000000000000000";
      var req = (HttpWebRequest)WebRequest.Create(address); req.Timeout = 8000; req.AllowAutoRedirect = false;
      using (var response = (HttpWebResponse)req.GetResponse()) {
        string location = response.Headers["Location"]; if ((int)response.StatusCode < 300 || (int)response.StatusCode >= 400 || String.IsNullOrEmpty(location)) return null;
        var uri = new Uri(new Uri(address), location); if (uri.Scheme != "https" || uri.Host != "stream.net-fm.ru" || !uri.IsDefaultPort || uri.UserInfo.Length != 0) return null;
        byte[] bytes = FetchLimited(uri.AbsoluteUri, 2 * 1024 * 1024); using (var stream = new MemoryStream(bytes)) { var bitmap = new BitmapImage(); bitmap.BeginInit(); bitmap.CacheOption = BitmapCacheOption.OnLoad; bitmap.DecodePixelWidth = 256; bitmap.StreamSource = stream; bitmap.EndInit(); bitmap.Freeze(); return bitmap; }
      }
    }
    async void RefreshStationArt() {
      var station = stations.SelectedItem as Station; if (station == null) return; int request = ++stationArtRequest; string id = station.Id;
      try { var img = await Task.Run(() => LoadStationArt(id)); var current = stations.SelectedItem as Station; if (!exiting && request == stationArtRequest && current != null && current.Id == id) vinyl.SetStationArt(img); } catch {}
    }
    static TrackInfo FetchTrack(string id) {
      string json = Encoding.UTF8.GetString(FetchLimited(Endpoint + "/" + Uri.EscapeDataString(id), 262144));
      var serializer = new JavaScriptSerializer(); serializer.MaxJsonLength = 262144;
      var data = serializer.DeserializeObject(json) as Dictionary<string,object>; var np = data["now_playing"] as Dictionary<string,object>; var song = np["song"] as Dictionary<string,object>;
      var result = new TrackInfo { Artist = song.ContainsKey("artist") ? song["artist"] as string : "", Title = song.ContainsKey("title") ? song["title"] as string : "" };
      return result;
    }
    async void RefreshMetadata() {
      var station = stations.SelectedItem as Station; if (station == null) return; int request = ++metadataRequest; string id = station.Id;
      try { var info = await Task.Run(() => FetchTrack(id)); var current = stations.SelectedItem as Station; if (request != metadataRequest || current == null || current.Id != id || exiting) return;
        trackTitle.Text = String.IsNullOrWhiteSpace(info.Title) ? "Нет названия трека" : info.Title.Trim(); artist.Text = info.Artist ?? ""; artwork.Source = info.Artwork;
      } catch { if (request == metadataRequest && !exiting) { trackTitle.Text = "Данные эфира недоступны"; artist.Text = ""; artwork.Source = null; } }
    }
  }
  static class Program {
    [STAThread] static void Main() {
      ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
      bool created; using (var mutex = new Mutex(true, "Local\\NetFmWindowsPrototype", out created)) {
        if (!created) { MessageBox.Show("NET FM уже запущен. Откройте его через значок в трее.", "NET FM"); return; }
        var app = new Application(); app.ShutdownMode = ShutdownMode.OnMainWindowClose; app.Run(new PlayerWindow());
      }
    }
  }
}
