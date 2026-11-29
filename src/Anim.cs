// OCA: pencere küçültme / geri açma animasyonu üst bara doğru.
// Windows bu animasyonu görev çubuğuna (gizli olduğu için alta) doğru yapar ve yönü değiştirilemez.
// Bu yüzden kabuk çalışırken Windows'un kendi küçült/büyüt animasyonu yalnızca bellekte kapatılır (diske yazılmaz,
// kabuk kapanınca eski hâline döner) ve yerine pencerenin DWM canlı görüntüsüyle (thumbnail) kendi animasyonumuz
// oynatılır: küçültünce pencere üst bardaki simgesine doğru küçülür; simgeden açınca oradan aşağı doğru büyür.
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Threading;

namespace OCA
{
    public static class WinAnim
    {
        [StructLayout(LayoutKind.Sequential)] struct ANIMATIONINFO { public int cbSize; public int iMinAnimate; }
        [DllImport("user32.dll")] static extern bool SystemParametersInfo(uint action, uint param, ref ANIMATIONINFO info, uint winIni);

        [StructLayout(LayoutKind.Sequential)]
        struct THUMBPROPS
        {
            public uint dwFlags;
            public RECT rcDestination;
            public RECT rcSource;
            public byte opacity;
            [MarshalAs(UnmanagedType.Bool)] public bool fVisible;
            [MarshalAs(UnmanagedType.Bool)] public bool fSourceClientAreaOnly;
        }
        [DllImport("dwmapi.dll")] static extern int DwmRegisterThumbnail(IntPtr dest, IntPtr src, out IntPtr thumb);
        [DllImport("dwmapi.dll")] static extern int DwmUnregisterThumbnail(IntPtr thumb);
        [DllImport("dwmapi.dll")] static extern int DwmUpdateThumbnailProperties(IntPtr thumb, ref THUMBPROPS p);

        [StructLayout(LayoutKind.Sequential)]
        struct WINDOWPLACEMENT { public int length, flags, showCmd; public POINT min, max; public RECT normal; }
        [DllImport("user32.dll")] static extern bool GetWindowPlacement(IntPtr h, ref WINDOWPLACEMENT p);

        delegate void WinEventProc(IntPtr hook, uint ev, IntPtr hwnd, int idObject, int idChild, uint thread, uint time);
        [DllImport("user32.dll")] static extern IntPtr SetWinEventHook(uint min, uint max, IntPtr mod, WinEventProc proc, uint pid, uint tid, uint flags);

        const int MinMs = 230, RestoreMs = 260;
        static int savedMinAnimate = -1;
        static bool announced;
        static WinEventProc hookProc;
        static ShellWindow overlay;
        static readonly Dictionary<IntPtr, RECT> lastRect = new Dictionary<IntPtr, RECT>();
        static readonly HashSet<IntPtr> taskWins = new HashSet<IntPtr>();
        static readonly HashSet<IntPtr> busy = new HashSet<IntPtr>();

        public static void Init()
        {
            try
            {
                // Kullanıcının asıl tercihi kayıt defterinde (biz oraya hiç yazmıyoruz); kapanışta bu değere dönülür.
                // Bellekteki değer güvenilir değil: uzak masaüstü programları (ör. AnyDesk) onu geçici olarak değiştirir.
                using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Control Panel\Desktop\WindowMetrics"))
                {
                    int v;
                    savedMinAnimate = k != null && int.TryParse(Convert.ToString(k.GetValue("MinAnimate", "1")), out v) ? v : 1;
                }
                Enforce();
            }
            catch { }
            hookProc = OnWinEvent;
            SetWinEventHook(0x0016, 0x0016, IntPtr.Zero, hookProc, 0, 0, 0x0002);   // EVENT_SYSTEM_MINIMIZESTART
        }

        // Kabuk kapanırken Windows animasyonunu eski hâline getir
        public static void Restore()
        {
            try
            {
                if (savedMinAnimate > 0)
                {
                    var ai = new ANIMATIONINFO { cbSize = 8, iMinAnimate = savedMinAnimate };
                    SystemParametersInfo(0x0049, 8, ref ai, 0x2);   // SPIF_SENDCHANGE: pencere yöneticisi de duysun (diske yazılmaz)
                }
            }
            catch { }
        }

        // Windows'un kendi küçült/büyüt animasyonu kapalı kalsın (başka bir program açarsa yeniden kapat)
        public static void Enforce()
        {
            try
            {
                var ai = new ANIMATIONINFO { cbSize = 8 };
                if (SystemParametersInfo(0x0048, 8, ref ai, 0) && (ai.iMinAnimate != 0 || !announced))   // SPI_GETANIMATION
                {
                    ai.iMinAnimate = 0;
                    // SPI_SETANIMATION: diske yazılmaz (kabuk kapanınca eski hâline döner) ama SPIF_SENDCHANGE ile duyurulur.
                    // Duyurulmazsa pencere yöneticisi (DWM) eski değeri kullanıp pencere açılışında/geçişlerinde kendi
                    // yakınlaştırma animasyonunu oynatıyordu (pencere bir an boşluklu açılıp yerine oturuyordu).
                    SystemParametersInfo(0x0049, 8, ref ai, 0x2);
                    announced = true;
                }
            }
            catch { }
        }

        // Windows'un pencere yöneticisi (DWM) kendi küçült/büyüt geçişini, bellekteki animasyon ayarına rağmen
        // başlatabiliyor (ilk karesi pencerenin yerinde bir an küçülmesi = "yeniden ölçeklenme"). Her uygulama
        // penceresinde DWM geçişlerini doğrudan kapat; kabuktan çıkınca geri aç.
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int a, ref int v, int s);
        static readonly HashSet<IntPtr> noTransitions = new HashSet<IntPtr>();

        static void NoTransitions(IntPtr h)
        {
            if (!noTransitions.Add(h)) return;
            int v = 1;
            DwmSetWindowAttribute(h, 3, ref v, 4);   // DWMWA_TRANSITIONS_FORCEDISABLED
        }

        public static void RestoreTransitions()
        {
            foreach (var h in noTransitions) { if (!N.IsWindow(h)) continue; int v = 0; DwmSetWindowAttribute(h, 3, ref v, 4); }
            noTransitions.Clear();
        }

        // Pencerelerin son (küçültülmemiş) yerini hatırla; animasyonun başlangıç/bitiş yeri
        public static void Track(List<AppWin> wins)
        {
            taskWins.Clear();
            if (noTransitions.Count > 400) noTransitions.RemoveWhere(h => !N.IsWindow(h));
            foreach (var w in wins)
            {
                taskWins.Add(w.Hwnd);
                NoTransitions(w.Hwnd);
                if (w.Minimized || busy.Contains(w.Hwnd)) continue;
                RECT r, f;
                if (N.GetWindowRect(w.Hwnd, out r) && r.Right - r.Left > 40 && r.Bottom - r.Top > 40 && r.Left > -20000)
                {
                    lastRect[w.Hwnd] = r;
                    // Görünen çerçeve (Windows 11'de dış dikdörtgen her yanda ~7-8 piksellik görünmez kenar kadar büyüktür)
                    if (N.DwmGetWindowAttribute(w.Hwnd, 9, out f, 16) == 0 && f.Right - f.Left > 40)
                    {
                        lastFrame[w.Hwnd] = f;
                        // Normal (büyütülmemiş) pencereden görünmez kenar paylarını öğren
                        if (!N.IsZoomed(w.Hwnd) && f.Left > r.Left && f.Left - r.Left < 20)
                        { padL = f.Left - r.Left; padT = f.Top - r.Top; padR = r.Right - f.Right; padB = r.Bottom - f.Bottom; }
                    }
                    else lastFrame[w.Hwnd] = r;
                }
            }
            if (lastRect.Count > 200)
                foreach (var k in new List<IntPtr>(lastRect.Keys)) if (!taskWins.Contains(k)) { lastRect.Remove(k); lastFrame.Remove(k); }
        }

        static readonly Dictionary<IntPtr, RECT> lastFrame = new Dictionary<IntPtr, RECT>();
        static int padL = 7, padT = 0, padR = 7, padB = 7;   // ölçülünce güncellenir

        // Dış dikdörtgenden görünen çerçeve: büyütülmüş pencere ekranı tam kaplar, normal pencerede kenar payları düşülür
        static RECT FrameOf(IntPtr h, RECT wr)
        {
            int sw = N.GetSystemMetrics(0), sh = N.GetSystemMetrics(1);
            if (wr.Left < 0 && wr.Top < 0 && wr.Right > sw && wr.Bottom > sh) return new RECT { Left = 0, Top = 0, Right = sw, Bottom = sh };
            return new RECT { Left = wr.Left + padL, Top = wr.Top + padT, Right = wr.Right - padR, Bottom = wr.Bottom - padB };
        }
        [StructLayout(LayoutKind.Sequential)] struct SIZE { public int cx, cy; }
        [DllImport("dwmapi.dll")] static extern int DwmQueryThumbnailSourceSize(IntPtr thumb, out SIZE s);
        static int animLogs;

        static void OnWinEvent(IntPtr hook, uint ev, IntPtr hwnd, int idObject, int idChild, uint thread, uint time)
        {
            try
            {
                if (idObject != 0 || hwnd == IntPtr.Zero || !taskWins.Contains(hwnd) || busy.Contains(hwnd)) return;
                RECT wr, fr;
                if (!lastRect.TryGetValue(hwnd, out wr)) return;
                if (!lastFrame.TryGetValue(hwnd, out fr)) fr = FrameOf(hwnd, wr);
                RECT chip = App.Top.ChipRect(hwnd);
                // Animasyon pencerenin GÖRÜNEN çerçevesinden başlar: ilk kare gerçek pencereyle birebir örtüşür
                Play(hwnd, fr, Shrunk(fr, chip), MinMs, false, null, wr, fr);
            }
            catch (Exception e) { App.Log("Animasyon: " + e.Message); }
        }

        // Simgeden açılış: önce animasyon, sonunda pencere gerçekten geri açılır. Oynatılamazsa false.
        public static bool RestoreFromChip(IntPtr hwnd, Action done)
        {
            try
            {
                if (busy.Contains(hwnd)) return true;
                RECT wr, fr;
                if (!lastRect.TryGetValue(hwnd, out wr))
                {
                    if (!FromPlacement(hwnd, out wr)) return false;
                    fr = FrameOf(hwnd, wr);   // kabuktan önce küçültülmüş pencere: çerçeveyi ölçülmüş kenar paylarıyla hesapla
                }
                else if (!lastFrame.TryGetValue(hwnd, out fr)) fr = FrameOf(hwnd, wr);
                RECT chip = App.Top.ChipRect(hwnd);
                return Play(hwnd, Shrunk(fr, chip), fr, RestoreMs, true, done, wr, fr);
            }
            catch (Exception e) { App.Log("Animasyon: " + e.Message); return false; }
        }

        static bool FromPlacement(IntPtr hwnd, out RECT r)
        {
            r = new RECT();
            var p = new WINDOWPLACEMENT { length = Marshal.SizeOf(typeof(WINDOWPLACEMENT)) };
            if (!GetWindowPlacement(hwnd, ref p)) return false;
            if ((p.flags & 2) != 0)   // WPF_RESTORETOMAXIMIZED
            {
                int sw = N.GetSystemMetrics(0), sh = N.GetSystemMetrics(1);
                r = new RECT { Left = -8, Top = -8, Right = sw + 8, Bottom = sh + 8 };
            }
            else r = p.normal;
            return r.Right - r.Left > 40 && r.Bottom - r.Top > 40;
        }

        // Simgenin üzerinde, pencerenin en-boy oranında küçük bir dikdörtgen
        static RECT Shrunk(RECT win, RECT chip)
        {
            double ww = win.Right - win.Left, wh = win.Bottom - win.Top;
            double h = Math.Max(10, chip.Bottom - chip.Top), w = h * ww / Math.Max(1, wh);
            double cx = (chip.Left + chip.Right) / 2.0, cy = (chip.Top + chip.Bottom) / 2.0;
            return new RECT { Left = (int)(cx - w / 2), Top = (int)(cy - h / 2), Right = (int)(cx + w / 2), Bottom = (int)(cy + h / 2) };
        }

        // Geri açılışın son karesini sabit resim olarak tutan katman (pencere arkasında kendini çizerken boş/beyaz kare görünmesin)
        static System.Windows.Controls.Image freeze;
        public static bool Freezing;   // donmuş kare ekrandayken dock küçülme animasyonu bekler

        // Yakalama anında üst bar ve dock ekran görüntüsüne girmesin (donmuş karede kopyaları olmasın; canlıları üstte kalır)
        [DllImport("user32.dll")] static extern bool SetWindowDisplayAffinity(IntPtr h, uint a);
        static void BarsInCapture(bool include)
        {
            foreach (var h in App.Bars()) if (h != IntPtr.Zero) SetWindowDisplayAffinity(h, include ? 0u : 0x11u);   // WDA_NONE / WDA_EXCLUDEFROMCAPTURE
        }

        static bool Freeze(RECT r)
        {
            try
            {
                int sw = N.GetSystemMetrics(0), sh = N.GetSystemMetrics(1);
                int l = Math.Max(0, r.Left), t = Math.Max(0, r.Top), rr = Math.Min(sw, r.Right), b = Math.Min(sh, r.Bottom);
                if (rr - l < 20 || b - t < 20) return false;
                using (var bmp = new System.Drawing.Bitmap(rr - l, b - t))
                {
                    using (var g = System.Drawing.Graphics.FromImage(bmp)) g.CopyFromScreen(l, t, 0, 0, bmp.Size);   // ekranda görünen = animasyonun son karesi
                    IntPtr hb = bmp.GetHbitmap();
                    try
                    {
                        var src = System.Windows.Interop.Imaging.CreateBitmapSourceFromHBitmap(hb, IntPtr.Zero, Int32Rect.Empty, System.Windows.Media.Imaging.BitmapSizeOptions.FromEmptyOptions());
                        src.Freeze();
                        freeze.Source = src;
                    }
                    finally { N.DeleteObject(hb); }
                }
                double sc = sw / SystemParameters.PrimaryScreenWidth;
                System.Windows.Controls.Canvas.SetLeft(freeze, l / sc); System.Windows.Controls.Canvas.SetTop(freeze, t / sc);
                freeze.Width = (rr - l) / sc; freeze.Height = (b - t) / sc;
                freeze.Visibility = Visibility.Visible;
                return true;
            }
            catch (Exception e) { App.Log("Animasyon dondurma: " + e.Message); return false; }
        }

        static void Unfreeze() { if (freeze != null) { freeze.Visibility = Visibility.Collapsed; freeze.Source = null; } }

        static void EnsureOverlay()
        {
            if (overlay != null) return;
            overlay = new ShellWindow(true, true);
            var stage = new System.Windows.Controls.Canvas();
            freeze = new System.Windows.Controls.Image { Stretch = System.Windows.Media.Stretch.Fill, Visibility = Visibility.Collapsed };
            stage.Children.Add(freeze);
            overlay.Content = stage;
            overlay.IsHitTestVisible = false;
            overlay.Left = 0; overlay.Top = 0;
            overlay.Width = SystemParameters.PrimaryScreenWidth;
            overlay.Height = SystemParameters.PrimaryScreenHeight;
            overlay.SourceInitialized += delegate
            {
                // Tıklamalar alttaki pencerelere geçsin
                long ex = N.GetWindowLongPtr(overlay.Handle, -20).ToInt64();
                N.SetWindowLongPtr(overlay.Handle, -20, new IntPtr(ex | 0x20 | 0x80000));
            };
        }

        static bool Play(IntPtr src, RECT from, RECT to, int ms, bool growing, Action done, RECT wr, RECT fr)
        {
            EnsureOverlay();
            if (!overlay.IsVisible) overlay.Show();
            App.RaiseBars();   // sabit adalar ve dock animasyon katmanının ÜSTÜNDE kalsın (hiç kaybolmasınlar)
            IntPtr thumb;
            if (DwmRegisterThumbnail(overlay.Handle, src, out thumb) != 0 || thumb == IntPtr.Zero)
            {
                if (done != null) done();
                return false;
            }
            // Küçük resmin kaynağından yalnızca görünen çerçeveyi al: hedef de görünen çerçeve olduğu için ilk/son kare
            // gerçek pencereyle birebir aynı boyda ve yerde olur (yoksa görünmez kenarlar yüzünden bir an ölçeklenmiş görünür)
            // Ölçüm (kayıt): Windows küçük resmin BOYUTUNU görünen çerçeve kadar veriyor, ama kaynağın (0,0) noktası pencerenin
            // DIŞ dikdörtgeninin köşesi. Bu yüzden kaynak = çerçevenin pencere içindeki yeri; yoksa içerik görünmez kenar payı
            // kadar (normal pencerede soldan 7 px, büyütülmüşte soldan+üstten 8 px) kayıyordu.
            SIZE ss;
            RECT srcRect = new RECT();
            bool useSrc = false;
            bool sized = DwmQueryThumbnailSourceSize(thumb, out ss) == 0 && ss.cx > 100 && ss.cy > 100;
            bool framed = fr.Left >= wr.Left && fr.Top >= wr.Top && fr.Right <= wr.Right && fr.Bottom <= wr.Bottom &&
                          (fr.Left != wr.Left || fr.Top != wr.Top || fr.Right != wr.Right || fr.Bottom != wr.Bottom);
            if (framed)
            {
                srcRect = new RECT { Left = fr.Left - wr.Left, Top = fr.Top - wr.Top, Right = fr.Right - wr.Left, Bottom = fr.Bottom - wr.Top };
                useSrc = true;
            }
            else if (sized)
            {
                srcRect = new RECT { Left = 0, Top = 0, Right = ss.cx, Bottom = ss.cy };
                useSrc = true;
            }
            if (animLogs < 30)
            {
                animLogs++;
                Func<RECT, string> rs = q => q.Left + "," + q.Top + "," + q.Right + "," + q.Bottom;
                App.Log("Animasyon " + (growing ? "acilis" : "kucultme") + " [" + N.ClassOf(src) + "]: kucuk resim=" + ss.cx + "x" + ss.cy +
                        " pencere=" + rs(wr) + " cerceve=" + rs(fr) + " kaynak=" + (useSrc ? rs(srcRect) : "tam") + " hedef=" + rs(growing ? to : from) +
                        " zoom=" + N.IsZoomed(src));
            }
            busy.Add(src);
            DateTime start = DateTime.Now;
            bool finished = false;
            var t = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(8) };
            Action<double> frame = delegate(double e)
            {
                // Küçülürken hızlanarak, büyürken yavaşlayarak
                double k = growing ? 1 - Math.Pow(1 - e, 3) : e * e;
                var p = new THUMBPROPS
                {
                    dwFlags = 0x1 | 0x4 | 0x8 | 0x10 | (useSrc ? 0x2u : 0u),
                    rcSource = srcRect,
                    rcDestination = new RECT
                    {
                        Left = (int)Math.Round(from.Left + (to.Left - from.Left) * k),
                        Top = (int)Math.Round(from.Top + (to.Top - from.Top) * k),
                        Right = (int)Math.Round(from.Right + (to.Right - from.Right) * k),
                        Bottom = (int)Math.Round(from.Bottom + (to.Bottom - from.Bottom) * k)
                    },
                    opacity = (byte)Math.Round(255 * (growing ? Math.Min(1, 0.35 + e * 1.3) : Math.Max(0, 1 - Math.Max(0, e - 0.45) / 0.55))),
                    fVisible = true,
                    fSourceClientAreaOnly = false
                };
                DwmUpdateThumbnailProperties(thumb, ref p);
            };
            frame(0);
            t.Tick += delegate
            {
                double e = (DateTime.Now - start).TotalMilliseconds / ms;
                if (e >= 1 && !finished)
                {
                    finished = true;
                    frame(1);
                    t.Stop();
                    Action<int, bool> finish = delegate(int wait, bool unregistered)
                    {
                        var end = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(wait) };
                        end.Tick += delegate
                        {
                            end.Stop();
                            if (!unregistered) DwmUnregisterThumbnail(thumb);
                            busy.Remove(src);
                            if (busy.Count == 0 && overlay != null) { overlay.Hide(); Unfreeze(); }
                            Freezing = false;
                        };
                        end.Start();
                    };
                    if (!growing) { if (done != null) done(); finish(10, false); return; }
                    // Geri açılış: önce son kareyi sabit resim olarak dondur (canlı görüntü pencere geri açılınca bir an boş/beyaz
                    // gösteriyordu = "pırpır"). Pencere bu resmin arkasında geri açılır, kendini çizdikten sonra resim kalkar.
                    Freezing = true;
                    BarsInCapture(false);   // bir sonraki ekran karesinden itibaren adalar yakalamada görünmez (ekranda görünür kalır)
                    var cap = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(34) };
                    cap.Tick += delegate
                    {
                        cap.Stop();
                        bool froze = Freeze(to);
                        BarsInCapture(true);
                        var go = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(froze ? 30 : 1) };
                        go.Tick += delegate
                        {
                            go.Stop();
                            if (froze) DwmUnregisterThumbnail(thumb);
                            if (done != null) done();
                            finish(froze ? 280 : 90, froze);
                        };
                        go.Start();
                    };
                    cap.Start();
                    return;
                }
                if (!finished) frame(Math.Min(1, e));
            };
            t.Start();
            return true;
        }
    }
}
