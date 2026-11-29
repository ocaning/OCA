// OCA: giriş noktası ve ana döngü
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Threading;

namespace OCA
{
    public static class App
    {
        public const string Name = "OCA";
        public const string Repo = "ocaning/OCA";                       // GitHub: proje sayfası ve güncellemeler
        public static readonly Version Ver = typeof(App).Assembly.GetName().Version;
        public static string VerText { get { return Ver.Major + "." + Ver.Minor + "." + Ver.Build; } }

        // Ayarlar ve veriler: %LOCALAPPDATA%\OCA (program %LOCALAPPDATA%\Programs\OCA altında)
        public static string DataDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "OCA");
        public static bool Demo;   // tanıtım görüntüsü kipi (örnek veriler)
        // Önceki adla (Mavi-mor) kullanılan klasörler: ilk açılışta ayarlar buradan aktarılır
        static readonly string[] LegacyDirs =
        {
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "MaviMor"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MaviMor")
        };
        public static TopBar Top;
        public static Dock DockBar;
        public static StartMenu Start;
        public static Groups Groups;
        public static Widgets Widgets;
        public static TrayPopup TrayPop;

        static Application app;
        static Mutex mutex;
        static DispatcherTimer fast, slow;
        static List<AppWin> wins = new List<AppWin>();
        static List<RECT> rects = new List<RECT>();
        static DateTime lastScan = DateTime.MinValue, lastDesk = DateTime.MinValue;
        static int slowCount;
        static readonly uint OwnPid = N.GetCurrentProcessId();

        [STAThread]
        public static void Main(string[] args)
        {
            if (args.Length >= 3 && args[0] == "--shot") { Shots.Run(args[1], args[2]); return; }   // tanıtım görüntüleri (örnek verilerle)
            // Tek kopya. "Yeniden başlat"ta eski kopya kapanırken yenisi açıldığından, --restart ile gelen kopya eskisinin
            // bırakmasını bekler (önceden adlandırılmış kilit hâlâ var göründüğü için yeni kopya hemen kapanıyordu).
            bool restart = Array.IndexOf(args, "--restart") >= 0;
            mutex = new Mutex(false, "Local\\OCAShell");
            bool owned;
            try { owned = mutex.WaitOne(restart ? 20000 : 0); }
            catch (AbandonedMutexException) { owned = true; }   // eski kopya kilidi bırakmadan çıktı: artık bizim
            if (!owned) return;
            Directory.CreateDirectory(DataDir);
            Migrate();
            ListenForQuit();
            app = new Application();
            app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            app.DispatcherUnhandledException += (s, e) => { Log("Hata: " + e.Exception); e.Handled = true; };
            AppDomain.CurrentDomain.UnhandledException += (s, e) => { try { Taskbar.Restore(); WinAnim.Restore(); } catch { } Log("Olumcul: " + e.ExceptionObject); };
            app.Exit += (s, e) => Cleanup();
            app.Startup += (s, e) => Boot();
            app.Run();
        }

        // Önceki adla kullanılan klasörlerden ayarları bir kez aktar: ayar dosyaları, notlar, web/YouTube oturumu
        // (önbellekler hariç) ve varsa kullanıcının kendi tema aracı. Eski klasörler yedek olarak yerinde kalır.
        static void Migrate()
        {
            string mark = Path.Combine(DataDir, "aktarildi.txt");
            if (File.Exists(mark)) return;
            foreach (var old in LegacyDirs)
            {
                try
                {
                    if (!Directory.Exists(old)) continue;
                    foreach (var f in Directory.GetFiles(old, "*.txt"))
                    {
                        string dst = Path.Combine(DataDir, Path.GetFileName(f));
                        if (!File.Exists(dst) && !f.EndsWith("kabuk.log", StringComparison.OrdinalIgnoreCase)) File.Copy(f, dst);
                    }
                    CopyDir(Path.Combine(old, "notlar"), Path.Combine(DataDir, "notlar"));
                    CopyDir(Path.Combine(old, "web", "ortak"), Path.Combine(DataDir, "web", "ortak"));
                    string tool = Path.Combine(old, "tema-araci", "TemaUygula.exe");
                    if (File.Exists(tool))
                    {
                        Directory.CreateDirectory(Path.Combine(DataDir, "tema-araci"));
                        string dst = Path.Combine(DataDir, "tema-araci", "TemaUygula.exe");
                        if (!File.Exists(dst)) File.Copy(tool, dst);
                    }
                }
                catch (Exception e) { Log("Aktarma: " + e.Message); }
            }
            try { File.WriteAllText(mark, DateTime.Now.ToString("s")); } catch { }
        }

        static readonly HashSet<string> SkipDirs = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Cache", "Code Cache", "GPUCache", "GrShaderCache", "ShaderCache", "DawnCache", "CacheStorage", "Crashpad" };

        static void CopyDir(string src, string dst)
        {
            if (!Directory.Exists(src) || Directory.Exists(dst)) return;
            Directory.CreateDirectory(dst);
            foreach (var f in Directory.GetFiles(src))
            {
                string n = Path.GetFileName(f);
                if (n == "SingletonLock" || n == "lockfile" || n == "DevToolsActivePort") continue;
                try { File.Copy(f, Path.Combine(dst, n)); } catch { }
            }
            foreach (var d in Directory.GetDirectories(src))
                if (!SkipDirs.Contains(Path.GetFileName(d))) CopyDir(d, Path.Combine(dst, Path.GetFileName(d)));
        }

        // Kurulum / kaldırma / güncelleme programı OCA'yı düzgünce kapatabilsin (görev çubuğu ve ayarlar geri yüklensin)
        // İki sinyal: tam çıkış (kaldırma) → görev çubuğu otomatik gizlemesi de kapanır; güncelleme/yeniden kurulum → OCA
        // hemen yeniden açılacağı için görev çubuğu otomatik gizli kalır (yoksa pencereler bir an yeniden boyutlanır)
        public const string QuitEventName = "Local\\OCAShellQuit", UpdateQuitEventName = "Local\\OCAShellQuitForUpdate";
        static void ListenForQuit()
        {
            var ev = new EventWaitHandle(false, EventResetMode.AutoReset, QuitEventName);
            var up = new EventWaitHandle(false, EventResetMode.AutoReset, UpdateQuitEventName);
            var t = new Thread(delegate()
            {
                int which = WaitHandle.WaitAny(new WaitHandle[] { ev, up });
                if (which == 0) OnUi(Quit); else OnUi(delegate { app.Shutdown(); });
            }) { IsBackground = true, Name = "OCAQuit" };
            t.Start();
        }

        // Kullanıcı OCA'dan çıktı (ya da OCA kaldırılıyor): Windows görev çubuğu tamamen eski hâline, otomatik gizleme
        // kapalı olarak döner. Yeniden başlatma, güncelleme ve Windows kapanışı bunu yapmaz.
        static bool fullQuit;

        static void Boot()
        {
            Look.Load();   // metin boyutu vb. pencereler oluşturulmadan önce okunsun
            Groups = new Groups();
            Top = new TopBar();
            DockBar = new Dock();
            Start = new StartMenu();
            TrayPop = new TrayPopup();
            Top.RightR.Hold = () => TrayPop.IsOpen || Flyouts.AnyOpen;
            Top.LeftR.Hold = () => TopSearch.IsOpen;
            Top.Show();
            DockBar.Show();
            Updater.Load();
            Look.Apply();
            try { Groups.Load(); } catch (Exception e) { Log("Gruplar yuklenemedi: " + e.Message); }
            Widgets = new Widgets();
            try { Widgets.Load(); } catch (Exception e) { Log("Widget yuklenemedi: " + e.Message); }
            Media.Init();
            StartTrayWhenExplorerReady();
            Taskbar.EnsureAutoHide();
            Taskbar.Enforce();
            Taskbar.Watch();
            try { WinAnim.Init(); } catch (Exception e) { Log("Animasyon baslatilamadi: " + e.Message); }
            try { Lights.Init(); } catch (Exception e) { Log("Sol dugmeler baslatilamadi: " + e.Message); }
            KeyHook.OnWin = () => Start.Toggle(false);
            KeyHook.Start();

            fast = new DispatcherTimer(DispatcherPriority.Normal) { Interval = TimeSpan.FromMilliseconds(30) };
            fast.Tick += (s, e) => FastTick();
            fast.Start();
            slow = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            slow.Tick += (s, e) => SlowTick();
            slow.Start();
            app.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => Start.EnsureApps()));
            Log("Basladi");
        }

        // OCA oturum açılışında Gezgin'den önce başlayabilir. Bizim tepsi penceremiz de "Shell_TrayWnd" sınıfında olduğundan,
        // Windows görev çubuğu oluşmadan açılmasın: Gezgin hazır olunca (en geç bir dakika) başlatılır.
        static void StartTrayWhenExplorerReady()
        {
            if (TrayHost.ExplorerTray() != IntPtr.Zero) { TrayHost.Start(); return; }
            Log("Gezgin henuz hazir degil: tepsi bekletiliyor");
            int tries = 0;
            var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
            t.Tick += delegate
            {
                if (TrayHost.ExplorerTray() == IntPtr.Zero && ++tries < 120) return;
                t.Stop();
                TrayHost.Start();
                Taskbar.EnsureAutoHide();
                Taskbar.Enforce();
            };
            t.Start();
        }

        static void FastTick()
        {
            try
            {
                POINT c;
                N.GetCursorPos(out c);
                if ((DateTime.Now - lastScan).TotalMilliseconds > 250)
                {
                    wins = Wins.List();
                    rects = Wins.OnScreenRects(wins);
                    WinAnim.Track(wins);
                    lastScan = DateTime.Now;
                    IntPtr fg = StableForeground(N.GetForegroundWindow());
                    Top.UpdateTasks(wins, fg);
                    DockBar.Rebuild(wins, fg);
                }
                Flyouts.Tick();
                // Sanal masaüstü değiştiyse widget'ları hemen göster/gizle (~0,1 sn içinde)
                if ((DateTime.Now - lastDesk).TotalMilliseconds > 100) { lastDesk = DateTime.Now; if (Widgets != null) Widgets.DeskTick(); }
                if (Widgets != null) Widgets.ClickWatch();   // öne getirilmiş video widget'ı: başka yere tıklanınca geri gönder
                GroupPanel.ClickWatch();                      // açık grup paneli: dışarı tıklanınca kapan
                TrayHost.EnsureFirst();                       // tepsi iletileri hep bize gelsin (Windows tepsisi önümüze geçmesin)
                bool full = Wins.Fullscreen(stableFg);
                bool popup = PopupOver(c);
                Top.LeftR.Tick(c, rects, full, popup);
                Top.CenterR.Tick(c, rects, full, popup);
                Top.RightR.Tick(c, rects, full, popup);
                DockBar.R.Tick(c, rects, full, popup);
                DockBar.Shrink();
            }
            catch (Exception e) { Log("Dongu: " + e.Message); }
        }

        static void SlowTick()
        {
            try
            {
                slowCount++;
                Top.Tick();
                Top.UpdateDesktops();
                Media.Refresh();
                Taskbar.Enforce();
                Groups.KeepAtBottom();
                if (Widgets != null) { Widgets.KeepAtBottom(); Widgets.Tick(); }
                TrayHost.KeepOnTop();
                KeepPinnedOnTop();
                if (slowCount % 10 == 5) TrayHost.Purge();
                TrayHost.Heal();
                if (slowCount % 30 == 15) TrayHost.SaveIfChanged();
                if (slowCount % 5 == 0) Top.UpdateSystem();
                if (slowCount % 5 == 2) WinAnim.Enforce();
                if (slowCount % 60 == 30) Updater.Tick();   // açılıştan bir dakika sonra ve günde bir: otomatik güncelleme
                // Test kapısı: veri klasöründe komut.txt içinde "baslat" varsa Başlat'ı aç/kapat
                string cmd = Path.Combine(DataDir, "komut.txt");
                if (File.Exists(cmd))
                {
                    string c = File.ReadAllText(cmd).Trim();
                    File.Delete(cmd);
                    if (c == "baslat") Start.Toggle(false);
                    if (c == "yeniden") { RestartSelf(); return; }   // "Kabuğu yeniden başlat" ile aynı yol
                    int sv;   // "saydam 70": tüm widget'ların saydamlığını kaydırıcıyla aynı yoldan değiştir
                    if (c.StartsWith("saydam ") && int.TryParse(c.Substring(7), out sv) && Widgets != null)
                        foreach (var wd in Widgets.Tiles) wd.SetTransparency(sv);
                }
                if (slowCount % 10 == 0) Groups.RefreshAll();
                if (slowCount == 8) ThemeGuard.Check();
            }
            catch (Exception e) { Log("Saniyelik: " + e.Message); }
        }

        // Panel (hızlı ayarlar/bildirimler), Başlat, kendi menülerimiz, widget'lar gibi geçici pencereler odağı aldığında
        // üst bar ve dock "etkin uygulama"yı değiştirmesin: son gerçek ön plan penceresi geçerli kalır.
        static IntPtr stableFg;
        static readonly Dictionary<uint, string> procNames = new Dictionary<uint, string>();
        static readonly HashSet<string> transientClasses = new HashSet<string> {
            "ControlCenterWindow", "Shell_TrayWnd", "Shell_SecondaryTrayWnd", "NotifyIconOverflowWindow", "TopLevelWindowForOverflowXamlIsland",
            "XamlExplorerHostIslandWindow", "ForegroundStaging", "MultitaskingViewFrame", "Windows.UI.Core.CoreWindow",
            "Xaml_WindowedPopupClass", "tooltips_class32", "#32768" };
        static readonly HashSet<string> transientProcs = new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
            "ShellHost", "ShellExperienceHost", "StartMenuExperienceHost", "SearchHost", "TextInputHost", "LockApp" };

        static IntPtr StableForeground(IntPtr fg)
        {
            if (!Transient(fg)) stableFg = fg;
            return stableFg != IntPtr.Zero && N.IsWindow(stableFg) ? stableFg : fg;
        }

        static bool Transient(IntPtr h)
        {
            if (h == IntPtr.Zero) return true;
            uint pid = N.PidOf(h);
            if (pid == OwnPid || BrowserHost.IsWidget(h)) return true;
            if (transientClasses.Contains(N.ClassOf(h) ?? "")) return true;
            string name;
            if (!procNames.TryGetValue(pid, out name))
            {
                try { name = System.Diagnostics.Process.GetProcessById((int)pid).ProcessName; } catch { name = ""; }
                if (procNames.Count > 500) procNames.Clear();
                procNames[pid] = name;
            }
            return transientProcs.Contains(name);
        }

        // İmleç bizim açılır menülerimizden birinin üstünde mi? (çubukların kendisi değil)
        static bool PopupOver(POINT c)
        {
            IntPtr h = N.WindowFromPoint(c);
            if (h == IntPtr.Zero) return false;
            IntPtr root = N.GetAncestor(h, 2);
            if (root == IntPtr.Zero) root = h;
            if (N.PidOf(root) != OwnPid) return false;
            return root != Top.LeftW.Handle && root != Top.CenterW.Handle && root != Top.RightW.Handle && root != DockBar.W.Handle;
        }

        static void Cleanup()
        {
            try { KeyHook.Stop(); } catch { }
            try { TrayHost.Stop(); } catch { }
            try { Taskbar.Restore(); } catch { }
            if (fullQuit) try { Taskbar.SetAutoHide(false); } catch { }
            try { WinAnim.Restore(); } catch { }
            try { WinAnim.RestoreTransitions(); } catch { }
            try { if (Groups != null) Groups.Save(); } catch { }
            try { if (Widgets != null) { Widgets.Save(); Widgets.CloseAll(); } } catch { }
            Log("Kapandi");
        }

        public static void OnUi(Action a) { if (app != null) app.Dispatcher.BeginInvoke(a); }

        // Üst bar adaları ve dock: en üst katmanın da en üstüne (animasyon katmanı bunların altında kalsın)
        public static IEnumerable<IntPtr> Bars()
        {
            if (Top != null) { yield return Top.LeftW.Handle; yield return Top.CenterW.Handle; yield return Top.RightW.Handle; }
            if (DockBar != null) yield return DockBar.W.Handle;
        }
        public static void RaiseBars()
        {
            foreach (var h in Bars())
                if (h != IntPtr.Zero) N.SetWindowPos(h, N.HWND_TOPMOST, 0, 0, 0, 0, N.SWP_NOMOVE | N.SWP_NOSIZE | N.SWP_NOACTIVATE);
        }

        // "Hep önde" adalar ve dock: başka bir en-üst pencere (oyun katmanı, video widget'ı, Windows paneli) araya girdiyse
        // her saniye yeniden en üste al. Kendi menülerimiz / Başlat açıkken (ön planda bizim pencere varken) dokunma.
        static void KeepPinnedOnTop()
        {
            if (Top == null || DockBar == null || WinAnim.Freezing) return;
            if (!(Look.DockPinned || Look.ClockPinned)) return;
            IntPtr fg = N.GetForegroundWindow();
            if (fg != IntPtr.Zero && N.PidOf(fg) == OwnPid) return;
            if (Look.DockPinned && DockBar.W.Handle != IntPtr.Zero)
                N.SetWindowPos(DockBar.W.Handle, N.HWND_TOPMOST, 0, 0, 0, 0, N.SWP_NOMOVE | N.SWP_NOSIZE | N.SWP_NOACTIVATE);
            if (Look.ClockPinned && Top.CenterW.Handle != IntPtr.Zero)
                N.SetWindowPos(Top.CenterW.Handle, N.HWND_TOPMOST, 0, 0, 0, 0, N.SWP_NOMOVE | N.SWP_NOSIZE | N.SWP_NOACTIVATE);
        }

        public static void Quit() { fullQuit = true; app.Shutdown(); }

        public static void RestartSelf()
        {
            try
            {
                Cleanup();
                System.Diagnostics.Process.Start(System.Reflection.Assembly.GetExecutingAssembly().Location, "--restart");
                mutex.ReleaseMutex();
            }
            catch (Exception e) { Log("Yeniden baslatilamadi: " + e.Message); }
            Environment.Exit(0);
        }

        public static void Log(string s)
        {
            try { File.AppendAllText(Path.Combine(DataDir, "kabuk.log"), DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss ") + s + Environment.NewLine); } catch { }
        }
    }
}
