// OCA: macOS gibi sol üstte pencere düğmeleri ("trafik ışıkları").
// Windows pencere düğmelerini hep sağa koyar ve yerleri değiştirilemez. Bu modda temadaki sağ düğmeler görünmez
// (MaviMor3.msstyles; tıklanabilirlikleri sürer) ve kabuk, öndeki pencerenin başlık çubuğunun soluna kendi üç
// dairesini koyar. Yalnızca düğmeleri Windows'un çizdiği pencerelerde gösterilir; Chromium/Electron (Brave, Claude),
// Office, Firefox gibi kendi düğmesini çizen uygulamalarda gösterilmez.
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace OCA
{
    public static class Lights
    {
        public static bool Enabled { get; private set; }
        static string ModeFile { get { return System.IO.Path.Combine(App.DataDir, "dugmeler.txt"); } }
        public static string ThemeFile
        {
            get { return System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), Enabled ? @"MaviMor\tema\MaviMor-sol.theme" : @"MaviMor\tema\MaviMor.theme"); }
        }

        delegate void WinEventProc(IntPtr hook, uint ev, IntPtr hwnd, int idObject, int idChild, uint thread, uint time);
        [DllImport("user32.dll")] static extern IntPtr SetWinEventHook(uint min, uint max, IntPtr mod, WinEventProc proc, uint pid, uint tid, uint flags);
        [DllImport("user32.dll")] static extern bool UnhookWinEvent(IntPtr hook);
        [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int a, out RECT v, int s);

        static WinEventProc fgProc, objProc;
        static IntPtr objHook1, objHook2;
        static uint hookedPid;
        static ShellWindow W;
        static IntPtr target;
        static readonly List<Border> dots = new List<Border>();
        static readonly List<UIElement> marks = new List<UIElement>();
        static DispatcherTimer timer;

        const double D = 13, Gap = 8, Pad = 6;   // daire çapı, aralık, kenar payı (DIP)

        // Kendi düğmesini çizen uygulamalar (sınıf adının başı)
        static readonly string[] OwnButtons = { "Chrome_WidgetWin", "MozillaWindowClass", "OpusApp", "XLMAIN", "PPTFrameClass", "rctrl_renwnd32",
            "ApplicationFrameWindow", "WinUIDesktopWin32WindowClass", "SunAwtFrame", "Qt5", "Qt6", "GLFW", "SDL_app", "UnityWndClass", "ConsoleWindowClass", "CASCADIA_HOSTING_WINDOW_CLASS" };

        public static void Init()
        {
            try { Enabled = File.Exists(ModeFile) && File.ReadAllText(ModeFile).Trim() == "sol"; } catch { }
            fgProc = OnForeground;
            objProc = OnObject;
            SetWinEventHook(0x0003, 0x0003, IntPtr.Zero, fgProc, 0, 0, 0x0002);   // EVENT_SYSTEM_FOREGROUND
            SetWinEventHook(0x0016, 0x0016, IntPtr.Zero, fgProc, 0, 0, 0x0002);   // EVENT_SYSTEM_MINIMIZESTART
            timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
            timer.Tick += delegate { Follow(N.GetForegroundWindow()); };
            timer.Start();
        }

        // Dock menüsünden: düğmeleri sola / sağa al (temayı da değiştirir)
        public static void SetMode(bool left)
        {
            Enabled = left;
            try { File.WriteAllText(ModeFile, left ? "sol" : "sag"); } catch { }
            ApplyTheme();
            if (!left) Hide(); else Follow(N.GetForegroundWindow());
        }

        public static void ApplyTheme()
        {
            try
            {
                string tool = System.IO.Path.Combine(App.DataDir, @"tema-araci\TemaUygula.exe");
                if (File.Exists(tool) && File.Exists(ThemeFile))
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(tool, "uygula \"" + ThemeFile + "\"") { UseShellExecute = false, CreateNoWindow = true });
            }
            catch (Exception e) { App.Log("Dugme temasi uygulanamadi: " + e.Message); }
        }

        static void OnForeground(IntPtr hook, uint ev, IntPtr hwnd, int idObject, int idChild, uint thread, uint time)
        {
            if (ev == 0x0016) { if (hwnd == target) Hide(); return; }
            Follow(hwnd);
        }

        static void OnObject(IntPtr hook, uint ev, IntPtr hwnd, int idObject, int idChild, uint thread, uint time)
        {
            if (hwnd != target || idObject != 0 || idChild != 0) return;
            if (ev == 0x8001 || ev == 0x8003) { Hide(); return; }   // yok edildi / gizlendi
            Place();
        }

        static bool Qualifies(IntPtr h)
        {
            if (h == IntPtr.Zero || !N.IsWindowVisible(h) || N.IsIconic(h) || N.Cloaked(h)) return false;
            if (N.PidOf(h) == N.GetCurrentProcessId()) return false;
            long st = N.GetWindowLongPtr(h, -16).ToInt64(), ex = N.GetWindowLongPtr(h, -20).ToInt64();
            if ((st & 0x00C00000L) != 0x00C00000L || (st & 0x00080000L) == 0) return false;   // başlık çubuğu ve sistem menüsü
            if ((ex & 0x80L) != 0) return false;                                              // araç penceresi
            string cls = N.ClassOf(h) ?? "";
            foreach (var o in OwnButtons) if (cls.StartsWith(o, StringComparison.Ordinal)) return false;
            RECT cb;
            if (DwmGetWindowAttribute(h, 5, out cb, 16) != 0 || cb.Right - cb.Left < 20 || cb.Bottom - cb.Top < 10) return false;   // DWM düğme alanı
            return true;
        }

        static void Follow(IntPtr h)
        {
            if (!Enabled) { Hide(); return; }
            if (!Qualifies(h)) { if (h != IntPtr.Zero && N.PidOf(h) != N.GetCurrentProcessId()) Hide(); return; }
            if (h != target)
            {
                target = h;
                uint pid = N.PidOf(h);
                if (pid != hookedPid)
                {
                    if (objHook1 != IntPtr.Zero) UnhookWinEvent(objHook1);
                    if (objHook2 != IntPtr.Zero) UnhookWinEvent(objHook2);
                    objHook1 = SetWinEventHook(0x8001, 0x8003, IntPtr.Zero, objProc, pid, 0, 0);   // DESTROY..HIDE
                    objHook2 = SetWinEventHook(0x800B, 0x800B, IntPtr.Zero, objProc, pid, 0, 0);   // LOCATIONCHANGE
                    hookedPid = pid;
                }
                Refresh();
            }
            Place();
        }

        static void Hide()
        {
            target = IntPtr.Zero;
            if (W != null && W.IsVisible) W.Hide();
        }

        static void Ensure()
        {
            if (W != null) return;
            // Her zaman üstte: Windows arka plandaki bir sürecin penceresini öndeki pencerenin üstüne çıkarmaya izin vermiyor.
            // Katman yalnızca öndeki pencere için gösterildiği için bu sorun yaratmaz.
            W = new ShellWindow(true, true);
            W.SizeToContent = SizeToContent.WidthAndHeight;
            var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(Pad, 5, Pad, 5), Background = Ui.HitClear };
            var colors = new[] { Color.FromRgb(0xFF, 0x5F, 0x57), Color.FromRgb(0xFE, 0xBC, 0x2E), Color.FromRgb(0x28, 0xC8, 0x40) };
            var rims = new[] { Color.FromRgb(0xE0, 0x44, 0x3E), Color.FromRgb(0xDE, 0xA1, 0x23), Color.FromRgb(0x1A, 0xAB, 0x29) };
            for (int i = 0; i < 3; i++)
            {
                int idx = i;
                var g = new Grid { Width = D, Height = D };
                var dot = new Border { Width = D, Height = D, CornerRadius = new CornerRadius(D / 2), Background = Ui.B(colors[i]), BorderBrush = Ui.B(rims[i]), BorderThickness = new Thickness(0.8), Tag = new[] { colors[i], rims[i] } };
                g.Children.Add(dot);
                var mark = Mark(idx);
                mark.Visibility = Visibility.Hidden;
                g.Children.Add(mark);
                dots.Add(dot); marks.Add(mark);
                var b = new Border { Child = g, Background = Ui.HitClear, Cursor = Cursors.Arrow, Margin = new Thickness(i == 0 ? 0 : Gap, 0, 0, 0) };
                b.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; Press(idx); };
                row.Children.Add(b);
            }
            // macOS gibi: düğme grubunun üzerine gelince işaretler belirir
            row.MouseEnter += delegate { for (int i = 0; i < 3; i++) if (dots[i].IsEnabled) marks[i].Visibility = Visibility.Visible; };
            row.MouseLeave += delegate { foreach (var m in marks) m.Visibility = Visibility.Hidden; };
            W.Content = row;
            W.Left = -200; W.Top = -200;
            W.Show();
            W.Hide();
        }

        // ×, −, + işaretleri
        static UIElement Mark(int i)
        {
            var c = new Canvas { Width = D, Height = D, IsHitTestVisible = false };
            var brush = Ui.B(Color.FromArgb(0xC8, 0x4D, 0x10, 0x00));
            double a = D * 0.30, b = D * 0.70, m = D / 2;
            Func<double, double, double, double, Line> line = (x1, y1, x2, y2) => new Line { X1 = x1, Y1 = y1, X2 = x2, Y2 = y2, Stroke = brush, StrokeThickness = 1.4, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round };
            if (i == 0) { c.Children.Add(line(a, a, b, b)); c.Children.Add(line(a, b, b, a)); }
            else if (i == 1) c.Children.Add(line(a - 0.5, m, b + 0.5, m));
            else { c.Children.Add(line(a - 0.5, m, b + 0.5, m)); c.Children.Add(line(m, a - 0.5, m, b + 0.5)); }
            return c;
        }

        // Pencerenin küçült/büyüt düğmesi yoksa o daire gri ve tıklanamaz
        static void Refresh()
        {
            Ensure();
            long st = N.GetWindowLongPtr(target, -16).ToInt64();
            bool[] on = { true, (st & 0x00020000L) != 0, (st & 0x00010000L) != 0 };   // WS_MINIMIZEBOX, WS_MAXIMIZEBOX
            for (int i = 0; i < 3; i++)
            {
                var cs = (Color[])dots[i].Tag;
                dots[i].IsEnabled = on[i];
                dots[i].Background = on[i] ? Ui.B(cs[0]) : Ui.B(Color.FromRgb(0xD5, 0xD6, 0xE2));
                dots[i].BorderBrush = on[i] ? Ui.B(cs[1]) : Ui.B(Color.FromRgb(0xBF, 0xC1, 0xD0));
            }
        }

        static void Press(int i)
        {
            IntPtr h = target;
            if (h == IntPtr.Zero || !dots[i].IsEnabled) return;
            int cmd = i == 0 ? 0xF060 : i == 1 ? 0xF020 : (N.IsZoomed(h) ? 0xF120 : 0xF030);   // SC_CLOSE / SC_MINIMIZE / SC_RESTORE / SC_MAXIMIZE
            N.PostMessage(h, 0x0112, new IntPtr(cmd), IntPtr.Zero);
        }

        // Başlık çubuğunun soluna, düğme alanıyla aynı yüksekliğe yerleştir ve pencerenin hemen üstüne al
        static void Place()
        {
            IntPtr h = target;
            if (h == IntPtr.Zero || !Enabled) return;
            if (!N.IsWindowVisible(h) || N.IsIconic(h)) { Hide(); return; }
            RECT wr, fr, cb;
            if (!N.GetWindowRect(h, out wr) || DwmGetWindowAttribute(h, 9, out fr, 16) != 0 || DwmGetWindowAttribute(h, 5, out cb, 16) != 0) return;
            Ensure();
            double s = N.GetSystemMetrics(0) / SystemParameters.PrimaryScreenWidth;
            double cy = wr.Top + (cb.Top + cb.Bottom) / 2.0;              // düğme alanının dikey ortası (ekran pikseli)
            double left = fr.Left + 11 * s - Pad * s;   // macOS gibi sol kenardan ~11 px içeride
            if (!W.IsVisible) W.Show();
            W.Left = Math.Round(left / s);
            W.Top = Math.Round(cy / s - W.ActualHeight / 2);
            if (W.Handle != IntPtr.Zero)
                N.SetWindowPos(W.Handle, new IntPtr(-1), 0, 0, 0, 0, N.SWP_NOMOVE | N.SWP_NOSIZE | N.SWP_NOACTIVATE);   // HWND_TOPMOST
        }
    }
}
