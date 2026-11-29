// OCA: kendi sistem tepsimiz
// Uygulamalar Shell_NotifyIcon çağırdığında shell32, z sırasında ilk bulduğu "Shell_TrayWnd" penceresine
// WM_COPYDATA gönderir. Biz en üstte gizli bir Shell_TrayWnd açıp bu iletileri okuyoruz ve hepsini
// Windows'un kendi görev çubuğuna aynen iletiyoruz (hiçbir şey bozulmasın diye).
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace OCA
{
    public class TrayIcon
    {
        public IntPtr Hwnd;
        public uint Id, CallbackMsg, Version, Flags;
        public Guid Guid;
        public bool HasGuid, Hidden;
        public string Tip = "";
        public ImageSource Image;
        public uint Pid;
    }

    public static class TrayHost
    {
        delegate IntPtr WndProc(IntPtr h, uint m, IntPtr w, IntPtr l);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct WNDCLASSEX
        {
            public uint cbSize, style; public WndProc lpfnWndProc; public int cbClsExtra, cbWndExtra;
            public IntPtr hInstance, hIcon, hCursor, hbrBackground; public string lpszMenuName, lpszClassName; public IntPtr hIconSm;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct COPYDATASTRUCT { public IntPtr dwData; public int cbData; public IntPtr lpData; }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern ushort RegisterClassEx(ref WNDCLASSEX c);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern IntPtr CreateWindowEx(uint ex, string cls, string name, uint style, int x, int y, int w, int h, IntPtr parent, IntPtr menu, IntPtr inst, IntPtr param);
        [DllImport("user32.dll")] static extern IntPtr DefWindowProc(IntPtr h, uint m, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] static extern bool DestroyWindow(IntPtr h);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern uint RegisterWindowMessage(string s);
        [DllImport("user32.dll")] static extern bool SendNotifyMessage(IntPtr h, uint m, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] static extern bool AllowSetForegroundWindow(uint pid);
        [DllImport("user32.dll")] static extern IntPtr SendMessageTimeout(IntPtr h, uint m, IntPtr w, IntPtr l, uint f, uint t, out IntPtr r);

        const uint WM_COPYDATA = 0x004A;
        static WndProc proc;
        static IntPtr hwnd;
        static uint taskbarCreated;
        public static readonly List<TrayIcon> Icons = new List<TrayIcon>();
        public static event Action Changed;

        public static IntPtr Own { get { return hwnd; } }
        static int messages;

        public static IntPtr ExplorerTray()
        {
            IntPtr h = IntPtr.Zero;
            while ((h = N.FindWindowEx(IntPtr.Zero, h, "Shell_TrayWnd", null)) != IntPtr.Zero)
                if (h != hwnd) return h;
            return IntPtr.Zero;
        }

        public static void Start()
        {
            try
            {
                proc = Proc;
                var wc = new WNDCLASSEX();
                wc.cbSize = (uint)Marshal.SizeOf(typeof(WNDCLASSEX));
                wc.lpfnWndProc = proc;
                wc.hInstance = N.GetModuleHandle(null);
                wc.lpszClassName = "Shell_TrayWnd";
                RegisterClassEx(ref wc);
                hwnd = CreateWindowEx(0x80 | 0x8 /*TOOLWINDOW|TOPMOST*/, "Shell_TrayWnd", "", 0x80000000 /*POPUP*/, 0, 0, 0, 0, IntPtr.Zero, IntPtr.Zero, wc.hInstance, IntPtr.Zero);
                if (hwnd == IntPtr.Zero) { App.Log("Tepsi penceresi acilamadi"); return; }
                taskbarCreated = RegisterWindowMessage("TaskbarCreated");
                KeepOnTop();
                // Uygulamalar simgelerini yeniden eklesin (artık önce bize gelecek)
                SendNotifyMessage(new IntPtr(0xFFFF), taskbarCreated, IntPtr.Zero, IntPtr.Zero);
                App.Log("Tepsi baslatildi");
                var count = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(6) };
                count.Tick += delegate
                {
                    count.Stop();
                    App.Log("Tepsi simgeleri: " + Icons.Count + " (gorunur " + Icons.Count(i => !i.Hidden && i.Image != null) + ", ileti " + messages + ")");
                    if (Icons.Count == 0) Rebroadcast();
                };
                count.Start();
            }
            catch (Exception e) { App.Log("Tepsi hatasi: " + e.Message); }
        }

        // Uygulamalardan simgelerini yeniden göndermelerini iste (tepsi boş kaldıysa)
        public static void Rebroadcast()
        {
            if (hwnd == IntPtr.Zero) return;
            KeepOnTop();
            SendNotifyMessage(new IntPtr(0xFFFF), taskbarCreated, IntPtr.Zero, IntPtr.Zero);
        }

        public static void KeepOnTop()
        {
            if (hwnd != IntPtr.Zero)
                N.SetWindowPos(hwnd, N.HWND_TOPMOST, 0, 0, 0, 0, N.SWP_NOMOVE | N.SWP_NOSIZE | N.SWP_NOACTIVATE);
        }

        public static void Stop()
        {
            if (hwnd == IntPtr.Zero) return;
            DestroyWindow(hwnd);
            hwnd = IntPtr.Zero;
            // Simgeler Windows'un kendi tepsisine dönsün
            SendNotifyMessage(new IntPtr(0xFFFF), taskbarCreated, IntPtr.Zero, IntPtr.Zero);
        }

        static IntPtr Proc(IntPtr h, uint m, IntPtr w, IntPtr l)
        {
            if (m == WM_COPYDATA && l != IntPtr.Zero)
            {
                messages++;
                IntPtr result = Forward(m, w, l);
                try
                {
                    var cds = (COPYDATASTRUCT)Marshal.PtrToStructure(l, typeof(COPYDATASTRUCT));
                    if (cds.dwData.ToInt64() == 1 && cds.cbData >= 964 && cds.lpData != IntPtr.Zero && Handle(cds.lpData))
                        return new IntPtr(1);
                }
                catch (Exception e) { App.Log("Tepsi iletisi: " + e.Message); }
                return result;
            }
            if (m == 0x0001 || m == 0x0081 || m == 0x0083 || m == 0x0002 || m == 0x0082) return DefWindowProc(h, m, w, l);
            // Diğer her şey (uygulama çubuğu istekleri, komutlar) Windows görev çubuğuna gitsin
            if (m >= 0x0400 || m == 0x0111 || m == 0x0112)
            {
                IntPtr ex = ExplorerTray();
                if (ex != IntPtr.Zero) { IntPtr r; SendMessageTimeout(ex, m, w, l, 2, 2000, out r); return r; }
            }
            return DefWindowProc(h, m, w, l);
        }

        static IntPtr Forward(uint m, IntPtr w, IntPtr l)
        {
            IntPtr ex = ExplorerTray();
            if (ex == IntPtr.Zero) return IntPtr.Zero;
            // Kısa bekleme: Windows tepsisi yavaşsa uygulamaların simge isteği bizde zaman aşımına uğramasın
            IntPtr r;
            SendMessageTimeout(ex, m, w, l, 2, 400, out r);
            return r;
        }

        // TRAYNOTIFYDATAW: imza(4) mesaj(4) + NOTIFYICONDATAW32 (tutamaçlar 32 bit)
        static bool Handle(IntPtr p)
        {
            if ((uint)Marshal.ReadInt32(p, 0) != 0x34753423) return false;
            uint msg = (uint)Marshal.ReadInt32(p, 4);
            IntPtr nid = new IntPtr(p.ToInt64() + 8);
            IntPtr hWnd = new IntPtr(Marshal.ReadInt32(nid, 4));
            uint uid = (uint)Marshal.ReadInt32(nid, 8);
            uint flags = (uint)Marshal.ReadInt32(nid, 12);
            uint cb = (uint)Marshal.ReadInt32(nid, 16);
            IntPtr hIcon = new IntPtr(Marshal.ReadInt32(nid, 20));
            string tip = Marshal.PtrToStringUni(new IntPtr(nid.ToInt64() + 24), 128);
            int z = tip.IndexOf('\0'); if (z >= 0) tip = tip.Substring(0, z);
            uint state = (uint)Marshal.ReadInt32(nid, 280);
            uint stateMask = (uint)Marshal.ReadInt32(nid, 284);
            uint version = (uint)Marshal.ReadInt32(nid, 800);
            var gb = new byte[16];
            Marshal.Copy(new IntPtr(nid.ToInt64() + 936), gb, 0, 16);
            var guid = new Guid(gb);
            bool useGuid = (flags & 0x20) != 0 && guid != Guid.Empty;

            TrayIcon icon = Icons.FirstOrDefault(i => useGuid ? (i.HasGuid && i.Guid == guid) : (!i.HasGuid && i.Hwnd == hWnd && i.Id == uid));
            switch (msg)
            {
                case 0: // NIM_ADD
                case 1: // NIM_MODIFY
                    if (icon == null)
                    {
                        if (msg == 1 && !useGuid && Icons.All(i => i.Hwnd != hWnd)) { }
                        icon = new TrayIcon { Hwnd = hWnd, Id = uid, Guid = guid, HasGuid = useGuid, Pid = N.PidOf(hWnd) };
                        Icons.Add(icon);
                    }
                    if (hWnd != IntPtr.Zero) icon.Hwnd = hWnd;
                    if ((flags & 0x1) != 0) icon.CallbackMsg = cb;
                    if ((flags & 0x4) != 0) icon.Tip = tip;
                    if ((flags & 0x8) != 0 && (stateMask & 1) != 0) icon.Hidden = (state & 1) != 0;
                    if ((flags & 0x2) != 0 && hIcon != IntPtr.Zero)
                    {
                        try
                        {
                            var src = Imaging.CreateBitmapSourceFromHIcon(hIcon, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                            src.Freeze();
                            icon.Image = ForLightBackground(src);
                        }
                        catch { }
                    }
                    icon.Flags = flags;
                    break;
                case 2: // NIM_DELETE
                    if (icon != null) Icons.Remove(icon);
                    break;
                case 4: // NIM_SETVERSION
                    if (icon != null) icon.Version = version;
                    break;
                default:
                    return true;
            }
            if (Changed != null) Changed();
            return true;
        }

        // Koyu görev çubuğu için çizilmiş beyaz/açık tek renkli simgeleri açık zeminde görünür yap:
        // renk doygunluğu düşük ve çok açıksa simgeyi koyu yazı rengine boya (saydamlık korunur).
        static ImageSource ForLightBackground(BitmapSource src)
        {
            try
            {
                var b = new FormatConvertedBitmap(src, PixelFormats.Bgra32, null, 0);
                int w = b.PixelWidth, h = b.PixelHeight, stride = w * 4;
                var px = new byte[stride * h];
                b.CopyPixels(px, stride, 0);
                double lum = 0, sat = 0; int n = 0;
                for (int i = 0; i < px.Length; i += 4)
                {
                    if (px[i + 3] < 60) continue;
                    double bl = px[i], g = px[i + 1], r = px[i + 2];
                    double mx = Math.Max(r, Math.Max(g, bl)), mn = Math.Min(r, Math.Min(g, bl));
                    lum += 0.2126 * r + 0.7152 * g + 0.0722 * bl;
                    sat += mx > 0 ? (mx - mn) / mx : 0;
                    n++;
                }
                if (n == 0) return src;
                lum /= n; sat /= n;
                if (lum < 180 || sat > 0.22) return src;
                var ink = Ui.Ink;
                for (int i = 0; i < px.Length; i += 4) { px[i] = ink.B; px[i + 1] = ink.G; px[i + 2] = ink.R; }
                var outp = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgra32, null, px, stride);
                outp.Freeze();
                return outp;
            }
            catch { return src; }
        }

        public static void Purge()
        {
            int n = Icons.RemoveAll(i => !N.IsWindow(i.Hwnd));
            if (n > 0 && Changed != null) Changed();
        }

        // Simgeye tıklandı: uygulamanın kendi iletisini gönder (Windows tepsisinin yaptığı gibi)
        public static void Click(TrayIcon i, bool right, POINT at)
        {
            if (!N.IsWindow(i.Hwnd)) { Purge(); return; }
            AllowSetForegroundWindow(i.Pid);
            const uint WM_LBUTTONDOWN = 0x201, WM_LBUTTONUP = 0x202, WM_RBUTTONDOWN = 0x204, WM_RBUTTONUP = 0x205, WM_CONTEXTMENU = 0x7B, NIN_SELECT = 0x400;
            if (i.Version >= 4)
            {
                IntPtr wp = new IntPtr((at.Y << 16) | (at.X & 0xFFFF));
                Func<uint, IntPtr> lp = ev => new IntPtr((int)((i.Id << 16) | (ev & 0xFFFF)));
                if (right)
                {
                    SendNotifyMessage(i.Hwnd, i.CallbackMsg, wp, lp(WM_RBUTTONDOWN));
                    SendNotifyMessage(i.Hwnd, i.CallbackMsg, wp, lp(WM_RBUTTONUP));
                    SendNotifyMessage(i.Hwnd, i.CallbackMsg, wp, lp(WM_CONTEXTMENU));
                }
                else
                {
                    SendNotifyMessage(i.Hwnd, i.CallbackMsg, wp, lp(WM_LBUTTONDOWN));
                    SendNotifyMessage(i.Hwnd, i.CallbackMsg, wp, lp(WM_LBUTTONUP));
                    SendNotifyMessage(i.Hwnd, i.CallbackMsg, wp, lp(NIN_SELECT));
                }
            }
            else
            {
                IntPtr wp = new IntPtr(i.Id);
                if (right)
                {
                    SendNotifyMessage(i.Hwnd, i.CallbackMsg, wp, new IntPtr(WM_RBUTTONDOWN));
                    SendNotifyMessage(i.Hwnd, i.CallbackMsg, wp, new IntPtr(WM_RBUTTONUP));
                }
                else
                {
                    SendNotifyMessage(i.Hwnd, i.CallbackMsg, wp, new IntPtr(WM_LBUTTONDOWN));
                    SendNotifyMessage(i.Hwnd, i.CallbackMsg, wp, new IntPtr(WM_LBUTTONUP));
                }
            }
        }
    }

    // Sağ üst adanın altında açılan simge paneli
    public class TrayPopup
    {
        public ShellWindow W;
        readonly WrapPanel grid = new WrapPanel { MaxWidth = 228 };
        readonly TextBlock empty;
        readonly System.Windows.Threading.DispatcherTimer watch;
        uint actedPid;
        DateTime actedAt = DateTime.MinValue;
        static DateTime lastAsk = DateTime.MinValue;

        public bool IsOpen { get { return W.IsVisible; } }

        // Bir uygulamanın açılır menüsü şu an ekranda mı? (klasik menüler ya da o uygulamanın çerçevesiz açılır penceresi)
        bool MenuOpen()
        {
            if (N.FindWindow("#32768", null) != IntPtr.Zero && N.IsWindowVisible(N.FindWindow("#32768", null))) return true;
            IntPtr fg = N.GetForegroundWindow();
            if (fg == IntPtr.Zero || actedPid == 0 || N.PidOf(fg) != actedPid) return false;
            long style = N.GetWindowLongPtr(fg, -16).ToInt64();
            long ex = N.GetWindowLongPtr(fg, N.GWL_EXSTYLE).ToInt64();
            bool popup = (style & 0x80000000L) != 0 && (style & 0x00C00000L) != 0x00C00000L;   // WS_POPUP, başlık çubuğu yok
            return popup || (ex & N.WS_EX_TOOLWINDOW) != 0;
        }

        public TrayPopup()
        {
            W = new ShellWindow(true, false);
            W.SizeToContent = SizeToContent.WidthAndHeight;
            var glass = Ui.Glass(16, 0xF4, 18);
            glass.Margin = new Thickness(12);
            glass.Padding = new Thickness(8);
            var stack = new StackPanel();
            stack.Children.Add(grid);
            empty = Ui.T("Gösterilecek simge yok", 11.5, FontWeights.Normal, Ui.Muted);
            empty.Margin = new Thickness(8, 6, 8, 6);
            stack.Children.Add(empty);
            glass.Child = stack;
            W.Content = glass;
            // Odak kaybında hemen kapanma: uygulamanın menüsü açıksa panel de açık kalsın
            W.Deactivated += delegate { if (W.IsVisible) watch.Start(); };
            W.Activated += delegate { watch.Stop(); };
            W.KeyDown += delegate(object s, KeyEventArgs e) { if (e.Key == Key.Escape) Hide(); };
            TrayHost.Changed += delegate { if (W.IsVisible) Fill(); };
            watch = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(150) };
            watch.Tick += delegate
            {
                if (!W.IsVisible) { watch.Stop(); return; }
                if (W.IsActive) { watch.Stop(); return; }
                if ((DateTime.Now - actedAt).TotalMilliseconds < 600) return;   // menü açılmak üzere
                if (MenuOpen()) return;
                Hide();
            };
        }

        void Hide() { watch.Stop(); actedPid = 0; W.Hide(); }

        void Fill()
        {
            grid.Children.Clear();
            var list = TrayHost.Icons.Where(i => !i.Hidden && i.Image != null).ToList();
            empty.Visibility = list.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            // Boşsa uygulamalardan simgelerini yeniden iste; geldikçe panel kendini doldurur (TrayHost.Changed)
            if (list.Count == 0 && (DateTime.Now - lastAsk).TotalSeconds > 5) { lastAsk = DateTime.Now; TrayHost.Rebroadcast(); }
            foreach (var i in list)
            {
                var icon = i;
                var b = Ui.Button(Ui.Img(i.Image, 18), 9, null);
                b.Width = 36; b.Height = 36; b.Margin = new Thickness(1);
                if (!string.IsNullOrEmpty(i.Tip)) b.ToolTip = i.Tip;
                b.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; Act(icon, false); };
                b.MouseRightButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; Act(icon, true); };
                grid.Children.Add(b);
            }
        }

        void Act(TrayIcon i, bool right)
        {
            POINT p; N.GetCursorPos(out p);
            actedPid = i.Pid;
            actedAt = DateTime.Now;
            TrayHost.Click(i, right, p);
            watch.Start();
        }

        public void Toggle(double rightEdge, double top)
        {
            if (W.IsVisible) { Hide(); return; }
            TrayHost.Purge();
            Fill();
            W.Left = -9999; W.Top = -9999;
            W.Show();
            W.UpdateLayout();
            W.Left = Math.Round(rightEdge - W.ActualWidth + 12);
            W.Top = Math.Round(top - 12);
            W.Activate();
            N.ForceForeground(W.Handle);
        }
    }
}
