// OCA: açık pencereler, uygulama kimlikleri, kısayollar
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;

namespace OCA
{
    public class AppWin
    {
        public IntPtr Hwnd;
        public string Title;
        public string Exe;      // tam yol
        public string Key;      // eşleştirme anahtarı: exe yolu ya da aumid:...
        public string IconName; // simge için ayrıştırma adı
        public bool Minimized;
        public RECT Frame;
    }

    public static class Wins
    {
        static readonly uint OwnPid = N.GetCurrentProcessId();
        static readonly HashSet<string> SkipClasses = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd", "Windows.UI.Core.CoreWindow",
            "NotifyIconOverflowWindow", "TopLevelWindowForOverflowXamlIsland", "XamlExplorerHostIslandWindow",
            "tooltips_class32", "RainmeterMeterWindow"
        };
        static readonly Dictionary<uint, string> exeCache = new Dictionary<uint, string>();

        // Görev çubuğunda görünecek türden uygulama pencereleri (üstten alta z sırasıyla)
        public static List<AppWin> List()
        {
            var list = new List<AppWin>();
            N.EnumWindows(delegate(IntPtr h, IntPtr l)
            {
                try
                {
                    if (!N.IsWindowVisible(h)) return true;
                    long ex = N.GetWindowLongPtr(h, N.GWL_EXSTYLE).ToInt64();
                    bool appWin = (ex & N.WS_EX_APPWINDOW) != 0;
                    if ((ex & N.WS_EX_TOOLWINDOW) != 0 && !appWin) return true;
                    if (N.GetWindow(h, 4) != IntPtr.Zero && !appWin) return true;   // sahipli pencere
                    if (N.Cloaked(h)) return true;
                    if (N.GetWindowTextLength(h) == 0) return true;
                    string cls = N.ClassOf(h);
                    if (SkipClasses.Contains(cls)) return true;
                    uint pid = N.PidOf(h);
                    if (pid == OwnPid) return true;
                    string exe;
                    if (!exeCache.TryGetValue(pid, out exe)) { exe = N.ExeOf(pid); exeCache[pid] = exe; }
                    var w = new AppWin();
                    w.Hwnd = h;
                    w.Title = N.TitleOf(h);
                    w.Exe = exe;
                    w.Minimized = N.IsIconic(h);
                    w.Frame = N.FrameOf(h);
                    string name = Path.GetFileName(exe ?? "").ToLowerInvariant();
                    if (name == "applicationframehost.exe")
                    {
                        string aumid = WindowAumid(h);
                        w.Key = string.IsNullOrEmpty(aumid) ? exe.ToLowerInvariant() : "aumid:" + aumid.ToLowerInvariant();
                        w.IconName = string.IsNullOrEmpty(aumid) ? exe : "shell:AppsFolder\\" + aumid;
                    }
                    else
                    {
                        w.Key = (exe ?? "").ToLowerInvariant();
                        w.IconName = exe;
                    }
                    list.Add(w);
                }
                catch { }
                return true;
            }, IntPtr.Zero);
            if (exeCache.Count > 400) exeCache.Clear();
            return list;
        }

        // Görünür, küçültülmemiş uygulama pencerelerinin sınırları (gizlenme kararı için)
        public static List<RECT> OnScreenRects(List<AppWin> wins)
        {
            var r = new List<RECT>();
            foreach (var w in wins)
                if (!w.Minimized && w.Frame.Right - w.Frame.Left > 40 && w.Frame.Bottom - w.Frame.Top > 40) r.Add(w.Frame);
            AddOwnedRects(r);
            return r;
        }

        // Sahipli pencereler görev çubuğu listesine girmez (çift simge olmasın) ama ekranı yine kaplar. Eski Delphi
        // programlarında (ör. SBAHBS) ana form gizli bir TApplication penceresine sahiplidir: sayılmazsa üstündeki
        // adalar "altında pencere yok" sanılıp masaüstündeymiş gibi sabit kalıyordu.
        static void AddOwnedRects(List<RECT> r)
        {
            N.EnumWindows(delegate(IntPtr h, IntPtr l)
            {
                try
                {
                    if (N.GetWindow(h, 4) == IntPtr.Zero) return true;              // sahipsizler List()'te zaten var
                    if (!N.IsWindowVisible(h) || N.IsIconic(h) || N.Cloaked(h)) return true;
                    long ex = N.GetWindowLongPtr(h, N.GWL_EXSTYLE).ToInt64();
                    if ((ex & N.WS_EX_APPWINDOW) != 0) return true;                  // List()'te zaten var
                    if ((ex & N.WS_EX_TOOLWINDOW) != 0) return true;                 // menü, ipucu, yüzen araç
                    if (N.GetWindowTextLength(h) == 0) return true;
                    if (SkipClasses.Contains(N.ClassOf(h))) return true;
                    if (N.PidOf(h) == OwnPid) return true;
                    RECT f = N.FrameOf(h);
                    if (f.Right - f.Left > 40 && f.Bottom - f.Top > 40) r.Add(f);
                }
                catch { }
                return true;
            }, IntPtr.Zero);
        }

        // fg: son GERÇEK ön plan uygulaması (App.StableForeground). Ekran boyunda başlıksız sistem pencereleri (dokunmatik
        // klavye/emoji paneli TextInputHost, Windows panelleri) bir an öne geçince "tam ekran" sanılıp sabit adalar
        // gizleniyordu; bunlar geçici sayılıp yok sayılır.
        public static bool Fullscreen(IntPtr fg)
        {
            if (fg == IntPtr.Zero || !N.IsWindow(fg) || N.IsIconic(fg)) return false;
            string cls = N.ClassOf(fg);
            if (cls == "Progman" || cls == "WorkerW" || cls == "Shell_TrayWnd") return false;
            if (N.PidOf(fg) == OwnPid) return false;
            // Görev çubuğu gizli olduğu için büyütülmüş ya da ekran boyunda pencere de ekranı kaplar. Tek ölçüt başlık çubuğu:
            // başlık çubuğu olan pencere (büyütülmüş olsun olmasın) normal penceredir; gerçek tam ekranda (video ⛶, oyun, F11,
            // çerçevesiz büyütülmüş uygulamalar) başlık çubuğu kalkar. Böylece karar geçiş sırasında bir an bile değişmez.
            long style = N.GetWindowLongPtr(fg, -16).ToInt64();
            if ((style & 0x00C00000L) == 0x00C00000L) return false;
            RECT r; N.GetWindowRect(fg, out r);
            int sw = N.GetSystemMetrics(0), sh = N.GetSystemMetrics(1);
            bool full = r.Left <= 0 && r.Top <= 0 && r.Right >= sw && r.Bottom >= sh;
            // Teşhis: sabit adaları hangi pencere "tam ekran" diye gizletiyor? (her pencere için bir kez)
            if (full && (Look.DockPinned || Look.ClockPinned) && loggedFull.Add(fg))
                App.Log("Tam ekran sayildi: " + N.ClassOf(fg) + " / " + System.IO.Path.GetFileName(N.ExeOf(N.PidOf(fg)) ?? "") + " zoomed=" + N.IsZoomed(fg));
            return full;
        }
        static readonly HashSet<IntPtr> loggedFull = new HashSet<IntPtr>();

        public static void Toggle(AppWin w, bool isActive)
        {
            if (isActive && !N.IsIconic(w.Hwnd)) N.ShowWindow(w.Hwnd, 6);  // küçült (animasyon WinAnim'de)
            else if (N.IsIconic(w.Hwnd))
            {
                // Üst bardaki simgeden aşağı doğru büyüyerek aç; animasyon bitince gerçekten geri aç
                IntPtr h = w.Hwnd;
                if (!WinAnim.RestoreFromChip(h, delegate { N.ForceForeground(h); })) N.ForceForeground(h);
            }
            else N.ForceForeground(w.Hwnd);
        }

        public static void Close(IntPtr h) { N.PostMessage(h, 0x0010, IntPtr.Zero, IntPtr.Zero); }

        static readonly PROPERTYKEY PKEY_AppUserModel_ID = new PROPERTYKEY { fmtid = new Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3"), pid = 5 };
        static Guid IID_IPropertyStore = new Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99");

        public static string WindowAumid(IntPtr h)
        {
            IPropertyStore ps = null;
            try
            {
                if (N.SHGetPropertyStoreForWindow(h, ref IID_IPropertyStore, out ps) != 0 || ps == null) return null;
                return ReadString(ps, PKEY_AppUserModel_ID);
            }
            catch { return null; }
            finally { if (ps != null) Marshal.ReleaseComObject(ps); }
        }

        public static string FileAumid(string path)
        {
            IPropertyStore ps = null;
            try
            {
                if (N.SHGetPropertyStoreFromParsingName(path, IntPtr.Zero, 0, ref IID_IPropertyStore, out ps) != 0 || ps == null) return null;
                return ReadString(ps, PKEY_AppUserModel_ID);
            }
            catch { return null; }
            finally { if (ps != null) Marshal.ReleaseComObject(ps); }
        }

        static string ReadString(IPropertyStore ps, PROPERTYKEY key)
        {
            PROPVARIANT v;
            var k = key;
            if (ps.GetValue(ref k, out v) != 0) return null;
            try { return (v.vt == 31 && v.p != IntPtr.Zero) ? Marshal.PtrToStringUni(v.p) : null; }
            finally { N.PropVariantClear(ref v); }
        }

        // .lnk hedefini çöz
        public static string LinkTarget(string lnk)
        {
            try
            {
                Type t = Type.GetTypeFromProgID("WScript.Shell");
                dynamic sh = Activator.CreateInstance(t);
                dynamic sc = sh.CreateShortcut(lnk);
                string target = sc.TargetPath;
                Marshal.ReleaseComObject(sc);
                Marshal.ReleaseComObject(sh);
                return target ?? "";
            }
            catch { return ""; }
        }
    }

    // Dock / Başlat için sabitlenmiş öğe
    public class Pin
    {
        public string Path;     // .lnk, .exe ya da shell:AppsFolder\AUMID
        public string Name;
        public string Key;

        public static Pin From(string path, string name)
        {
            var p = new Pin();
            p.Path = path;
            p.Name = name ?? System.IO.Path.GetFileNameWithoutExtension(path);
            p.Key = KeyFor(path);
            return p;
        }

        public static string KeyFor(string path)
        {
            if (path.StartsWith("shell:AppsFolder\\", StringComparison.OrdinalIgnoreCase))
            {
                string id = path.Substring(17);
                if (id.Contains("\\") && File.Exists(id)) return id.ToLowerInvariant();
                return "aumid:" + id.ToLowerInvariant();
            }
            if (path.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase))
            {
                string t = Wins.LinkTarget(path);
                if (!string.IsNullOrEmpty(t) && t.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) return t.ToLowerInvariant();
                string a = Wins.FileAumid(path);
                if (!string.IsNullOrEmpty(a)) return "aumid:" + a.ToLowerInvariant();
                return path.ToLowerInvariant();
            }
            return path.ToLowerInvariant();
        }

        public void Launch()
        {
            Shell.Open(Path);
        }
    }

    public static class Shell
    {
        public static void Open(string path)
        {
            try
            {
                if (path.StartsWith("shell:", StringComparison.OrdinalIgnoreCase))
                    System.Diagnostics.Process.Start("explorer.exe", path);
                else
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(path) { UseShellExecute = true });
            }
            catch (Exception e) { App.Log("Acilamadi: " + path + " " + e.Message); }
        }

        public static void Reveal(string path)
        {
            try { System.Diagnostics.Process.Start("explorer.exe", "/select,\"" + path + "\""); } catch { }
        }
    }
}
