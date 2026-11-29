// OCA: Windows'un hızlı ayarlar / bildirim panellerini alt yerine sağ üstte, adanın altında aç.
// Bu paneller ShellHost / ShellExperienceHost içindeki "immersive" pencerelerdir; EnumWindows onları atlar,
// FindWindowEx ile bulunurlar. Pencere ekranın sağında boylu boyunca durur, içerik pencerenin altına yaslıdır.
// Açılış: panel önce ekranın üstünde görünmeyen yerde bekletilir (Windows'un kendi aşağıdan-yukarı animasyonu
// orada biter). Sonra içeriğin pencere içindeki yeri PrintWindow ile panelin kendi görüntüsünden ölçülür
// (arkadaki pencereden bağımsız; UI Automation bu panellerin içini göstermiyor) ve panel, adanın alt çizgisinin
// üstü kırpılarak (SetWindowRgn) adanın altından aşağı doğru açılır. Açık kaldığı sürece içerik boyu değişirse
// (ör. müzik kartı, Wi-Fi listesi) yeniden hizalanır.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Threading;
using Bmp = System.Drawing.Bitmap;

namespace OCA
{
    public static class Flyouts
    {
        class Panel
        {
            public IntPtr H;
            public string Cls;
            public bool Open, Animating;
            public int WantTop = int.MinValue;   // pencereyi koyduğumuz üst konum
            public int Top = -1, Bottom = -1;    // içeriğin pencere içindeki yeri (ölçülen)
            public DateTime NextMeasure;
        }

        static readonly Dictionary<IntPtr, Panel> panels = new Dictionary<IntPtr, Panel>();
        static readonly HashSet<string> logged = new HashSet<string>();
        static HashSet<uint> hostPids = new HashSet<uint>();
        static DateTime nextScan = DateTime.MinValue, fastUntil = DateTime.MinValue;

        const int HoldMs = 260, SlideMs = 210;

        [DllImport("user32.dll")] static extern int SetWindowRgn(IntPtr h, IntPtr rgn, bool redraw);
        [DllImport("gdi32.dll")] static extern IntPtr CreateRectRgn(int l, int t, int r, int b);
        [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr h, IntPtr hdc, uint flags);

        public static bool AnyOpen { get { return panels.Values.Any(p => p.Open); } }

        static byte downKey;
        static bool downWasOpen;

        static byte KeyOf(string cls) { return cls == "ControlCenterWindow" ? (byte)0x41 : (byte)0x4E; }

        // Ada düğmesine basıldığı an (bırakmadan önce) bu düğmenin paneli açık mıydı?
        // Panel dışarı tıklanınca kendiliğinden kapanır; bırakınca Win+A/N göndermek onu yeniden açardı.
        public static void NoteDown(byte key)
        {
            downKey = key;
            downWasOpen = panels.Values.Any(p => p.Open && KeyOf(p.Cls) == key);
            App.Log("Panel dugme basildi: " + (char)key + " acikti=" + downWasOpen + " | " + string.Join(", ", panels.Values.Where(p => N.IsWindowVisible(p.H)).Select(p => p.Cls + (p.Open ? " acik" : " kapali")).ToArray()));
        }

        // key: 0x41 = A (hızlı ayarlar), 0x4E = N (bildirimler). Panel açıkken basıldıysa kapatır.
        public static void Open(byte key)
        {
            if (downWasOpen && downKey == key)
            {
                downWasOpen = false;
                // Açık paneli yukarı toplanarak kapat (içerik zaten gittiyse yeniden açmamak için kısayol gönderilmez)
                foreach (var p in panels.Values.ToList())
                {
                    if (!p.Open || KeyOf(p.Cls) != key) continue;
                    BeginClose(p, true, key);
                    break;
                }
                return;
            }
            downWasOpen = false;
            App.Log("Panel ac: " + (char)key);
            Track();
            // Açmadan önce bu paneli görünmez yap: Windows onu önce kendi yerinde (altta) gösterip oradan kaydırıyor;
            // boş bölgeyle o kare hiç görünmez, panel yalnızca bizim adanın altından açılışımızla belirir.
            foreach (var p in panels.Values) if (KeyOf(p.Cls) == key && !p.Animating) Blank(p.H);
            N.Keys(N.VK_LWIN, key);
        }

        static void Blank(IntPtr h) { SetWindowRgn(h, CreateRectRgn(0, 0, 0, 0), true); }

        // Panel birazdan açılacak (ada düğmesi ya da klavyeden Win+A / Win+N): kısa süre sık tara
        public static void Track()
        {
            EnsureHook();
            fastUntil = DateTime.Now.AddSeconds(3);
            nextScan = DateTime.MinValue;
        }

        // ---------------------------------------------------------------- pencere gösterildi olayı
        delegate void WinEventProc(IntPtr hook, uint ev, IntPtr hwnd, int idObject, int idChild, uint thread, uint time);
        [DllImport("user32.dll")] static extern IntPtr SetWinEventHook(uint min, uint max, IntPtr mod, WinEventProc proc, uint pid, uint tid, uint flags);
        static WinEventProc hookProc;
        static bool hooked;
        static readonly HashSet<uint> locHooked = new HashSet<uint>();

        static void EnsureHook()
        {
            if (hooked) return;
            hooked = true;
            hookProc = OnWinEvent;
            // EVENT_OBJECT_SHOW ve EVENT_OBJECT_UNCLOAKED; WINEVENT_OUTOFCONTEXT | WINEVENT_SKIPOWNPROCESS
            SetWinEventHook(0x8002, 0x8002, IntPtr.Zero, hookProc, 0, 0, 0x0002);
            SetWinEventHook(0x8018, 0x8018, IntPtr.Zero, hookProc, 0, 0, 0x0002);
            fgProc = OnForeground;
            SetWinEventHook(0x0003, 0x0003, IntPtr.Zero, fgProc, 0, 0, 0x0002);   // EVENT_SYSTEM_FOREGROUND
        }

        static void OnWinEvent(IntPtr hook, uint ev, IntPtr hwnd, int idObject, int idChild, uint thread, uint time)
        {
            try
            {
                if (idObject != 0 || idChild != 0 || hwnd == IntPtr.Zero) return;
                if (!hostPids.Contains(N.PidOf(hwnd))) return;
                Panel p;
                if (!panels.TryGetValue(hwnd, out p))
                {
                    string cls = N.ClassOf(hwnd) ?? "";
                    if (Skip(cls) || Owned(hwnd)) return;
                    p = new Panel { H = hwnd, Cls = cls };
                    panels[hwnd] = p;
                }
                Check(p, N.GetSystemMetrics(0));
            }
            catch { }
        }

        // Panel olmayan yardımcı pencereler. DesktopWindowContentBridge: panelin içeriğini taşıyan ara pencere;
        // Windows onu ana panel penceresiyle birlikte kendisi taşır, ona ayrıca dokunulursa panelin içi boş kalır.
        static bool Skip(string cls)
        {
            return cls == "IME" || cls == "WorkerW" || cls.StartsWith("SystemSettingsHandler")
                || cls.StartsWith("Windows.UI.Composition.") || cls.StartsWith("Windows.UI.Input.")
                || cls.StartsWith("Xaml_WindowedPopup");   // panelin içindeki açılır menüler
        }

        [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h, uint cmd);
        static bool Owned(IntPtr h) { return GetWindow(h, 4) != IntPtr.Zero; }   // GW_OWNER

        static void Scan()
        {
            var pids = new HashSet<uint>();
            foreach (var name in new[] { "ShellHost", "ShellExperienceHost" })
                foreach (var p in Process.GetProcessesByName(name)) { pids.Add((uint)p.Id); p.Dispose(); }
            hostPids = pids;
            // Bu süreçlerdeki pencere konum değişikliklerini anında duy (Windows paneli yerine çektiği an yakalamak için)
            foreach (var pid in pids)
                if (locHooked.Add(pid)) SetWinEventHook(0x800B, 0x800B, IntPtr.Zero, hookProc, pid, 0, 0x0000);   // EVENT_OBJECT_LOCATIONCHANGE
            var seen = new HashSet<IntPtr>();
            IntPtr h = IntPtr.Zero;
            while ((h = N.FindWindowEx(IntPtr.Zero, h, null, null)) != IntPtr.Zero)
            {
                if (!pids.Contains(N.PidOf(h))) continue;
                string cls = N.ClassOf(h) ?? "";
                if (Skip(cls) || Owned(h)) continue;
                seen.Add(h);
                if (!panels.ContainsKey(h)) panels[h] = new Panel { H = h, Cls = cls };
            }
            foreach (var k in panels.Keys.Where(k => !seen.Contains(k)).ToList()) panels.Remove(k);
        }

        public static void Tick()
        {
            EnsureHook();
            var now = DateTime.Now;
            if (now >= nextScan)
            {
                Scan();
                nextScan = now.AddMilliseconds(now < fastUntil ? 90 : 400);
            }
            int sw = N.GetSystemMetrics(0);
            foreach (var p in panels.Values.ToList()) Check(p, sw);
        }

        // Paneli denetle; açıksa true
        // Paneli denetle; içerik gösteriyorsa (açıksa) true.
        // Windows kapanışta pencereyi her zaman gizlemiyor, bazen yalnızca içini boşaltıyor; yeniden açarken de pencereyi
        // kendi yerine (sağ alta yaslı) geri çekiyor. Bu yüzden açılış = "pencere görünür oldu ya da Windows onu yerine çekti",
        // kapanış = "pencere gizlendi ya da panelin kendi görüntüsünde içerik kalmadı".
        static bool Check(Panel p, int sw)
        {
            RECT r;
            if (!N.IsWindowVisible(p.H) || N.Cloaked(p.H) || !N.GetWindowRect(p.H, out r))
            {
                if (p.Open) App.Log("Panel kapandi (gizlendi): " + p.Cls);
                p.Open = false; p.WantTop = int.MinValue; return false;
            }
            int w = r.Right - r.Left, ht = r.Bottom - r.Top;
            if (w < 200 || ht < 200 || w > sw * 0.9) { p.Open = false; return false; }
            if (p.Animating) return true;
            bool placedByWindows = p.WantTop == int.MinValue || Math.Abs(r.Top - p.WantTop) > 2;
            if (placedByWindows)
            {
                if (p.Open) { App.Log("Panel acikken yerinden oynadi: " + p.Cls + " ust=" + r.Top); Move(p, r, p.WantTop); return true; }   // açıkken yerinden oynattı: geri koy
                // (Yeniden) açılış: tamamen ekranın üstüne al; Windows'un animasyonu orada bitsin, sonra aşağı kaydır
                p.Open = true;
                App.Log("Panel acildi: " + p.Cls + " ust=" + r.Top);
                if (logged.Add(p.Cls)) App.Log("Panel: " + p.Cls + " konum=" + r.Left + "," + r.Top + "," + r.Right + "," + r.Bottom);
                Blank(p.H);   // klavyeyle açılışta da altta görünmesin; kaydırma başlayınca bölge yeniden kurulur
                Move(p, r, -ht - 8);
                SlideIn(p, sw);
                return true;
            }
            if (!p.Open) return false;
            // Açıkken: kapandı mı, içerik boyu değişti mi (müzik kartı, alt sayfa)?
            if (DateTime.Now >= p.NextMeasure)
            {
                p.NextMeasure = DateTime.Now.AddMilliseconds(500);
                int t, b;
                if (!Measure(p.H, out t, out b)) { App.Log("Panel kapandi (icerik yok): " + p.Cls); p.Open = false; return false; }
                if (Math.Abs(t - p.Top) > 3)
                {
                    p.Top = t; p.Bottom = b;
                    Move(p, r, Target(sw) - t);
                    ClipToContent(p, w, ht);
                }
            }
            return true;
        }

        // Bekle, içeriği ölç, sonra adanın alt çizgisinin üstünü kırparak aşağı doğru aç (yavaşlayarak dur)
        static void SlideIn(Panel p, int sw)
        {
            p.Animating = true;
            int target = Target(sw);
            int from = 0, to = 0;
            DateTime start = DateTime.Now.AddMilliseconds(HoldMs);
            bool started = false;
            int tries = 0;
            var t = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(8) };
            t.Tick += delegate
            {
                RECT r;
                if (!N.IsWindowVisible(p.H) || !N.GetWindowRect(p.H, out r)) { t.Stop(); p.Animating = false; SetWindowRgn(p.H, IntPtr.Zero, true); return; }
                int w = r.Right - r.Left, ht = r.Bottom - r.Top;
                int hidden = -ht - 8;
                double e = (DateTime.Now - start).TotalMilliseconds / SlideMs;
                if (e < 0) { if (Math.Abs(r.Top - hidden) > 2) Move(p, r, hidden); return; }
                if (!started)
                {
                    int ct, cb;
                    // Panel şu an ekranın üstünde (görünmez yerde): ölçüm için bölgeyi bir an aç, ölçünce hemen kes
                    SetWindowRgn(p.H, IntPtr.Zero, false);
                    bool measured = Measure(p.H, out ct, out cb);
                    if (!measured) Blank(p.H);
                    if (!measured)
                    {
                        // İçerik henüz çizilmedi: biraz daha bekle; hiç gelmezse bu bir açılış değildi, gizli kalsın
                        if (++tries <= 5) { start = DateTime.Now.AddMilliseconds(80); return; }
                        t.Stop(); p.Animating = false; p.Open = false;
                        return;
                    }
                    started = true;
                    p.Top = ct; p.Bottom = cb;
                    if (logged.Add(p.Cls + "|olcum")) App.Log("Panel icerik: " + p.Cls + " " + p.Top + ".." + p.Bottom + " / " + ht);
                    from = target - p.Bottom - 1; to = target - p.Top;
                    p.NextMeasure = DateTime.Now.AddMilliseconds(SlideMs + 400);
                }
                if (e > 1) e = 1;
                double k = 1 - Math.Pow(1 - e, 3);
                int top = (int)Math.Round(from + (to - from) * k);
                // Adanın alt çizgisinin üstünde kalan kısmı gizle
                SetWindowRgn(p.H, CreateRectRgn(0, Math.Max(0, target - 1 - top), w, ht), true);
                Move(p, r, top);
                if (e >= 1)
                {
                    t.Stop();
                    ClipToContent(p, w, ht);
                    p.Animating = false;
                }
            };
            t.Start();
        }

        // Panel açıkken penceresinin saydam görünen kısmı da tıklamaları yutar ve üstteki adayı (düğmeleri) kapatır.
        // Pencere bölgesini içerikle sınırla: içerik üstündeki kısım hem görünmez hem tıklanmaz olur.
        static void ClipToContent(Panel p, int w, int ht)
        {
            if (p.Top < 0) { SetWindowRgn(p.H, IntPtr.Zero, true); return; }
            SetWindowRgn(p.H, CreateRectRgn(0, Math.Max(0, p.Top - 1), w, ht), true);
        }

        static void Move(Panel p, RECT r, int top)
        {
            N.SetWindowPos(p.H, IntPtr.Zero, r.Left, top, 0, 0, N.SWP_NOSIZE | N.SWP_NOZORDER | N.SWP_NOACTIVATE);
            p.WantTop = top;
        }

        // İçeriğin üst kenarının ekranda olması gereken yer: adanın hemen altı
        static int Target(int sw)
        {
            double s = sw / System.Windows.SystemParameters.PrimaryScreenWidth;
            return (int)Math.Round((TopBar.TopGap + TopBar.PillH + 6) * s);
        }

        // Panelin kendi görüntüsü (PrintWindow, tam içerik); saydam kısımlar siyah gelir
        static int[] Grab(IntPtr h, out int w, out int ht)
        {
            w = ht = 0;
            RECT r;
            if (!N.GetWindowRect(h, out r)) return null;
            w = r.Right - r.Left; ht = r.Bottom - r.Top;
            if (w <= 0 || ht <= 0 || w > 4000 || ht > 4000) return null;
            try
            {
                using (var bmp = new Bmp(w, ht, System.Drawing.Imaging.PixelFormat.Format32bppRgb))
                {
                    bool ok;
                    using (var g = System.Drawing.Graphics.FromImage(bmp))
                    {
                        g.Clear(System.Drawing.Color.Black);
                        IntPtr dc = g.GetHdc();
                        ok = PrintWindow(h, dc, 2);   // PW_RENDERFULLCONTENT
                        g.ReleaseHdc(dc);
                    }
                    if (!ok) return null;
                    var data = bmp.LockBits(new System.Drawing.Rectangle(0, 0, w, ht), System.Drawing.Imaging.ImageLockMode.ReadOnly, System.Drawing.Imaging.PixelFormat.Format32bppRgb);
                    var pix = new int[w * ht];
                    Marshal.Copy(data.Scan0, pix, 0, pix.Length);
                    bmp.UnlockBits(data);
                    return pix;
                }
            }
            catch { return null; }
        }

        // İçeriğin pencere içindeki üst/alt satırı: satırın en az yarısı siyah değilse o satır içeriktir
        static bool Rows(int[] pix, int w, int ht, out int top, out int bottom)
        {
            top = bottom = -1;
            if (pix == null) return false;
            int samples = 0;
            for (int x = 2; x < w; x += 4) samples++;
            for (int y = 0; y < ht; y++)
            {
                int n = 0, row = y * w;
                for (int x = 2; x < w; x += 4)
                {
                    int c = pix[row + x];
                    if (((c >> 16) & 255) + ((c >> 8) & 255) + (c & 255) > 30) n++;
                }
                if (n * 2 >= samples) { if (top < 0) top = y; bottom = y; }
            }
            return top >= 0 && bottom - top >= 80;
        }

        static bool Measure(IntPtr h, out int top, out int bottom)
        {
            int w, ht;
            return Rows(Grab(h, out w, out ht), w, ht, out top, out bottom);
        }

        // ---------------------------------------------------------------- kapanış: açılışın tersi
        // Panel kapanmaya başlayınca görüntüsü alınır, gerçek panel hemen ekran dışına gizlenir (Windows'un kendi
        // kapanış animasyonu orada oynar) ve görüntü adanın alt çizgisinin altına doğru yukarı toplanır.
        const int CloseMs = 190;
        static ShellWindow closeWin;
        static System.Windows.Controls.Canvas closeCanvas;
        static System.Windows.Controls.Image closeImg;

        static void BeginClose(Panel p, bool sendKey, byte key)
        {
            if (p.Animating) return;
            RECT r;
            if (!N.GetWindowRect(p.H, out r)) return;
            int w, ht, top, bottom;
            int[] pix = Grab(p.H, out w, out ht);
            p.Open = false;
            if (!Rows(pix, w, ht, out top, out bottom))
            {
                // İçerik zaten gitmiş: Windows kapatmış; kısayol göndermek onu yeniden açardı
                return;
            }
            App.Log("Panel kapaniyor: " + p.Cls);
            int sw = N.GetSystemMetrics(0);
            int target = Target(sw);
            int screenTop = r.Top + top;   // içeriğin şu anki ekran üstü (normalde adanın altı)
            int hgt = bottom - top + 1;
            var crop = new int[w * hgt];
            Array.Copy(pix, top * w, crop, 0, crop.Length);
            for (int i = 0; i < crop.Length; i++)
            {
                int c = crop[i];
                crop[i] = (((c >> 16) & 255) + ((c >> 8) & 255) + (c & 255)) <= 6 ? 0 : (int)(0xFF000000u | (uint)(c & 0xFFFFFF));
            }
            var img = System.Windows.Media.Imaging.BitmapSource.Create(w, hgt, 96, 96, System.Windows.Media.PixelFormats.Bgra32, null, crop, w * 4);
            img.Freeze();

            double s = sw / System.Windows.SystemParameters.PrimaryScreenWidth;
            if (closeWin == null)
            {
                closeWin = new ShellWindow(true, true);
                closeWin.IsHitTestVisible = false;
                closeWin.Left = 0; closeWin.Top = 0;
                closeWin.Width = System.Windows.SystemParameters.PrimaryScreenWidth;
                closeWin.Height = System.Windows.SystemParameters.PrimaryScreenHeight;
                closeCanvas = new System.Windows.Controls.Canvas();
                closeImg = new System.Windows.Controls.Image { Stretch = System.Windows.Media.Stretch.Fill };
                closeCanvas.Children.Add(closeImg);
                closeWin.Content = closeCanvas;
                closeWin.SourceInitialized += delegate
                {
                    long ex = N.GetWindowLongPtr(closeWin.Handle, -20).ToInt64();
                    N.SetWindowLongPtr(closeWin.Handle, -20, new IntPtr(ex | 0x20 | 0x80000));   // tıklamalar geçsin
                };
            }
            double W = w / s, H = hgt / s, top0 = screenTop / s, clipTop = (target - 1) / s;
            closeImg.Source = img;
            closeImg.Width = W; closeImg.Height = H;
            closeImg.Clip = new System.Windows.Media.RectangleGeometry(new System.Windows.Rect(0, 0, W, H), 8 / s, 8 / s);
            System.Windows.Controls.Canvas.SetLeft(closeImg, r.Left / s);
            System.Windows.Controls.Canvas.SetTop(closeImg, top0);
            closeCanvas.Clip = new System.Windows.Media.RectangleGeometry(new System.Windows.Rect(0, clipTop, closeWin.Width, closeWin.Height));
            closeWin.Show();

            p.Animating = true;
            DateTime start = DateTime.Now.AddMilliseconds(16);
            bool hidReal = false;
            var t = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(8) };
            t.Tick += delegate
            {
                if (!hidReal)
                {
                    // Görüntü ekrandayken gerçek paneli gizle, sonra kapat
                    hidReal = true;
                    RECT r2;
                    // Bölgeyi KALDIRMA, boşalt: Windows kapatırken paneli kendi yerine (alta) çekip çıkış animasyonunu
                    // orada oynatıyor; boş bölgeyle bu hiç görünmez. Sonraki açılışta kaydırma bölgeyi yeniden kurar.
                    if (N.GetWindowRect(p.H, out r2)) { Blank(p.H); Move(p, r2, -ht - 8); }
                    if (sendKey) N.Keys(N.VK_LWIN, key);
                }
                double e = (DateTime.Now - start).TotalMilliseconds / CloseMs;
                if (e < 0) return;
                if (e > 1) e = 1;
                double k = e * e;   // hızlanarak yukarı
                System.Windows.Controls.Canvas.SetTop(closeImg, top0 - (top0 - clipTop + H) * k);
                if (e >= 1)
                {
                    t.Stop();
                    closeWin.Hide();
                    closeImg.Source = null;
                    p.Animating = false;
                }
            };
            t.Start();
        }

        // Odak panelden başka bir yere geçti: panel kapanıyor
        static IntPtr lastFg;
        static WinEventProc fgProc;

        static void OnForeground(IntPtr hook, uint ev, IntPtr hwnd, int idObject, int idChild, uint thread, uint time)
        {
            try
            {
                IntPtr prev = lastFg;
                lastFg = hwnd;
                if (prev == IntPtr.Zero || prev == hwnd) return;
                if (!hostPids.Contains(N.PidOf(prev)) || hostPids.Contains(N.PidOf(hwnd))) return;
                foreach (var p in panels.Values.ToList())
                    if (p.Open && !p.Animating) BeginClose(p, false, 0);
            }
            catch { }
        }
    }
}
