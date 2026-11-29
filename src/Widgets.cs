// OCA: masaüstü widget'ları (takvim ve hava durumu).
// Gruplar gibi masaüstü düzeyinde (HWND_BOTTOM) durur: öne çıkmaz, kenarda gizlenmez, hep görünür.
// Taşıma mıknatıslı hizalamayla (ekran kenarları + ızgara + diğer widget/grup kenarları), köşeden boyutlandırma,
// sağ tık menüsünde renk ve saydamlık. Takvim işlevseldir (ay gezinme, gün seçme, günlük not). Hava durumu
// Open-Meteo'dan gerçek tahmin alır; şehir araması yazdıkça öneri verir ve seçim hatırlanır.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Path = System.IO.Path;
using System.Net;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;

namespace OCA
{
    public class Widgets
    {
        public readonly List<Widget> Tiles = new List<Widget>();
        static string MetaFile { get { return Path.Combine(App.DataDir, "widgetlar.txt"); } }
        static string NoteFile { get { return Path.Combine(App.DataDir, "takvim-notlar.txt"); } }
        static readonly Dictionary<string, string> notes = new Dictionary<string, string>();

        static readonly CultureInfo Tr = Lang.Culture;
        public static CultureInfo Culture { get { return Tr; } }

        public void Load()
        {
            try { ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12; } catch { }
            LoadNotes();
            if (!File.Exists(MetaFile)) return;
            foreach (var line in File.ReadAllLines(MetaFile))
            {
                var p = line.Split('|');
                if (p.Length < 5) continue;
                double x, y; int cols, rows;
                if (!double.TryParse(p[1], out x) || !double.TryParse(p[2], out y) || !int.TryParse(p[3], out cols) || !int.TryParse(p[4], out rows)) continue;
                var w = new Widget(this, p[0]);
                w.Cols = cols; w.Rows = rows;
                if (p.Length > 5) w.ColorKey = p[5];
                int tr; if (p.Length > 6 && int.TryParse(p[6], out tr)) w.Transparency = tr;
                if (p.Length > 7) w.Extra = p[7];
                if (p.Length > 8 && p[8].Length > 0) w.ProfileKey = p[8];
                // Hangi masaüstünde açıldığı (eski kayıtlarda yok: 1. masaüstüne ait say)
                w.Desk = p.Length > 9 && p[9].Length > 0 ? p[9] : (VDesk.All().FirstOrDefault() ?? VDesk.Current);
                w.DesktopView = p.Length > 10 && p[10] == "masaustu";   // web sitesi widget'ı: varsayılan mobil görünüm
                w.Place(x, y);
                w.Win.Show();
                w.Build();
                w.SendToBottom();
                Tiles.Add(w);
                if (w.AsWeb != null) w.AsWeb.Start();
            }
            curDesk = null;
            DeskTick();
        }

        // ---- sanal masaüstü: her widget yalnızca açıldığı masaüstünde görünür ----
        string curDesk;
        public void DeskTick()
        {
            string c = VDesk.Current;
            if (c == curDesk) return;
            curDesk = c;
            var all = VDesk.All();
            bool changed = false;
            foreach (var t in Tiles)
            {
                // Masaüstü bilgisi yoksa ya da o masaüstü kapatıldıysa bu masaüstüne gelsin
                if (string.IsNullOrEmpty(t.Desk) || (all.Count > 0 && !all.Contains(t.Desk))) { t.Desk = c; changed = true; }
                t.SetOnDesk(c.Length == 0 || t.Desk == c);
            }
            if (changed) Save();
        }
        public void RefreshDesk() { curDesk = null; DeskTick(); }

        // Üst bardaki müzik/video kartına tıklandı: o an çalan video widget'ını öne getir
        public void RaiseMedia(string title)
        {
            var cands = Tiles.Where(t => t.AsWeb != null && t.Win.IsVisible && t.AsWeb.Host != null && t.AsWeb.Host.Alive).ToList();
            if (cands.Count == 0) return;
            string q = (title ?? "").Trim();
            var hit = q.Length == 0 ? null : cands.FirstOrDefault(t => (N.TitleOf(t.AsWeb.Host.Hwnd) ?? "").IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0);
            if (hit == null) hit = cands.Where(t => t.AsWeb.Yt).Count() == 1 ? cands.First(t => t.AsWeb.Yt) : null;
            if (hit != null) hit.Raise();
        }

        // Her karede: öne getirilmiş widget varken başka yere tıklanırsa (ya da başka uygulama öne geçerse) geri gönder.
        // Kabuğun kendi pencerelerine (üst bar düğmeleri, dock) tıklamak geri göndermez.
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern short GetAsyncKeyState(int vk);
        bool wasDown;
        IntPtr lastFg;
        public void ClickWatch()
        {
            if (!Tiles.Any(t => t.Raised)) { wasDown = false; lastFg = IntPtr.Zero; return; }
            bool down = (GetAsyncKeyState(0x01) & 0x8000) != 0 || (GetAsyncKeyState(0x02) & 0x8000) != 0 || (GetAsyncKeyState(0x04) & 0x8000) != 0;
            bool lower = false;
            if (down && !wasDown)
            {
                POINT c; N.GetCursorPos(out c);
                IntPtr h = N.WindowFromPoint(c), root = h == IntPtr.Zero ? IntPtr.Zero : N.GetAncestor(h, 2);
                if (root == IntPtr.Zero) root = h;
                bool ours = root != IntPtr.Zero && N.PidOf(root) == N.GetCurrentProcessId();
                bool inWidget = Tiles.Any(t => t.Raised && t.OwnsWindow(root));
                if (!ours && !inWidget) lower = true;
            }
            wasDown = down;
            IntPtr fg = N.GetForegroundWindow();
            if (fg != lastFg)
            {
                if (lastFg != IntPtr.Zero && fg != IntPtr.Zero && N.PidOf(fg) != N.GetCurrentProcessId() && !Tiles.Any(t => t.Raised && t.OwnsWindow(fg))) lower = true;
                lastFg = fg;
            }
            if (lower) foreach (var t in Tiles) t.LowerBack();
        }

        // Kabuk kapanırken web/YouTube widget'larının tarayıcı pencerelerini kapat
        public void CloseAll() { foreach (var t in Tiles) t.Close(); }

        public void Save()
        {
            try
            {
                File.WriteAllLines(MetaFile, Tiles.Select(t =>
                    t.Type + "|" + (int)t.Win.Left + "|" + (int)t.Win.Top + "|" + t.Cols + "|" + t.Rows + "|" + t.ColorKey + "|" + t.Transparency + "|" + (t.Extra ?? "") + "|" + (t.ProfileKey ?? "") + "|" + (t.Desk ?? "") + "|" + (t.DesktopView ? "masaustu" : "")).ToArray());
            }
            catch (Exception e) { App.Log("Widget kaydedilemedi: " + e.Message); }
        }

        public void Create(string type)
        {
            var w = new Widget(this, type);
            w.Desk = VDesk.Current;   // açıldığı masaüstünde kalır
            if (type == "web") { w.Cols = 3; w.Rows = 3; }
            else if (type == "youtube") { w.Cols = 3; w.Rows = 3; }
            else { w.Cols = 2; w.Rows = 2; }
            // Boş bir yere yerleştir (üst üste binmesin)
            double sw = SystemParameters.PrimaryScreenWidth;
            double x = 150, y = TopBar.TopGap + TopBar.PillH + 40;
            while (Tiles.Any(o => Math.Abs(o.Win.Left - x) < 20 && Math.Abs(o.Win.Top - y) < 20)) { x += 30; y += 30; }
            if (x + w.Cols * Widget.CellW > sw) x = sw - w.Cols * Widget.CellW - 20;
            w.Place(x, y);
            w.Win.Show();
            w.Build();
            w.SendToBottom();
            Tiles.Add(w);
            Save();
            if (type == "hava") w.AsWeather.OpenSearch();   // hemen şehir sorsun
            else if (type == "web") w.AsWeb.Ask();   // adres sorsun
            else if (type == "youtube") { w.AsWeb.Start(); w.AsWeb.Search(); }   // YouTube açılsın, arama/bağlantı sorsun
            else if (type == "not") w.AsNote.Edit();
        }

        public void Remove(Widget w) { Tiles.Remove(w); w.Close(); w.Win.Close(); Save(); }
        public void KeepAtBottom() { foreach (var t in Tiles) t.SendToBottom(); }
        public void Tick() { foreach (var t in Tiles) t.Tick(); }

        // ---- günlük notlar (takvim) ----
        public static string Note(DateTime d)
        {
            string v;
            return notes.TryGetValue(d.ToString("yyyy-MM-dd"), out v) ? v : "";
        }
        public static bool HasNote(DateTime d) { return notes.ContainsKey(d.ToString("yyyy-MM-dd")); }
        public static void SetNote(DateTime d, string text)
        {
            string key = d.ToString("yyyy-MM-dd");
            text = (text ?? "").Trim();
            if (text.Length == 0) notes.Remove(key);
            else notes[key] = text;
            SaveNotes();
        }
        static void LoadNotes()
        {
            try
            {
                if (!File.Exists(NoteFile)) return;
                foreach (var line in File.ReadAllLines(NoteFile))
                {
                    int i = line.IndexOf('=');
                    if (i > 0) notes[line.Substring(0, i)] = line.Substring(i + 1).Replace("¶", "\n");
                }
            }
            catch { }
        }
        static void SaveNotes()
        {
            try { File.WriteAllLines(NoteFile, notes.Select(kv => kv.Key + "=" + kv.Value.Replace("\n", "¶")).ToArray()); }
            catch { }
        }
    }

    public class Widget
    {
        readonly Widgets owner;
        public readonly string Type;         // "takvim" | "hava"
        public ShellWindow Win;
        public string ColorKey = "";
        public int Transparency;
        public int Cols = 2, Rows = 2;
        public string Extra = "";

        Border glass;
        readonly Border host;
        CalendarView cal;
        WeatherView weather;
        NoteView note;
        WebCard web;
        public string ProfileKey;            // (eski) web/YouTube profil kimliği; artık ortak profil kullanılıyor
        public string Desk = "";             // açıldığı sanal masaüstü; widget yalnızca orada görünür
        public bool DesktopView;             // web sitesi widget'ı siteleri masaüstü görünümünde açsın (varsayılan: mobil)

        public const double CellW = 150, CellH = 128;
        const int MaxCells = 5;
        const double SnapDist = 12, EdgeMargin = 12;

        public WeatherView AsWeather { get { return weather; } }
        public NoteView AsNote { get { return note; } }
        public WebCard AsWeb { get { return web; } }
        public bool SeeThrough { get { return Transparency >= 50; } }   // bu eşikte yazılar beyaz-gölgeli olur (gruplarla aynı)

        // Saydamlığı değiştir ve yeniden çiz (kaydırıcı ve test kapısı aynı yolu kullanır)
        public void SetTransparency(int v)
        {
            Transparency = Math.Max(0, Math.Min(100, v));
            Build();
        }

        static double Scale { get { return N.GetSystemMetrics(0) / SystemParameters.PrimaryScreenWidth; } }

        int MinCols { get { return 2; } }
        int MinRows { get { return Type == "hava" || Type == "not" ? 1 : 2; } }

        public Widget(Widgets owner, string type)
        {
            this.owner = owner;
            Type = type;
            Win = new ShellWindow(false, true);
            Win.AllowDrop = false;
            host = new Border { Background = Ui.HitClear };
            var root = new Grid();
            root.Children.Add(host);
            AddGrips(root);
            Win.Content = root;
            if (type == "takvim") cal = new CalendarView(this);
            else if (type == "not") note = new NoteView(this);
            else if (type == "web" || type == "youtube") web = new WebCard(this, type == "youtube");
            else weather = new WeatherView(this);
            // Web/YouTube: kart taşınınca tarayıcı penceresi de izlesin
            Win.LocationChanged += delegate { if (web != null) web.Sync(); };
            // Sürükleyerek taşı (boş alandan); gezinme/gün tıklaması içerikte ayrı ele alınır
            host.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { BeginDrag(e); };
            host.MouseMove += delegate { DragTo(); };   // eşik DragTo içinde; down değilse hemen döner
            // Gün/düğme bırakma olayını "işlendi" yapsa da sürükleme durumu mutlaka sıfırlansın
            host.AddHandler(UIElement.MouseLeftButtonUpEvent, new MouseButtonEventHandler(delegate { EndDrag(); }), true);
            host.LostMouseCapture += delegate { if (dragging) { dragging = false; owner.Save(); SendToBottom(); } };
            host.MouseRightButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; Menu(); };
        }

        public void Place(double x, double y) { Win.Left = Math.Round(x); Win.Top = Math.Round(y); Size(); }

        void Size()
        {
            if (Cols < MinCols) Cols = MinCols;
            if (Rows < MinRows) Rows = MinRows;
            if (Cols > MaxCells) Cols = MaxCells;
            if (Rows > MaxCells) Rows = MaxCells;
            Win.Width = Cols * CellW;
            Win.Height = Rows * CellH;
        }

        public void Build()
        {
            Size();
            // Cam kart bir kez oluşturulur; sonraki çizimlerde yalnızca boyut, içerik ve stil güncellenir.
            // (İçerik kalıcı bir öğe: her seferinde yeni karta takmak WPF'te "zaten başka bir öğenin alt öğesi" hatası verir.)
            if (glass == null)
            {
                glass = Ui.Glass(22, 0xF2, 16);
                glass.Margin = new Thickness(7);
                glass.Padding = new Thickness(0);
                host.Child = glass;
            }
            UIElement content;
            if (cal != null) content = cal.Build(Cols, Rows);
            else if (note != null) content = note.Build(Cols, Rows);
            else if (web != null) content = web.Build(Cols, Rows);
            else content = weather.Build(Cols, Rows);
            if (glass.Child != content) glass.Child = content;
            Style();
        }

        // Arka plan + kenarlık + gölgeyi saydamlığa göre ayarla (%100'de kart tamamen görünmez, yalnızca yazı/ikon kalır)
        void Style()
        {
            if (glass == null) return;
            double vis = 1 - Math.Max(0, Math.Min(100, Transparency)) / 100.0;
            glass.Background = Back();
            glass.BorderBrush = Ui.B(Color.FromArgb((byte)Math.Round(0x24 * vis), 0x1B, 0x1D, 0x4E));
            var ds = glass.Effect as DropShadowEffect;
            if (ds != null) ds.Opacity = 0.20 * vis;
        }

        public Brush Back()
        {
            var c = Pal.Color(ColorKey);
            double a = (string.IsNullOrEmpty(ColorKey) ? 0xF2 : 0xF4) * (1 - Math.Max(0, Math.Min(100, Transparency)) / 100.0);
            return Ui.B(Color.FromArgb((byte)Math.Round(a), c.R, c.G, c.B));
        }

        public void Tint() { Style(); }

        public void Tick()
        {
            if (weather != null) weather.Tick();
            else if (cal != null) cal.Tick();
            else if (web != null) web.Tick();
        }

        public void Close() { if (web != null) web.Close(); }

        // Geçerli masaüstü bu widget'ın masaüstü mü? Değilse widget (ve varsa tarayıcı penceresi) gizlenir
        public void SetOnDesk(bool on)
        {
            if (on) { if (!Win.IsVisible) { Win.Show(); SendToBottom(); } }
            else if (Win.IsVisible) Win.Hide();
            if (web != null) web.SetHidden(!on);
        }

        void MoveToDesk()
        {
            var all = VDesk.All();
            if (all.Count < 2) { new PopMenu().Item("", "Başka sanal masaüstü yok", null).ShowAtCursor(false); return; }
            var m = new PopMenu();
            for (int i = 0; i < all.Count; i++)
            {
                string id = all[i];
                m.Item(id == Desk ? "" : "", Lang.S("Masaüstü ") + (i + 1), delegate { Desk = id; owner.Save(); owner.RefreshDesk(); });
            }
            m.ShowAtCursor(false);
        }

        string NewLabel
        {
            get
            {
                switch (Type)
                {
                    case "hava": return "Yeni hava durumu";
                    case "takvim": return "Yeni takvim";
                    case "not": return "Yeni not";
                    case "youtube": return "Yeni YouTube widget'ı";
                    default: return "Yeni web sitesi widget'ı";
                }
            }
        }

        // ---- video/web widget'ı öne getir (tıklanınca) / başka yere tıklanınca masaüstüne geri gönder ----
        public bool Raised;
        static readonly IntPtr HWND_NOTOPMOST = new IntPtr(-2);

        public bool OwnsWindow(IntPtr root) { return web != null && web.Host != null && web.Host.Hwnd == root; }

        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern short GetAsyncKeyState(int vk);
        // Şu an fare tuşu basılı ve imleç bu widget'ın üstünde mi? (kullanıcı tıklaması)
        public bool UserClickInside()
        {
            bool down = (GetAsyncKeyState(0x01) & 0x8001) != 0 || (GetAsyncKeyState(0x02) & 0x8001) != 0;
            if (!down) return false;
            POINT c; N.GetCursorPos(out c);
            double s = Scale;
            double x = c.X / s, y = c.Y / s;
            return x >= Win.Left && x <= Win.Left + Win.Width && y >= Win.Top && y <= Win.Top + Win.Height;
        }

        public void Raise()
        {
            if (web == null || !Win.IsVisible || Raised) return;
            Raised = true;
            N.SetWindowPos(Win.Handle, N.HWND_TOPMOST, 0, 0, 0, 0, N.SWP_NOMOVE | N.SWP_NOSIZE | N.SWP_NOACTIVATE);
            if (web.Host != null) web.Host.Raise();   // tarayıcı penceresi kartın üstünde
        }

        public void LowerBack()
        {
            if (!Raised) return;
            Raised = false;
            N.SetWindowPos(Win.Handle, HWND_NOTOPMOST, 0, 0, 0, 0, N.SWP_NOMOVE | N.SWP_NOSIZE | N.SWP_NOACTIVATE);
            if (web != null && web.Host != null) web.Host.Unraise();
            SendToBottom();
        }

        public void SendToBottom()
        {
            if (Raised) return;   // öne getirilmişken masaüstü düzeyine itme
            if (web != null) web.Lower();   // tarayıcı penceresi kartın hemen üstünde
            if (Win.Handle != IntPtr.Zero)
                N.SetWindowPos(Win.Handle, N.HWND_BOTTOM, 0, 0, 0, 0, N.SWP_NOMOVE | N.SWP_NOSIZE | N.SWP_NOACTIVATE);
        }

        public void Saved() { owner.Save(); }

        // ---------------- taşıma + mıknatıslı hizalama ----------------
        bool down, dragging;
        Point downAt, dragCursor, dragWin;

        void BeginDrag(MouseButtonEventArgs e)
        {
            // Günler, ‹ › / Bugün ve diğer tıklanabilir öğeler sürüklemeyi başlatmaz; yalnızca boş alan taşır
            if (OnClickable(e.OriginalSource as DependencyObject)) return;
            down = true; downAt = e.GetPosition(Win);
        }
        bool OnClickable(DependencyObject d)
        {
            while (d != null && d != host)
            {
                var fe = d as FrameworkElement;
                if (fe != null && (fe.Cursor == Cursors.Hand || fe.Cursor == Cursors.IBeam)) return true;
                d = d is Visual ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d);
            }
            return false;
        }
        void DragTo()
        {
            if (!down) return;
            if (Mouse.LeftButton != MouseButtonState.Pressed) { EndDrag(); return; }   // tuş bırakılmışsa asla sürükleme
            POINT c; N.GetCursorPos(out c);
            double sc = Scale;
            if (!dragging)
            {
                var p = new Point(c.X / sc - Win.Left, c.Y / sc - Win.Top);
                if (Math.Abs(p.X - downAt.X) + Math.Abs(p.Y - downAt.Y) < 5) return;
                dragging = true;
                dragCursor = new Point(c.X / sc, c.Y / sc);
                dragWin = new Point(Win.Left, Win.Top);
                host.CaptureMouse();
            }
            double x = dragWin.X + c.X / sc - dragCursor.X, y = dragWin.Y + c.Y / sc - dragCursor.Y;
            double w = Win.Width, h = Win.Height;
            double sw = SystemParameters.PrimaryScreenWidth, sh = SystemParameters.PrimaryScreenHeight;
            double top = TopBar.TopGap + TopBar.PillH + 8, bottom = sh - Dock.BottomGap - Dock.PillH - 10;
            var lefts = new List<double> { EdgeMargin };
            var rights = new List<double> { sw - EdgeMargin };
            var tops = new List<double> { top };
            var bottoms = new List<double> { bottom };
            for (int k = 0; EdgeMargin + k * CellW < sw; k++) { lefts.Add(EdgeMargin + k * CellW); rights.Add(EdgeMargin + k * CellW); }
            for (int k = 0; top + k * CellH < sh; k++) { tops.Add(top + k * CellH); bottoms.Add(top + k * CellH); }
            foreach (var o in owner.Tiles) { if (o != this && o.Win.IsVisible) Edges(o.Win, lefts, rights, tops, bottoms); }
            if (App.Groups != null) foreach (var g in App.Groups.Tiles) Edges(g.Win, lefts, rights, tops, bottoms);
            x = Snap(x, w, lefts, rights);
            y = Snap(y, h, tops, bottoms);
            x = Math.Max(0, Math.Min(sw - w, x));
            y = Math.Max(0, Math.Min(sh - h, y));
            Win.Left = Math.Round(x); Win.Top = Math.Round(y);
        }
        void EndDrag()
        {
            down = false;
            if (dragging) { dragging = false; host.ReleaseMouseCapture(); owner.Save(); SendToBottom(); }
        }
        static void Edges(Window o, List<double> lefts, List<double> rights, List<double> tops, List<double> bottoms)
        {
            double ol = o.Left, ot = o.Top, or = ol + o.Width, ob = ot + o.Height;
            lefts.Add(ol); lefts.Add(or); rights.Add(or); rights.Add(ol);
            tops.Add(ot); tops.Add(ob); bottoms.Add(ob); bottoms.Add(ot);
        }
        static double Snap(double pos, double size, List<double> starts, List<double> ends)
        {
            double best = pos, dist = SnapDist + 1;
            foreach (var s in starts) { double d = Math.Abs(pos - s); if (d < dist) { dist = d; best = s; } }
            foreach (var e in ends) { double d = Math.Abs(pos + size - e); if (d < dist) { dist = d; best = e - size; } }
            return dist <= SnapDist ? best : pos;
        }

        // ---------------- boyutlandırma ----------------
        void AddGrips(Grid root)
        {
            var right = new Border { Width = 9, HorizontalAlignment = HorizontalAlignment.Right, Background = Ui.HitClear, Cursor = Cursors.SizeWE, Margin = new Thickness(0, 14, 0, 18) };
            var bottom = new Border { Height = 9, VerticalAlignment = VerticalAlignment.Bottom, Background = Ui.HitClear, Cursor = Cursors.SizeNS, Margin = new Thickness(14, 0, 18, 0) };
            var corner = new Border { Width = 20, Height = 20, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, Background = Ui.HitClear, Cursor = Cursors.SizeNWSE };
            var mark = new Canvas { Width = 12, Height = 12, Opacity = 0, IsHitTestVisible = false, Margin = new Thickness(0, 0, 4, 4), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom };
            mark.Children.Add(new Line { X1 = 11, Y1 = 3, X2 = 3, Y2 = 11, Stroke = Ui.B(Ui.Muted), StrokeThickness = 1.5, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round });
            mark.Children.Add(new Line { X1 = 11, Y1 = 7, X2 = 7, Y2 = 11, Stroke = Ui.B(Ui.Muted), StrokeThickness = 1.5, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round });
            Win.MouseEnter += delegate { mark.Opacity = 0.8; };
            Win.MouseLeave += delegate { mark.Opacity = 0; };
            Grip(right, true, false); Grip(bottom, false, true); Grip(corner, true, true);
            root.Children.Add(right); root.Children.Add(bottom); root.Children.Add(mark); root.Children.Add(corner);
        }
        void Grip(Border g, bool horiz, bool vert)
        {
            bool drag = false;
            g.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; drag = true; g.CaptureMouse(); };
            g.MouseMove += delegate(object s, MouseEventArgs e)
            {
                if (!drag) return;
                var p = e.GetPosition(Win);
                int c = horiz ? (int)Math.Round(p.X / CellW) : Cols;
                int r = vert ? (int)Math.Round(p.Y / CellH) : Rows;
                c = Math.Max(MinCols, Math.Min(MaxCells, c));
                r = Math.Max(MinRows, Math.Min(MaxCells, r));
                if (c != Cols || r != Rows) { Cols = c; Rows = r; Build(); }
            };
            g.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                if (!drag) return;
                drag = false; g.ReleaseMouseCapture(); e.Handled = true;
                owner.Save(); SendToBottom();
            };
        }

        // ---------------- menü + renk ----------------
        void Menu()
        {
            var m = new PopMenu();
            if (Type == "hava") m.Item("", "Şehir değiştir", delegate { weather.OpenSearch(); });
            else if (Type == "takvim") m.Item("", "Takvim uygulamasını aç", delegate { Shell.Open("outlookcal:"); });
            else if (Type == "not") m.Item("", "Düzenle", delegate { note.Edit(); });
            else if (web != null)
            {
                if (web.Yt) m.Item("", "YouTube'da ara", web.Search)
                             .Item("", "Açık videoyu bu widget'a kaydet", web.SaveCurrent)
                             .Item("", "Bağlantı yapıştırıp kaydet", web.Ask)
                             .Item("", "Kayıtlı bağlantıya dön", web.Home);
                else m.Item("", "Adresi değiştir", web.Ask);
                m.Item("", "Yeniden yükle", web.Reload);
                if (!web.Yt && !string.IsNullOrEmpty(Extra)) m.Item("", "Tarayıcıda aç", delegate { Shell.Open(Extra); });
            }
            m.Item("", "Renk ve saydamlık", PickColor)
             .Item("", "Başka masaüstüne taşı", MoveToDesk)
             .Line()
             .Item("", NewLabel, delegate { owner.Create(Type); })
             .Item("", "Widget'ı kaldır", delegate { owner.Remove(this); });
            m.ShowAtCursor(false);
        }

        void PickColor()
        {
            var m = new PopMenu();
            var title = Ui.T("Renk", 11.5, FontWeights.SemiBold, Ui.Muted);
            title.Margin = new Thickness(10, 6, 10, 2);
            var row = new WrapPanel { Width = 4 * 36, Margin = new Thickness(6, 4, 6, 2) };
            var dots = new List<Ellipse>();
            Action ring = delegate
            {
                for (int i = 0; i < dots.Count; i++)
                {
                    bool cur = Pal.Keys[i] == ColorKey;
                    dots[i].Stroke = cur ? Ui.B(Ui.Accent) : Ui.B(Color.FromArgb(0x30, 0x1B, 0x1D, 0x4E));
                    dots[i].StrokeThickness = cur ? 2.5 : 1;
                }
            };
            foreach (var key in Pal.Keys)
            {
                string k = key;
                var dot = new Ellipse { Width = 24, Height = 24, Fill = Ui.B(Pal.Color(k)) };
                dots.Add(dot);
                var b = Ui.Button(dot, 16, delegate { ColorKey = k; ring(); Tint(); owner.Save(); });
                b.Width = 34; b.Height = 34; b.Margin = new Thickness(1); b.ToolTip = Pal.Name(k);
                row.Children.Add(b);
            }
            ring();
            var head = new DockPanel { Margin = new Thickness(10, 8, 10, 0), Width = 4 * 36 - 8 };
            var val = Ui.T(Transparency + "%", 11, FontWeights.Normal, Ui.Muted);
            DockPanel.SetDock(val, System.Windows.Controls.Dock.Right);
            head.Children.Add(val);
            head.Children.Add(Ui.T("Saydamlık", 11.5, FontWeights.SemiBold, Ui.Muted));
            var slider = new Slider { Minimum = 0, Maximum = 100, Value = Transparency, Width = 4 * 36 - 8, Margin = new Thickness(10, 4, 10, 8), IsSnapToTickEnabled = true, TickFrequency = 5, Foreground = Ui.B(Ui.Accent) };
            slider.ValueChanged += delegate
            {
                SetTransparency((int)slider.Value);   // arka plan + kenarlık + gölge + yazı rengi birlikte güncellenir
                val.Text = Transparency + "%";
            };
            slider.PreviewMouseUp += delegate { owner.Save(); };
            m.Closed += delegate { owner.Save(); };
            m.Custom(title).Custom(row).Custom(head).Custom(slider).ShowAtCursor(false);
        }
    }

    // Ortak renk paleti (gruplarla aynı tonlar)
    static class Pal
    {
        public static readonly string[] Keys = { "", "lavanta", "mavi", "nane", "seftali", "pembe", "limon", "gri" };
        static readonly Dictionary<string, string[]> map = new Dictionary<string, string[]>
        {
            { "", new[] { "Varsayılan", "FFFFFF" } }, { "lavanta", new[] { "Lavanta", "E3DBFF" } }, { "mavi", new[] { "Mavi", "D3E6FF" } },
            { "nane", new[] { "Nane", "CFF2E3" } }, { "seftali", new[] { "Şeftali", "FFDFCB" } }, { "pembe", new[] { "Pembe", "FFD6E8" } },
            { "limon", new[] { "Limon", "FFF0B8" } }, { "gri", new[] { "Gri", "E3E5EE" } }
        };
        public static Color Color(string key)
        {
            string[] e; if (!map.TryGetValue(key ?? "", out e)) e = map[""];
            string h = e[1];
            return System.Windows.Media.Color.FromRgb(Convert.ToByte(h.Substring(0, 2), 16), Convert.ToByte(h.Substring(2, 2), 16), Convert.ToByte(h.Substring(4, 2), 16));
        }
        public static string Name(string key) { string[] e; return map.TryGetValue(key ?? "", out e) ? e[0] : key; }
    }
}
