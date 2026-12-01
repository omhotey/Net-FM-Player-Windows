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
using Forms = System.Windows.Forms;

namespace NetFm {
  sealed class Station { public string Id { get; set; } public string Name { get; set; } public string Url { get; set; } public override string ToString() { return Name; } }
  sealed class TrackInfo { public string Artist, Title; public BitmapImage Artwork; }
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
    readonly Forms.NotifyIcon tray = new Forms.NotifyIcon();
    readonly Forms.ToolStripMenuItem trayPlay = new Forms.ToolStripMenuItem();
    readonly DispatcherTimer retry = new DispatcherTimer();
    readonly DispatcherTimer metadataTimer = new DispatcherTimer();
    int metadataRequest;
    bool wanted, exiting, isCompact; int attempts; StreamBridge bridge;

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
      stations.SelectionChanged += delegate { if (stations.SelectedItem != null) { trackTitle.Text = "Загрузка данных эфира…"; artist.Text = ""; artwork.Source = null; RefreshMetadata(); if (wanted) { attempts = 0; StartStream(); } } };
      player.MediaOpened += delegate { if (wanted) { attempts = 0; SetStatus("В эфире"); } };
      player.MediaFailed += delegate(object sender, ExceptionEventArgs e) { ScheduleRetry(e.ErrorException.Message); };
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
    void SetCompact(bool value) { isCompact = value; Width = value ? 380 : 510; Height = value ? 430 : 535; heading.FontSize = value ? 18 : 25; artwork.Width = artwork.Height = value ? 72 : 108; compact.Content = value ? "Развернуть" : "Компактно"; }
    void Toggle() { if (wanted) { wanted = false; retry.Stop(); player.Close(); if (bridge != null) { bridge.Dispose(); bridge = null; } SetStatus("Пауза"); } else if (stations.SelectedItem != null) { wanted = true; attempts = 0; StartStream(); } UpdateButtons(); }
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
    static TrackInfo FetchTrack(string id) {
      string json = Encoding.UTF8.GetString(FetchLimited(Endpoint + "/" + Uri.EscapeDataString(id), 262144));
      var serializer = new JavaScriptSerializer(); serializer.MaxJsonLength = 262144;
      var data = serializer.DeserializeObject(json) as Dictionary<string,object>; var np = data["now_playing"] as Dictionary<string,object>; var song = np["song"] as Dictionary<string,object>;
      var result = new TrackInfo { Artist = song.ContainsKey("artist") ? song["artist"] as string : "", Title = song.ContainsKey("title") ? song["title"] as string : "" };
      string art = song.ContainsKey("art") ? song["art"] as string : null; Uri uri;
      if (Uri.TryCreate(art, UriKind.Absolute, out uri) && uri.Scheme == "https" && uri.Host == "stream.net-fm.ru" && uri.IsDefaultPort && uri.UserInfo.Length == 0) {
        try { byte[] bytes = FetchLimited(uri.AbsoluteUri, 2 * 1024 * 1024); using (var stream = new MemoryStream(bytes)) { var bitmap = new BitmapImage(); bitmap.BeginInit(); bitmap.CacheOption = BitmapCacheOption.OnLoad; bitmap.DecodePixelWidth = 256; bitmap.StreamSource = stream; bitmap.EndInit(); bitmap.Freeze(); result.Artwork = bitmap; } } catch {}
      }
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
