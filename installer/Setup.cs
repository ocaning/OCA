// OCA kurulum programı: tek tıkla kurar, kaldırır ve günceller (yönetici izni gerekmez).
//   OCA-Setup.exe            → kurulum penceresi
//   OCA-Setup.exe /silent    → sessiz kurulum
//   OCA-Setup.exe /update    → sessiz güncelleme (OCA'nın güncelleyicisi kullanır; Windows açılışı ayarı korunur)
//   Uninstall.exe /uninstall → kaldırma penceresi (Windows "Yüklü uygulamalar" da bunu çalıştırır)
using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.VisualBasic.FileIO;
using Microsoft.Win32;

[assembly: AssemblyTitle("OCA Setup")]
[assembly: AssemblyProduct("OCA")]
[assembly: AssemblyCompany("ocaning")]
[assembly: AssemblyCopyright("Copyright (c) 2026 ocaning. MIT License.")]

namespace OCASetup
{
    static class L
    {
        static readonly bool tr = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "tr";
        public static string T(string trText, string en) { return tr ? trText : en; }
    }

    static class Setup
    {
        public static string Ver { get { return Version.Text; } }
        static string Local { get { return Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData); } }
        public static string InstallDir { get { return Path.Combine(Local, "Programs", "OCA"); } }
        public static string DataDir { get { return Path.Combine(Local, "OCA"); } }
        public static string Exe { get { return Path.Combine(InstallDir, "OCA.exe"); } }
        static string StartMenuLink { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "OCA.lnk"); } }
        static string StartupLink { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup), "OCA.lnk"); } }
        static string LegacyStartupLink { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup), "Mavi-mor kabuk.lnk"); } }
        const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\OCA";

        public static bool Installed { get { return File.Exists(Exe); } }
        public static bool StartupOn { get { return File.Exists(StartupLink) || OCA.LogonTask.Exists(); } }

        [STAThread]
        static int Main(string[] args)
        {
            bool update = args.Contains("/update"), uninstall = args.Contains("/uninstall"), silent = args.Contains("/silent");
            try
            {
                if (uninstall && !args.Contains("/fromtemp"))
                {
                    // Kurulum klasörü silinebilsin diye kendini geçici klasöre kopyalayıp oradan çalıştır
                    string tmp = Path.Combine(Path.GetTempPath(), "OCA-Uninstall-" + Guid.NewGuid().ToString("N").Substring(0, 6) + ".exe");
                    File.Copy(Assembly.GetExecutingAssembly().Location, tmp, true);
                    Process.Start(new ProcessStartInfo(tmp, "/uninstall /fromtemp" + (silent ? " /silent" : "")) { UseShellExecute = false });
                    return 0;
                }
                if (uninstall && silent) { Uninstall(false, null); return 0; }
                if (update) { Install(StartupOn || !Installed, null); Launch(); return 0; }
                if (silent) { Install(true, null); Launch(); return 0; }
                var app = new Application();
                return app.Run(new SetupWindow(uninstall));
            }
            catch (Exception e)
            {
                if (!silent && !update) MessageBox.Show(e.Message, "OCA", MessageBoxButton.OK, MessageBoxImage.Error);
                return 1;
            }
        }

        // ---------------------------------------------------------------- çalışan kabuğu düzgünce kapat
        // keepTaskbar: kurulum/güncellemede OCA hemen yeniden açılacak; görev çubuğunun otomatik gizlemesi kapatılmasın
        // (kapatılıp açılırsa pencereler bir an yeniden boyutlanır). Kaldırmada tam çıkış: otomatik gizleme de kapanır.
        static void StopShells(Action<string> status, bool keepTaskbar)
        {
            // OCA: kapanma sinyali (görev çubuğu ve Windows ayarları geri yüklenir)
            try
            {
                EventWaitHandle ev;
                if (keepTaskbar && EventWaitHandle.TryOpenExisting("Local\\OCAShellQuitForUpdate", out ev))
                {
                    if (status != null) status(L.T("OCA kapatılıyor…", "Closing OCA…"));
                    ev.Set();
                    WaitExit("OCA", 8000, false);
                }
                // 1.2'den eski OCA yalnızca bu sinyali dinler
                if (Process.GetProcessesByName("OCA").Length > 0 && EventWaitHandle.TryOpenExisting("Local\\OCAShellQuit", out ev))
                {
                    if (status != null) status(L.T("OCA kapatılıyor…", "Closing OCA…"));
                    ev.Set();
                }
            }
            catch { }
            WaitExit("OCA", 10000);
            // Önceki adıyla (Mavi-mor) çalışan kabuk
            WaitExit("MaviMor", 0);
            // Widget tarayıcı pencereleri (OCA ya da Mavi-mor profiliyle açılmış): düzgünce kapat
            CloseWidgetBrowsers();
        }

        static void WaitExit(string name, int ms, bool kill = true)
        {
            var until = DateTime.Now.AddMilliseconds(ms);
            while (DateTime.Now < until && Process.GetProcessesByName(name).Length > 0) Thread.Sleep(200);
            if (!kill) return;
            foreach (var p in Process.GetProcessesByName(name)) { try { p.Kill(); p.WaitForExit(3000); } catch { } }
        }

        // ---- Windows görev çubuğunu tamamen eski hâline getir (OCA çökmüş ya da eski sürüm olsa bile)
        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        struct APPBARDATA { public int cbSize; public IntPtr hWnd; public uint uCallbackMessage, uEdge; public int l, t, r, b; public IntPtr lParam; }
        [System.Runtime.InteropServices.DllImport("shell32.dll")] static extern IntPtr SHAppBarMessage(uint msg, ref APPBARDATA d);
        [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
        static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string cls, string name);
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern int SetWindowRgn(IntPtr h, IntPtr rgn, bool redraw);
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h, int cmd);

        static void RestoreTaskbar()
        {
            try
            {
                foreach (var cls in new[] { "Shell_TrayWnd", "Shell_SecondaryTrayWnd" })
                {
                    IntPtr h = IntPtr.Zero;
                    while ((h = FindWindowEx(IntPtr.Zero, h, cls, null)) != IntPtr.Zero) { SetWindowRgn(h, IntPtr.Zero, true); ShowWindow(h, 8); }   // SW_SHOWNA
                }
                var abd = new APPBARDATA();
                abd.cbSize = System.Runtime.InteropServices.Marshal.SizeOf(typeof(APPBARDATA));
                abd.hWnd = FindWindowEx(IntPtr.Zero, IntPtr.Zero, "Shell_TrayWnd", null);
                abd.lParam = IntPtr.Zero;              // otomatik gizleme kapalı
                SHAppBarMessage(0xA, ref abd);         // ABM_SETSTATE
            }
            catch { }
        }

        // ---- Masaüstü gruplarındaki dosya ve klasörleri masaüstüne geri taşı (OCA'nın "Masaüstüne çıkar"ıyla aynı ad kuralı)
        static void MoveGroupsBack(Action<string> status)
        {
            string root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Masaüstü Grupları");
            if (!Directory.Exists(root)) return;
            string desk = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            if (status != null) status(L.T("Masaüstü gruplarındaki dosyalar masaüstüne taşınıyor…", "Moving files from desktop groups back to the desktop…"));
            Func<string, bool> isIni = p => Path.GetFileName(p).Equals("desktop.ini", StringComparison.OrdinalIgnoreCase);
            foreach (var g in Directory.GetDirectories(root))
            {
                foreach (var src in Directory.GetFileSystemEntries(g))
                {
                    if (isIni(src)) continue;
                    try
                    {
                        string name = Path.GetFileName(src);
                        bool isDir = Directory.Exists(src);
                        string target = Path.Combine(desk, name);
                        for (int k = 2; File.Exists(target) || Directory.Exists(target); k++)
                            target = Path.Combine(desk, (isDir ? name : Path.GetFileNameWithoutExtension(name)) + " (" + k + ")" + (isDir ? "" : Path.GetExtension(name)));
                        if (isDir) FileSystem.MoveDirectory(src, target); else FileSystem.MoveFile(src, target);
                    }
                    catch { }   // taşınamayan (açık/kilitli) dosya grubun klasöründe kalır, silinmez
                }
                // Yalnızca gerçekten boşaldıysa grubun klasörünü sil
                try { if (Directory.GetFileSystemEntries(g).All(isIni)) Directory.Delete(g, true); } catch { }
            }
            try { if (Directory.GetFileSystemEntries(root).Length == 0) Directory.Delete(root); } catch { }
        }

        static void CloseWidgetBrowsers()
        {
            try
            {
                var targets = new[] { @"\OCA\web\ortak", @"\MaviMor\web\ortak" };
                using (var q = new System.Management.ManagementObjectSearcher("SELECT ProcessId, CommandLine FROM Win32_Process WHERE CommandLine LIKE '%web\\\\ortak%'"))
                    foreach (System.Management.ManagementObject o in q.Get())
                    {
                        string cl = o["CommandLine"] as string ?? "";
                        if (cl.Contains("--type=") || !targets.Any(t => cl.IndexOf(t, StringComparison.OrdinalIgnoreCase) >= 0)) continue;
                        try
                        {
                            var p = Process.GetProcessById(Convert.ToInt32(o["ProcessId"]));
                            p.CloseMainWindow();
                            if (!p.WaitForExit(5000)) p.Kill();
                        }
                        catch { }
                    }
            }
            catch { }
        }

        // ---------------------------------------------------------------- kurulum
        public static void Install(bool startWithWindows, Action<string> status)
        {
            StopShells(status, true);
            if (status != null) status(L.T("Dosyalar kopyalanıyor…", "Copying files…"));
            Directory.CreateDirectory(InstallDir);
            Extract("OCA.exe", Exe);
            Extract("LICENSE.txt", Path.Combine(InstallDir, "LICENSE.txt"));
            string self = Assembly.GetExecutingAssembly().Location, un = Path.Combine(InstallDir, "Uninstall.exe");
            if (!string.Equals(self, un, StringComparison.OrdinalIgnoreCase)) Retry(delegate { File.Copy(self, un, true); });

            if (status != null) status(L.T("Kısayollar oluşturuluyor…", "Creating shortcuts…"));
            Shortcut(StartMenuLink, Exe);
            // Windows açılınca: oturum açılır açılmaz başlatan görev (Başlangıç klasörü kısayolu geç çalışıyordu);
            // görev oluşturulamazsa eski yöntem
            if (startWithWindows)
            {
                if (OCA.LogonTask.Create(Exe)) { if (File.Exists(StartupLink)) File.Delete(StartupLink); }
                else Shortcut(StartupLink, Exe);
            }
            else { OCA.LogonTask.Delete(); if (File.Exists(StartupLink)) File.Delete(StartupLink); }
            if (File.Exists(LegacyStartupLink)) try { File.Delete(LegacyStartupLink); } catch { }

            using (var k = Registry.CurrentUser.CreateSubKey(UninstallKey))
            {
                k.SetValue("DisplayName", "OCA");
                k.SetValue("DisplayVersion", Ver);
                k.SetValue("Publisher", "ocaning");
                k.SetValue("DisplayIcon", Exe);
                k.SetValue("InstallLocation", InstallDir);
                k.SetValue("UninstallString", "\"" + un + "\" /uninstall");
                k.SetValue("QuietUninstallString", "\"" + un + "\" /uninstall /silent");
                k.SetValue("URLInfoAbout", "https://github.com/ocaning/OCA");
                k.SetValue("HelpLink", "https://github.com/ocaning/OCA");
                k.SetValue("NoModify", 1, RegistryValueKind.DWord);
                k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
                k.SetValue("EstimatedSize", (int)(new FileInfo(Exe).Length / 1024 + 64), RegistryValueKind.DWord);
                k.SetValue("InstallDate", DateTime.Now.ToString("yyyyMMdd"));
            }
        }

        public static void Launch()
        {
            try { Process.Start(new ProcessStartInfo(Exe) { UseShellExecute = true, WorkingDirectory = InstallDir }); } catch { }
        }

        static void Extract(string resource, string target)
        {
            using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(resource))
            {
                if (s == null) throw new FileNotFoundException(resource);
                var buf = new MemoryStream(); s.CopyTo(buf);
                Retry(delegate { File.WriteAllBytes(target, buf.ToArray()); });
            }
        }

        static void Retry(Action a)
        {
            for (int i = 0; ; i++)
            {
                try { a(); return; }
                catch (IOException) { if (i >= 20) throw; Thread.Sleep(300); }
                catch (UnauthorizedAccessException) { if (i >= 20) throw; Thread.Sleep(300); }
            }
        }

        static void Shortcut(string link, string target)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(link));
            dynamic sh = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
            dynamic l = sh.CreateShortcut(link);
            l.TargetPath = target;
            l.WorkingDirectory = Path.GetDirectoryName(target);
            l.Description = "OCA";
            l.IconLocation = target + ",0";
            l.Save();
        }

        // ---------------------------------------------------------------- kaldırma
        public static void Uninstall(bool removeData, Action<string> status)
        {
            StopShells(status, false);
            RestoreTaskbar();          // görev çubuğu görünür, otomatik gizleme kapalı
            MoveGroupsBack(status);    // gruplardaki dosyalar masaüstüne döner
            if (status != null) status(L.T("Dosyalar kaldırılıyor…", "Removing files…"));
            foreach (var f in new[] { StartMenuLink, StartupLink }) try { if (File.Exists(f)) File.Delete(f); } catch { }
            OCA.LogonTask.Delete();
            try { Registry.CurrentUser.DeleteSubKeyTree(UninstallKey, false); } catch { }
            for (int i = 0; i < 20 && Directory.Exists(InstallDir); i++) { try { Directory.Delete(InstallDir, true); } catch { Thread.Sleep(300); } }
            if (removeData) for (int i = 0; i < 10 && Directory.Exists(DataDir); i++) { try { Directory.Delete(DataDir, true); } catch { Thread.Sleep(300); } }
            // Geçici kaldırıcı kopyası kendini sonra silsin
            try
            {
                string self = Assembly.GetExecutingAssembly().Location;
                if (self.StartsWith(Path.GetTempPath(), StringComparison.OrdinalIgnoreCase))
                    Process.Start(new ProcessStartInfo("cmd.exe", "/c ping 127.0.0.1 -n 3 > nul & del \"" + self + "\"") { CreateNoWindow = true, UseShellExecute = false });
            }
            catch { }
        }
    }

    // ---------------------------------------------------------------- pencere
    class SetupWindow : Window
    {
        readonly bool uninstall;
        readonly TextBlock status;
        readonly Button main, cancel;
        readonly CheckBox option;
        bool done;

        static readonly Color Accent = Color.FromRgb(0x5B, 0x4B, 0xF2), Ink = Color.FromRgb(0x1B, 0x1D, 0x4E), Muted = Color.FromRgb(0x6B, 0x6E, 0x8F);

        public SetupWindow(bool uninstall)
        {
            this.uninstall = uninstall;
            Title = uninstall ? L.T("OCA'yı kaldır", "Uninstall OCA") : L.T("OCA kurulumu", "OCA Setup");
            Width = 460; SizeToContent = SizeToContent.Height; ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Background = new SolidColorBrush(Color.FromRgb(0xF7, 0xF6, 0xFF));
            FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI");
            try { Icon = System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(System.Drawing.Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location).Handle, Int32Rect.Empty, System.Windows.Media.Imaging.BitmapSizeOptions.FromEmptyOptions()); } catch { }

            var st = new StackPanel { Margin = new Thickness(28, 24, 28, 22) };
            var head = new StackPanel { Orientation = Orientation.Horizontal };
            var logo = new Border { Width = 56, Height = 56, CornerRadius = new CornerRadius(16), Background = new LinearGradientBrush(Color.FromRgb(0x35, 0x63, 0xF2), Color.FromRgb(0xB4, 0x8B, 0xFF), 45) };
            logo.Child = new TextBlock { Text = "OCA", FontSize = 17, FontWeight = FontWeights.Bold, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            head.Children.Add(logo);
            var names = new StackPanel { Margin = new Thickness(14, 2, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            names.Children.Add(new TextBlock { Text = "OCA", FontSize = 22, FontWeight = FontWeights.Bold, Foreground = new SolidColorBrush(Ink) });
            names.Children.Add(new TextBlock { Text = L.T("Sürüm ", "Version ") + Setup.Ver, FontSize = 12, Foreground = new SolidColorBrush(Muted) });
            head.Children.Add(names);
            st.Children.Add(head);

            var desc = new TextBlock
            {
                TextWrapping = TextWrapping.Wrap, FontSize = 13, Margin = new Thickness(0, 16, 0, 14), Foreground = new SolidColorBrush(Ink),
                Text = uninstall
                    ? L.T("OCA bu bilgisayardan kaldırılacak. Windows görev çubuğu geri gelir (otomatik gizleme kapanır) ve masaüstü gruplarındaki dosyalar masaüstüne geri taşınır.",
                          "OCA will be removed from this PC. The Windows taskbar comes back (auto-hide turned off) and files in desktop groups are moved back to the desktop.")
                    : L.T("Windows 11 için ada tarzı masaüstü kabuğu: üst bar, dock, Başlat, widget'lar ve masaüstü grupları. Yönetici izni gerekmez.",
                          "An island-style desktop shell for Windows 11: top bar, dock, Start, widgets and desktop groups. No administrator rights needed.")
            };
            st.Children.Add(desc);

            option = new CheckBox
            {
                Content = uninstall ? L.T("Ayarlarımı ve widget verilerimi de sil", "Also delete my settings and widget data") : L.T("Windows açılınca başlat", "Start with Windows"),
                IsChecked = !uninstall, FontSize = 13, Foreground = new SolidColorBrush(Ink), Margin = new Thickness(0, 0, 0, 14)
            };
            st.Children.Add(option);

            status = new TextBlock { FontSize = 12, Foreground = new SolidColorBrush(Muted), TextWrapping = TextWrapping.Wrap, MinHeight = 18 };
            st.Children.Add(status);

            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 14, 0, 0) };
            cancel = MakeButton(L.T("Vazgeç", "Cancel"), false);
            cancel.Click += delegate { Close(); };
            main = MakeButton(uninstall ? L.T("Kaldır", "Uninstall") : (Setup.Installed ? L.T("Yeniden kur", "Reinstall") : L.T("Kur", "Install")), true);
            main.Click += async delegate { if (done) { Close(); return; } await Run(); };
            buttons.Children.Add(cancel); buttons.Children.Add(main);
            st.Children.Add(buttons);
            Content = st;
        }

        Button MakeButton(string text, bool primary)
        {
            var b = new Button
            {
                Content = text, MinWidth = 96, Height = 34, Margin = new Thickness(8, 0, 0, 0), FontSize = 13, FontWeight = FontWeights.SemiBold,
                Background = primary ? new SolidColorBrush(Accent) : new SolidColorBrush(Color.FromRgb(0xE8, 0xE6, 0xF7)),
                Foreground = primary ? Brushes.White : new SolidColorBrush(Ink), BorderThickness = new Thickness(0), Padding = new Thickness(16, 0, 16, 0)
            };
            return b;
        }

        async Task Run()
        {
            main.IsEnabled = false; cancel.IsEnabled = false; option.IsEnabled = false;
            bool opt = option.IsChecked == true;
            Action<string> say = s => Dispatcher.BeginInvoke(new Action(delegate { status.Text = s; }));
            try
            {
                if (uninstall)
                {
                    await Task.Run(() => Setup.Uninstall(opt, say));
                    status.Text = L.T("OCA kaldırıldı.", "OCA has been removed.");
                }
                else
                {
                    await Task.Run(() => Setup.Install(opt, say));
                    Setup.Launch();
                    status.Text = L.T("OCA kuruldu ve başlatıldı. Dock'a sağ tıklayıp \"Hakkında\"dan ayarlara ulaşabilirsin.", "OCA is installed and running. Right-click the dock and choose \"About\" for settings.");
                }
                done = true;
                main.Content = L.T("Kapat", "Close");
                main.IsEnabled = true;
            }
            catch (Exception e)
            {
                status.Text = L.T("Bir sorun oluştu: ", "Something went wrong: ") + e.Message;
                main.IsEnabled = true; cancel.IsEnabled = true; option.IsEnabled = true;
            }
        }
    }
}
