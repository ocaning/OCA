// OCA: tanıtım görüntüleri (README için). "OCA.exe --shot <klasör> <en|tr>"
// Kabuğun gerçek bileşenlerini (üst bar, dock, widget'lar, Başlat) ÖRNEK verilerle kurar ve ekranda hiçbir şey
// göstermeden nötr bir arka plan üzerine çizip PNG olarak kaydeder. Kullanıcının ekranı, dosyaları ya da ayarları
// görüntülere girmez (veriler geçici bir örnek klasöründen gelir).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using Path = System.IO.Path;

namespace OCA
{
    public static class Shots
    {
        const double W = 1280, H = 800;

        public static void Run(string dir, string lang)
        {
            bool tr = lang == "tr";
            var ci = new CultureInfo(tr ? "tr-TR" : "en-US");
            Thread.CurrentThread.CurrentCulture = ci; Thread.CurrentThread.CurrentUICulture = ci;
            CultureInfo.DefaultThreadCurrentCulture = ci; CultureInfo.DefaultThreadCurrentUICulture = ci;
            App.Demo = true;
            App.DataDir = Path.Combine(Path.GetTempPath(), "OCA-demo-" + lang);
            if (Directory.Exists(App.DataDir)) try { Directory.Delete(App.DataDir, true); } catch { }
            Directory.CreateDirectory(App.DataDir);
            Directory.CreateDirectory(dir);
            Prepare(tr);
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            app.Startup += delegate
            {
                try { Make(dir, lang, tr); }
                catch (Exception e) { File.WriteAllText(Path.Combine(dir, "shot-error-" + lang + ".txt"), e.ToString()); }
                app.Shutdown();
            };
            app.Run();
        }

        static string Sys(string f) { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), f); }
        static string Edge
        {
            get
            {
                foreach (var p in new[] { @"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe", @"C:\Program Files\Microsoft\Edge\Application\msedge.exe" })
                    if (File.Exists(p)) return p;
                return Sys("notepad.exe");
            }
        }
        static string Explorer { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"); } }

        // Örnek ayar dosyaları ve belgeler (geçici örnek klasöründe)
        static void Prepare(bool tr)
        {
            var dock = new List<string>
            {
                Explorer + "|" + (tr ? "Dosya Gezgini" : "File Explorer"), Edge + "|Microsoft Edge", Sys("notepad.exe") + "|" + (tr ? "Not Defteri" : "Notepad"),
                Sys("calc.exe") + "|" + (tr ? "Hesap Makinesi" : "Calculator"), Sys("taskmgr.exe") + "|" + (tr ? "Görev Yöneticisi" : "Task Manager"),
                Sys("control.exe") + "|" + (tr ? "Denetim Masası" : "Control Panel")
            };
            File.WriteAllLines(Path.Combine(App.DataDir, "dock.txt"), dock.ToArray());
            var start = new List<string>(dock);
            start.Add(Sys("cmd.exe") + "|" + (tr ? "Komut İstemi" : "Command Prompt"));
            start.Add(Sys("mstsc.exe") + "|" + (tr ? "Uzak Masaüstü" : "Remote Desktop"));
            start.Add(Sys("magnify.exe") + "|" + (tr ? "Büyüteç" : "Magnifier"));
            start.Add(Sys("charmap.exe") + "|" + (tr ? "Karakter Eşlem" : "Character Map"));
            File.WriteAllLines(Path.Combine(App.DataDir, "baslat.txt"), start.ToArray());
            string docs = Path.Combine(App.DataDir, "ornek-belgeler");
            Directory.CreateDirectory(docs);
            foreach (var n in tr ? new[] { "Proje planı.docx", "Bütçe 2026.xlsx", "Sunum.pptx", "Toplantı notları.pdf", "Okuma listesi.txt", "Tatil fotoğrafları.zip" }
                                 : new[] { "Project plan.docx", "Budget 2026.xlsx", "Slides.pptx", "Meeting notes.pdf", "Reading list.txt", "Holiday photos.zip" })
                File.WriteAllText(Path.Combine(docs, n), "");
            Directory.CreateDirectory(Path.Combine(App.DataDir, "notlar"));
            File.WriteAllText(Path.Combine(App.DataDir, "notlar", "demo.txt"), tr
                ? "OCA'ya hoş geldin ✨\n• Widget'ları istediğin yere sürükle\n• Sağ tıkla: renk, saydamlık, boyut\n• Dock'a sağ tık → Hakkında"
                : "Welcome to OCA ✨\n• Drag widgets anywhere\n• Right-click: colour, transparency, size\n• Right-click the dock → About");
        }

        public static List<FileInfo> DemoFiles(int n)
        {
            var list = new List<FileInfo>();
            string docs = Path.Combine(App.DataDir, "ornek-belgeler");
            if (Directory.Exists(docs)) foreach (var f in Directory.GetFiles(docs)) { if (list.Count >= n) break; list.Add(new FileInfo(f)); }
            return list;
        }

        static FrameworkElement Take(Window w)
        {
            var el = (FrameworkElement)w.Content;
            w.Content = null;
            return el;
        }

        static Size Measure(FrameworkElement el)
        {
            el.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            return el.DesiredSize;
        }

        static void Put(Canvas c, FrameworkElement el, double x, double y)
        {
            Canvas.SetLeft(el, Math.Round(x)); Canvas.SetTop(el, Math.Round(y));
            c.Children.Add(el);
        }

        // Yumuşak mavi-mor degrade + bulanık ışık lekeleri
        static Canvas Backdrop()
        {
            var c = new Canvas { Width = W, Height = H, ClipToBounds = true };
            c.Background = new LinearGradientBrush(Color.FromRgb(0xD9, 0xE4, 0xFF), Color.FromRgb(0xEC, 0xE0, 0xFF), new Point(0, 0), new Point(1, 1));
            Action<double, double, double, Color> blob = delegate(double x, double y, double r, Color col)
            {
                var e = new Ellipse { Width = r * 2, Height = r * 2 };
                var g = new RadialGradientBrush();
                g.GradientStops.Add(new GradientStop(Color.FromArgb(0xB0, col.R, col.G, col.B), 0));
                g.GradientStops.Add(new GradientStop(Color.FromArgb(0x00, col.R, col.G, col.B), 1));
                e.Fill = g;
                Canvas.SetLeft(e, x - r); Canvas.SetTop(e, y - r);
                c.Children.Add(e);
            };
            blob(220, 620, 420, Color.FromRgb(0x8E, 0xA8, 0xFF));
            blob(1080, 180, 380, Color.FromRgb(0xC6, 0xA6, 0xFF));
            blob(760, 760, 300, Color.FromRgb(0xA6, 0xC8, 0xFF));
            return c;
        }

        static void Save(Canvas c, string file)
        {
            c.Measure(new Size(W, H));
            c.Arrange(new Rect(0, 0, W, H));
            c.UpdateLayout();
            var rtb = new RenderTargetBitmap((int)(W * 1.5), (int)(H * 1.5), 144, 144, PixelFormats.Pbgra32);
            rtb.Render(c);
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(rtb));
            using (var fs = File.Create(file)) enc.Save(fs);
        }

        static void Make(string dir, string lang, bool tr)
        {
            // Örnek açık pencereler (üst bardaki görev adası ve dock noktaları için)
            var wins = new List<AppWin>
            {
                new AppWin { Hwnd = new IntPtr(101), Title = tr ? "Belgeler" : "Documents", Exe = Explorer, Key = Pin.KeyFor(Explorer), IconName = Explorer },
                new AppWin { Hwnd = new IntPtr(102), Title = "Microsoft Edge", Exe = Edge, Key = Pin.KeyFor(Edge), IconName = Edge },
                new AppWin { Hwnd = new IntPtr(103), Title = tr ? "notlar.txt - Not Defteri" : "notes.txt - Notepad", Exe = Sys("notepad.exe"), Key = Pin.KeyFor(Sys("notepad.exe")), IconName = Sys("notepad.exe") }
            };
            Media.Demo(tr ? "Sakin bir akşam" : "Evening calm", "OCA Radio");

            var top = new TopBar(); App.Top = top;
            top.UpdateTasks(wins, wins[1].Hwnd);
            top.UpdateSystem();
            top.Tick();
            var dock = new Dock(); App.DockBar = dock;
            dock.Rebuild(wins, wins[1].Hwnd);
            var wm = new Widgets(); App.Widgets = wm;

            var weather = new Widget(wm, "hava") { Cols = 3, Rows = 2, ColorKey = "mavi" };
            var days = new string[6]; var codes = new[] { 2, 3, 61, 1, 0, 2 }; var max = new[] { 16.0, 14, 11, 15, 18, 17 }; var min = new[] { 9.0, 8, 7, 8, 10, 11 };
            for (int i = 0; i < 6; i++) days[i] = DateTime.Today.AddDays(i).ToString("yyyy-MM-dd");
            weather.AsWeather.Demo(tr ? "İstanbul" : "Istanbul", tr ? "Türkiye" : "Türkiye", 15, 13, 64, 11, 2, days, codes, max, min);
            weather.Build();
            var cal = new Widget(wm, "takvim") { Cols = 2, Rows = 2, ColorKey = "lavanta" }; cal.Build();
            var note = new Widget(wm, "not") { Cols = 2, Rows = 2, ColorKey = "limon", Extra = "demo" }; note.Build();

            var start = new StartMenu(); App.Start = start;
            var startEl = start.DemoContent();

            // ---- 1) masaüstü: üst bar, dock, widget'lar ----
            var c1 = Backdrop();
            var left = Take(top.LeftW); var center = Take(top.CenterW); var right = Take(top.RightW); var dk = Take(dock.W);
            Size sl = Measure(left), sc = Measure(center), sr = Measure(right), sd = Measure(dk);
            double barY = TopBar.TopGap - TopBar.Inset;
            Put(c1, left, 12 - TopBar.Inset, barY);
            Put(c1, center, (W - sc.Width) / 2, barY);
            Put(c1, right, W - 12 + TopBar.Inset - sr.Width, barY);
            Put(c1, dk, (W - sd.Width) / 2, H - Dock.BottomGap - Dock.PillH - Dock.Inset);
            var we = Take(weather.Win); we.Width = 3 * Widget.CellW; we.Height = 2 * Widget.CellH;
            var ce = Take(cal.Win); ce.Width = 2 * Widget.CellW; ce.Height = 2 * Widget.CellH;
            var ne = Take(note.Win); ne.Width = 2 * Widget.CellW; ne.Height = 2 * Widget.CellH;
            Put(c1, we, 28, 76);
            Put(c1, ce, W - 2 * Widget.CellW - 28, 76);
            Put(c1, ne, W - 2 * Widget.CellW - 28, 76 + 2 * Widget.CellH + 4);
            Save(c1, Path.Combine(dir, "desktop-" + lang + ".png"));

            // ---- 2) Başlat menüsü ----
            c1.Children.Clear();
            var c2 = Backdrop();
            Put(c2, left, 12 - TopBar.Inset, barY);
            Put(c2, center, (W - sc.Width) / 2, barY);
            Put(c2, right, W - 12 + TopBar.Inset - sr.Width, barY);
            Put(c2, dk, (W - sd.Width) / 2, H - Dock.BottomGap - Dock.PillH - Dock.Inset);
            startEl.Width = StartMenu.Wd + 2 * StartMenu.Inset; startEl.Height = StartMenu.Ht + 2 * StartMenu.Inset;
            Put(c2, startEl, (W - startEl.Width) / 2, H - Dock.BottomGap - Dock.PillH - 22 - StartMenu.Ht - StartMenu.Inset);
            Save(c2, Path.Combine(dir, "start-" + lang + ".png"));
        }
    }
}
