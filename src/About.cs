// OCA: Hakkında penceresi (dock'a sağ tık → Hakkında), Windows açılışında başlatma ve GitHub Releases'tan güncelleme.
using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace OCA
{
    // ------------------------------------------------------------------ Windows açılışında başlat (Başlangıç klasöründe kısayol)
    public static class Startup
    {
        static string LinkPath { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup), "OCA.lnk"); } }

        // Oturum açılınca hemen başlatan görev (yoksa eski yöntem: Başlangıç klasöründe kısayol)
        public static bool IsOn { get { return File.Exists(LinkPath) || LogonTask.Exists(); } }

        public static void Set(bool on)
        {
            try
            {
                if (!on) { LogonTask.Delete(); if (File.Exists(LinkPath)) File.Delete(LinkPath); return; }
                string exe = Process.GetCurrentProcess().MainModule.FileName;
                if (LogonTask.Create(exe)) { if (File.Exists(LinkPath)) File.Delete(LinkPath); return; }
                App.Log("Oturum acilis gorevi olusturulamadi: Baslangic kisayolu kullaniliyor");
                dynamic sh = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
                dynamic l = sh.CreateShortcut(LinkPath);
                l.TargetPath = exe;
                l.WorkingDirectory = Path.GetDirectoryName(exe);
                l.Description = "OCA";
                l.Save();
            }
            catch (Exception e) { App.Log("Baslangic ayari: " + e.Message); }
        }
    }

    // ------------------------------------------------------------------ Güncelleme (GitHub Releases)
    public static class Updater
    {
        public static bool Auto = true;   // ayarlar.txt: guncelle.otomatik
        static string SettingsFile { get { return Path.Combine(App.DataDir, "ayarlar.txt"); } }
        public static string LatestVersion, LatestUrl;
        static DateTime lastCheck = DateTime.MinValue;
        static bool busy;

        public static void Load()
        {
            try
            {
                if (!File.Exists(SettingsFile)) return;
                foreach (var line in File.ReadAllLines(SettingsFile))
                    if (line.StartsWith("guncelle.otomatik=")) Auto = line.EndsWith("1");
            }
            catch { }
        }

        public static void Save()
        {
            try { File.WriteAllLines(SettingsFile, new[] { "guncelle.otomatik=" + (Auto ? "1" : "0") }); } catch { }
        }

        static Version Parse(string tag)
        {
            var m = Regex.Match(tag ?? "", @"(\d+)\.(\d+)(?:\.(\d+))?");
            if (!m.Success) return null;
            return new Version(int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value), m.Groups[3].Success ? int.Parse(m.Groups[3].Value) : 0);
        }

        // En son sürümü sor: yeni sürüm varsa true; ağ hatasında null
        public static async Task<bool?> Check()
        {
            lastCheck = DateTime.Now;
            try
            {
                string json = await Task.Run(() =>
                {
                    ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
                    using (var wc = new WebClient())
                    {
                        wc.Headers.Add("User-Agent", "OCA-Updater");
                        wc.Headers.Add("Accept", "application/vnd.github+json");
                        wc.Encoding = System.Text.Encoding.UTF8;
                        return wc.DownloadString("https://api.github.com/repos/" + App.Repo + "/releases/latest");
                    }
                });
                var d = new JavaScriptSerializer().DeserializeObject(json) as System.Collections.Generic.Dictionary<string, object>;
                if (d == null) return null;
                string tag = d.ContainsKey("tag_name") ? d["tag_name"] as string : null;
                var v = Parse(tag);
                if (v == null) return null;
                string url = null;
                var assets = d.ContainsKey("assets") ? d["assets"] as object[] : null;
                if (assets != null)
                    foreach (var a in assets)
                    {
                        var ad = a as System.Collections.Generic.Dictionary<string, object>;
                        string n = ad != null && ad.ContainsKey("name") ? ad["name"] as string : "";
                        if (n != null && n.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && n.IndexOf("Setup", StringComparison.OrdinalIgnoreCase) >= 0)
                        { url = ad["browser_download_url"] as string; break; }
                    }
                LatestVersion = v.Major + "." + v.Minor + "." + v.Build;
                LatestUrl = url;
                var cur = new Version(App.Ver.Major, App.Ver.Minor, App.Ver.Build);
                return v > cur && url != null;
            }
            catch (Exception e) { App.Log("Guncelleme denetimi: " + e.Message); return null; }
        }

        // Kurulum dosyasını indir ve sessiz güncelleme kipinde çalıştır: kurulum OCA'yı kapatır, yeniler, yeniden başlatır
        public static async Task<bool> Install(Action<string> status)
        {
            if (busy || LatestUrl == null) return false;
            busy = true;
            try
            {
                if (status != null) status("İndiriliyor…");
                string file = Path.Combine(Path.GetTempPath(), "OCA-Setup-" + LatestVersion + ".exe");
                await Task.Run(() =>
                {
                    ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
                    using (var wc = new WebClient()) { wc.Headers.Add("User-Agent", "OCA-Updater"); wc.DownloadFile(LatestUrl, file); }
                });
                if (status != null) status("Güncelleme kuruluyor, OCA yeniden başlayacak…");
                App.Log("Guncelleme kuruluyor: " + LatestVersion);
                Process.Start(new ProcessStartInfo(file, "/update") { UseShellExecute = true });
                return true;
            }
            catch (Exception e) { App.Log("Guncelleme indirilemedi: " + e.Message); if (status != null) status("İndirilemedi."); return false; }
            finally { busy = false; }
        }

        // Saniyelik döngüden: açılıştan bir dakika sonra ve sonra günde bir kez, otomatik güncelleme açıksa denetle ve kur
        public static async void Tick()
        {
            if (!Auto || busy) return;
            if (lastCheck == DateTime.MinValue) { lastCheck = DateTime.Now.AddHours(-24).AddMinutes(1); return; }
            if ((DateTime.Now - lastCheck).TotalHours < 24) return;
            bool? newer = await Check();
            if (newer == true) await Install(null);
        }
    }

    // ------------------------------------------------------------------ Hakkında penceresi
    public static class About
    {
        static ShellWindow W;

        public static void Show()
        {
            if (W != null && W.IsVisible) { W.Activate(); return; }
            W = new ShellWindow(true, false);
            W.SizeToContent = SizeToContent.WidthAndHeight;
            var glass = Ui.Glass(22, 0xFA, 22);
            glass.Margin = new Thickness(18);
            glass.Padding = new Thickness(26, 22, 26, 20);
            var st = new StackPanel { Width = 360 };

            // Başlık: logo + ad + sürüm
            var head = new StackPanel { Orientation = Orientation.Horizontal };
            var logo = new Border { Width = 54, Height = 54, CornerRadius = new CornerRadius(16) };
            logo.Background = new LinearGradientBrush(Color.FromRgb(0x35, 0x63, 0xF2), Color.FromRgb(0xB4, 0x8B, 0xFF), 45);
            var lt = new TextBlock { Text = "OCA", FontFamily = Ui.Display, FontSize = 17, FontWeight = FontWeights.Bold, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            logo.Child = lt;
            head.Children.Add(logo);
            var names = new StackPanel { Margin = new Thickness(14, 2, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            var title = Ui.T("OCA", 22, FontWeights.Bold, Ui.Ink); title.FontFamily = Ui.Display;
            names.Children.Add(title);
            names.Children.Add(Ui.T(Lang.S("Sürüm ") + App.VerText, 12, FontWeights.Normal, Ui.Muted));
            head.Children.Add(names);
            st.Children.Add(head);

            var desc = Ui.T("Windows 11 için ada tarzı bir masaüstü kabuğu: üst bar, dock, Başlat, widget'lar ve masaüstü grupları.", 12.5, FontWeights.Normal, Ui.Ink2);
            desc.TextWrapping = TextWrapping.Wrap; desc.Margin = new Thickness(0, 14, 0, 10); desc.LineHeight = 18;
            st.Children.Add(desc);

            // GitHub bağlantısı
            var link = new StackPanel { Orientation = Orientation.Horizontal };
            link.Children.Add(Ui.G("", 12, Ui.Accent));
            var lk = Ui.T("github.com/" + App.Repo, 12.5, FontWeights.SemiBold, Ui.Accent); lk.Margin = new Thickness(8, 0, 0, 0);
            link.Children.Add(lk);
            var lb = Ui.Button(link, 8, delegate { Shell.Open("https://github.com/" + App.Repo); });
            lb.Padding = new Thickness(6, 5, 8, 5); lb.HorizontalAlignment = HorizontalAlignment.Left; lb.ToolTip = Lang.S("GitHub sayfası");
            st.Children.Add(lb);

            st.Children.Add(new System.Windows.Shapes.Rectangle { Height = 1, Fill = Ui.B(Color.FromArgb(0x1A, 0x1B, 0x1D, 0x4E)), Margin = new Thickness(0, 12, 0, 10) });

            // Seçenekler
            st.Children.Add(Check("Windows açılınca başlat", Startup.IsOn, delegate(bool v) { Startup.Set(v); }));
            st.Children.Add(Check("Güncellemeleri otomatik yükle", Updater.Auto, delegate(bool v) { Updater.Auto = v; Updater.Save(); }));

            // Güncelleme denetimi
            var urow = new DockPanel { Margin = new Thickness(0, 12, 0, 0), LastChildFill = true };
            var ustatus = Ui.T("", 11.5, FontWeights.Normal, Ui.Muted);
            ustatus.VerticalAlignment = VerticalAlignment.Center; ustatus.TextWrapping = TextWrapping.Wrap;
            Border updateNow = null;
            Action<string> setStatus = s => { ustatus.Text = Lang.S(s); };
            var check = Pill("Güncellemeleri denetle", async delegate
            {
                setStatus("Denetleniyor…");
                bool? r = await Updater.Check();
                if (r == null) setStatus("Güncelleme denetlenemedi.");
                else if (r == false) setStatus("OCA güncel.");
                else { ustatus.Text = Lang.S("Yeni sürüm: ") + Updater.LatestVersion; if (updateNow != null) updateNow.Visibility = Visibility.Visible; }
            });
            DockPanel.SetDock(check, System.Windows.Controls.Dock.Left);
            urow.Children.Add(check);
            updateNow = Pill("Şimdi güncelle", async delegate { await Updater.Install(setStatus); });
            updateNow.Visibility = Visibility.Collapsed; updateNow.Margin = new Thickness(8, 0, 0, 0);
            DockPanel.SetDock(updateNow, System.Windows.Controls.Dock.Left);
            urow.Children.Add(updateNow);
            ustatus.Margin = new Thickness(10, 0, 0, 0);
            urow.Children.Add(ustatus);
            st.Children.Add(urow);

            // Alt satır: lisans, kaldır, kapat
            var foot = new DockPanel { Margin = new Thickness(0, 16, 0, 0) };
            var close = Pill("Kapat", delegate { W.Close(); });
            DockPanel.SetDock(close, System.Windows.Controls.Dock.Right);
            foot.Children.Add(close);
            string uninstaller = Path.Combine(Path.GetDirectoryName(Process.GetCurrentProcess().MainModule.FileName), "Uninstall.exe");
            if (File.Exists(uninstaller))
            {
                var un = Pill("Kaldır…", delegate { try { Process.Start(new ProcessStartInfo(uninstaller, "/uninstall") { UseShellExecute = true }); } catch { } W.Close(); });
                un.Margin = new Thickness(0, 0, 8, 0);
                DockPanel.SetDock(un, System.Windows.Controls.Dock.Right);
                foot.Children.Add(un);
            }
            var lic = Ui.T("Lisans: MIT", 11, FontWeights.Normal, Ui.Muted); lic.VerticalAlignment = VerticalAlignment.Center;
            foot.Children.Add(lic);
            st.Children.Add(foot);

            glass.Child = st;
            W.Content = glass;
            W.KeyDown += delegate(object s, KeyEventArgs e) { if (e.Key == Key.Escape) W.Close(); };
            W.Loaded += delegate
            {
                W.Left = Math.Round((SystemParameters.PrimaryScreenWidth - W.ActualWidth) / 2);
                W.Top = Math.Round((SystemParameters.PrimaryScreenHeight - W.ActualHeight) / 2);
            };
            W.Left = -9999; W.Top = -9999;
            W.Show();
            W.Activate();
        }

        static Border Pill(string text, Action act)
        {
            var t = Ui.T(text, 12, FontWeights.SemiBold, Ui.Ink);
            var b = Ui.Button(t, 10, act);
            b.Padding = new Thickness(12, 6, 12, 6);
            b.Background = Ui.B(Color.FromArgb(0x14, 0x1B, 0x1D, 0x4E));
            b.Tag = "sabit";
            return b;
        }

        static UIElement Check(string text, bool value, Action<bool> changed)
        {
            bool on = value;
            var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 4, 0, 4) };
            var box = new Border { Width = 18, Height = 18, CornerRadius = new CornerRadius(5), BorderThickness = new Thickness(1.5), VerticalAlignment = VerticalAlignment.Center };
            var tick = Ui.G("", 11, Colors.White);
            tick.HorizontalAlignment = HorizontalAlignment.Center; tick.VerticalAlignment = VerticalAlignment.Center;
            box.Child = tick;
            Action paint = delegate
            {
                box.Background = on ? Ui.B(Ui.Accent) : Ui.White(0xFF);
                box.BorderBrush = on ? Ui.B(Ui.Accent) : Ui.B(Color.FromArgb(0x50, 0x1B, 0x1D, 0x4E));
                tick.Visibility = on ? Visibility.Visible : Visibility.Hidden;
            };
            paint();
            row.Children.Add(box);
            var t = Ui.T(text, 12.5, FontWeights.Normal, Ui.Ink); t.Margin = new Thickness(10, 0, 0, 0); t.VerticalAlignment = VerticalAlignment.Center;
            row.Children.Add(t);
            var b = Ui.Button(row, 8, delegate { on = !on; paint(); changed(on); });
            b.Padding = new Thickness(4, 2, 8, 2); b.HorizontalAlignment = HorizontalAlignment.Left; b.Tag = "sabit";
            return b;
        }
    }
}
