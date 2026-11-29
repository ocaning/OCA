// OCA: Başlat menüsü
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace OCA
{
    public class AppEntry
    {
        public string Name;
        public string Path;   // shell:AppsFolder\...
    }

    public partial class StartMenu
    {
        public const double Inset = 14, Wd = 640, Ht = 600;
        public ShellWindow W;
        TextBox search;
        TextBlock placeholder;
        Grid homeView;
        ScrollViewer listView;
        StackPanel listPanel;
        UniformGrid pinGrid, recentGrid;
        StackPanel chips;
        List<AppEntry> apps = new List<AppEntry>();
        bool appsLoaded;
        List<Pin> pins = new List<Pin>();
        string view = "home";
        static readonly CultureInfo Tr = Lang.Culture;
        static string PinFile { get { return System.IO.Path.Combine(App.DataDir, "baslat.txt"); } }

        public bool IsOpen { get { return W.IsVisible; } }
        PopMenu childMenu;
        DateTime dismissedAt = DateTime.MinValue;
        bool swallowUp;

        // Sağ tık menüsü açıkken Başlat'a yapılan ilk tıklama yalnızca menüyü kapatsın (Windows'taki gibi);
        // altındaki uygulama açılmasın, Başlat kapanmasın.
        void SwallowIfMenu(MouseButtonEventArgs e)
        {
            bool open = childMenu != null && childMenu.IsVisible;
            if (!open && (DateTime.Now - dismissedAt).TotalMilliseconds > 300) return;
            if (open) childMenu.CloseMenu();
            dismissedAt = DateTime.MinValue;
            e.Handled = true;
            swallowUp = true;
            W.Activate();
        }

        // Başlat içinden açılan sağ tık menüsü: menü açıkken Başlat kapanmaz.
        // Menüden seçim yapılırsa (ya da Esc) Başlat'a dönülür; başka bir yere tıklanırsa Başlat da kapanır.
        void ShowMenu(PopMenu m) { ShowMenuAt(m, false); }

        void ShowMenuAt(PopMenu m, bool above)
        {
            childMenu = m;
            m.Closed += delegate
            {
                childMenu = null;
                if (!m.Back) dismissedAt = DateTime.Now;   // dışarı tıklanarak kapandı
                App.Log("Baslat menu kapandi: secim=" + m.Back + " onplan=" + Who(N.GetForegroundWindow()));
                W.Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(delegate
                {
                    if (!W.IsVisible) return;
                    if (m.Back) { W.Activate(); N.ForceForeground(W.Handle); return; }
                    IntPtr fg = N.GetForegroundWindow();
                    if (fg != W.Handle) { App.Log("Baslat kapaniyor: menu disari tiklanarak kapandi, onplan=" + Who(fg)); Close(); }
                }));
            };
            m.ShowAtCursor(above);
        }

        public StartMenu()
        {
            W = new ShellWindow(true, false);
            W.Width = Wd + 2 * Inset;
            W.Height = Ht + 2 * Inset;
            var glass = Ui.Glass(22, 0xF2, 26);
            glass.Margin = new Thickness(Inset);
            var root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            glass.Child = root;
            W.Content = glass;

            // Arama
            var sbox = new Border
            {
                Height = 42, CornerRadius = new CornerRadius(12), Margin = new Thickness(22, 20, 22, 0),
                Background = Ui.B(Color.FromArgb(0x0E, 0x1B, 0x1D, 0x4E)), BorderBrush = Ui.B(Color.FromArgb(0x1E, 0x1B, 0x1D, 0x4E)), BorderThickness = new Thickness(1)
            };
            var sgrid = new Grid();
            sgrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(40) });
            sgrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            sgrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var sg = Ui.G("", 15, Ui.Ink2);
            sgrid.Children.Add(sg);
            search = new TextBox
            {
                BorderThickness = new Thickness(0), Background = Brushes.Transparent, FontFamily = Ui.Text, FontSize = 14,
                Foreground = Ui.B(Ui.Ink), VerticalContentAlignment = VerticalAlignment.Center, CaretBrush = Ui.B(Ui.Accent),
                Padding = new Thickness(0)
            };
            Grid.SetColumn(search, 1);
            placeholder = Ui.T("Uygulama, ayar ya da belge ara", 14, FontWeights.Normal, Ui.Muted);
            placeholder.IsHitTestVisible = false;
            Grid.SetColumn(placeholder, 1);
            sgrid.Children.Add(placeholder);
            sgrid.Children.Add(search);
            var esc = new Border { BorderBrush = Ui.B(Color.FromArgb(0x30, 0x1B, 0x1D, 0x4E)), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(5), Padding = new Thickness(6, 1, 6, 1), Margin = new Thickness(0, 0, 12, 0), VerticalAlignment = VerticalAlignment.Center };
            esc.Child = Ui.T("Esc", 10.5, FontWeights.SemiBold, Ui.Muted);
            Grid.SetColumn(esc, 2);
            sgrid.Children.Add(esc);
            sbox.Child = sgrid;
            root.Children.Add(sbox);
            search.TextChanged += delegate { placeholder.Visibility = search.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed; OnSearch(); };
            search.PreviewKeyDown += SearchKey;

            // Sekmeler
            chips = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(22, 14, 22, 4) };
            Grid.SetRow(chips, 1);
            root.Children.Add(chips);
            LoadTabs();
            BuildChips();

            // Ana görünüm
            homeView = new Grid { Margin = new Thickness(22, 6, 22, 0) };
            homeView.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            homeView.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            homeView.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            homeView.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            homeView.Children.Add(Header("Sabitlenmiş", "Tüm uygulamalar", delegate { SetView("apps"); }, 0));
            pinGrid = new UniformGrid { Columns = 6, Margin = new Thickness(-4, 4, -4, 0) };
            Grid.SetRow(pinGrid, 1);
            homeView.Children.Add(pinGrid);
            var rh = Header("Son dosyalar", "Daha fazla", delegate { SetView("docs"); }, 2);
            rh.Margin = new Thickness(0, 12, 0, 0);
            homeView.Children.Add(rh);
            recentGrid = new UniformGrid { Columns = 2, Margin = new Thickness(-4, 4, -4, 0) };
            Grid.SetRow(recentGrid, 3);
            homeView.Children.Add(recentGrid);
            Grid.SetRow(homeView, 2);
            root.Children.Add(homeView);

            // Liste görünümü (arama, tüm uygulamalar, belgeler)
            listPanel = new StackPanel { Margin = new Thickness(18, 4, 18, 8) };
            listView = new ScrollViewer { Content = listPanel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Visibility = Visibility.Collapsed, Margin = new Thickness(4, 4, 4, 0) };
            Grid.SetRow(listView, 2);
            root.Children.Add(listView);

            // Alt bilgi
            var foot = new Border
            {
                Background = Ui.B(Color.FromArgb(0x08, 0x1B, 0x1D, 0x4E)), BorderBrush = Ui.B(Color.FromArgb(0x16, 0x1B, 0x1D, 0x4E)),
                BorderThickness = new Thickness(0, 1, 0, 0), CornerRadius = new CornerRadius(0, 0, 22, 22), Padding = new Thickness(18, 10, 18, 10)
            };
            var fg = new Grid();
            fg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            fg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var user = new StackPanel { Orientation = Orientation.Horizontal };
            string uname = App.Demo ? (Lang.Tr ? "Kullanıcı" : "User") : Environment.UserName;   // tanıtım görüntüsünde gerçek hesap adı görünmesin
            var av = new Border { Width = 32, Height = 32, CornerRadius = new CornerRadius(16), Background = Ui.B(Color.FromRgb(0xE4, 0xE0, 0xFF)) };
            av.Child = Ui.T(uname.Length > 0 ? uname.Substring(0, 1).ToUpper(Tr) : "?", 13, FontWeights.Bold, Ui.AccentDark);
            ((TextBlock)av.Child).HorizontalAlignment = HorizontalAlignment.Center;
            user.Children.Add(av);
            var un = Ui.T(uname, 13, FontWeights.SemiBold, Ui.Ink);
            un.Margin = new Thickness(10, 0, 0, 0);
            user.Children.Add(un);
            var ub = Ui.Button(user, 12, delegate { Close(); Shell.Open("ms-settings:yourinfo"); });
            ub.Padding = new Thickness(4); ub.HorizontalAlignment = HorizontalAlignment.Left;
            fg.Children.Add(ub);
            var right = new StackPanel { Orientation = Orientation.Horizontal };
            var set = Ui.Button(Ui.G("", 15, Ui.Ink2), 10, delegate { Close(); Shell.Open("ms-settings:"); });
            set.Width = 36; set.Height = 36; set.ToolTip = Lang.S("Ayarlar");
            var pow = Ui.Button(Ui.G("", 15, Ui.Ink2), 10, PowerMenu);
            pow.Width = 36; pow.Height = 36; pow.ToolTip = Lang.S("Güç"); pow.Background = Ui.B(Color.FromArgb(0x10, 0x1B, 0x1D, 0x4E)); pow.Tag = "sabit";
            pow.Margin = new Thickness(4, 0, 0, 0);
            right.Children.Add(set); right.Children.Add(pow);
            Grid.SetColumn(right, 1);
            fg.Children.Add(right);
            foot.Child = fg;
            Grid.SetRow(foot, 3);
            root.Children.Add(foot);

            // Odak gidince kapan; ama odağı alan kendi sağ tık menümüzse açık kal
            W.Deactivated += delegate
            {
                W.Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(delegate
                {
                    if (childMenu != null && childMenu.IsVisible) return;
                    if (dialogOpen) return;
                    IntPtr cur = N.GetForegroundWindow();
                    if (cur == W.Handle) return;
                    App.Log("Baslat kapaniyor: odak gitti, onplan=" + Who(cur) + " menu=" + (childMenu != null));
                    Close();
                }));
            };
            W.PreviewMouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { SwallowIfMenu(e); };
            W.PreviewMouseRightButtonDown += delegate(object s, MouseButtonEventArgs e) { SwallowIfMenu(e); };
            W.PreviewMouseUp += delegate(object s, MouseButtonEventArgs e) { if (swallowUp) { swallowUp = false; e.Handled = true; } };
            W.PreviewKeyDown += delegate(object s, KeyEventArgs e)
            {
                if (editingTab >= 0) return;   // sekme adı yazılıyor: tuşlar kutuya gitsin
                if (e.Key == Key.Escape) { e.Handled = true; Close(); }
                else if (!(Keyboard.FocusedElement is TextBox) && e.Key >= Key.A && e.Key <= Key.Z) search.Focus();
            };
            LoadPins();
            SetupTabDrop();
        }

        Grid Header(string title, string link, Action act, int row)
        {
            var g = new Grid { Margin = new Thickness(0, 6, 0, 0) };
            var t = Ui.T(title, 13, FontWeights.Bold, Ui.Ink);
            t.Margin = new Thickness(4, 0, 0, 0);
            g.Children.Add(t);
            var lr = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(10, 3, 6, 3) };
            lr.Children.Add(Ui.T(link, 12, FontWeights.Normal, Ui.Ink2));
            var chev = Ui.G("", 9, Ui.Ink2);
            chev.Margin = new Thickness(6, 1, 0, 0);
            lr.Children.Add(chev);
            var b = Ui.Button(lr, 8, act);
            b.Background = Ui.B(Color.FromArgb(0x0E, 0x1B, 0x1D, 0x4E)); b.Tag = "sabit";
            b.HorizontalAlignment = HorizontalAlignment.Right;
            g.Children.Add(b);
            Grid.SetRow(g, row);
            return g;
        }

        void BuildChips()
        {
            chips.Children.Clear();
            var defs = new[] { new[] { "home", "Tümü" }, new[] { "apps", "Uygulamalar" }, new[] { "docs", "Belgeler" } };
            foreach (var d in defs)
            {
                string key = d[0];
                bool on = key == view;
                var t = Ui.T(d[1], 12.5, on ? FontWeights.SemiBold : FontWeights.Normal, on ? Colors.White : Ui.Ink2);
                var b = Ui.Button(t, 14, delegate
                {
                    search.Text = "";
                    SetView(key);
                });
                b.Height = 30; b.Padding = new Thickness(14, 0, 14, 0); b.Margin = new Thickness(0, 0, 6, 0);
                b.BorderThickness = new Thickness(1);
                if (on) { b.Background = Ui.B(Ui.Accent); b.Tag = "sabit"; }
                else { b.Background = Ui.B(Color.FromArgb(0x0C, 0x1B, 0x1D, 0x4E)); b.BorderBrush = Ui.B(Color.FromArgb(0x14, 0x1B, 0x1D, 0x4E)); b.Tag = "sabit"; }
                chips.Children.Add(b);
            }
            AddTabChips();   // kullanıcının sekmeleri ve "+"
        }

        void SetView(string v)
        {
            view = v;
            if (v.StartsWith("tab:") && CurrentTab == null) view = v = "home";
            BuildChips();
            homeView.Visibility = v == "home" ? Visibility.Visible : Visibility.Collapsed;
            listView.Visibility = v == "home" ? Visibility.Collapsed : Visibility.Visible;
            if (v == "apps") ShowAllApps();
            else if (v == "docs") ShowDocs(40);
            else if (v == "home") RefreshHome();
            else if (CurrentTab != null) ShowTab(CurrentTab);
            listView.ScrollToTop();
        }

        // ------------------------------------------------ aç / kapat
        public void Toggle(bool focusSearch) { if (IsOpen) Close(); else Open(focusSearch); }

        // Tanıtım görüntüsü: ana görünümü hazırla ve pencereyi açmadan içeriğini ver
        public FrameworkElement DemoContent()
        {
            search.Text = "";
            view = "home";
            SetView("home");
            var c = (FrameworkElement)W.Content;
            W.Content = null;
            return c;
        }

        public void Open(bool focusSearch)
        {
            EnsureApps();
            search.Text = "";
            editingTab = -1;
            view = "home";
            SetView("home");
            double sw = SystemParameters.PrimaryScreenWidth, sh = SystemParameters.PrimaryScreenHeight;
            W.Left = Math.Round((sw - W.Width) / 2);
            W.Top = Math.Round(sh - Dock.BottomGap - Dock.PillH - 10 - Ht - Inset);
            App.DockBar.R.ShowNow();
            W.Show();
            W.Activate();
            N.ForceForeground(W.Handle);
            search.Focus();
            Keyboard.Focus(search);
        }

        public void Close()
        {
            if (W.IsVisible) W.Hide();
        }

        void PowerMenu()
        {
            var m = new PopMenu()
                .Item("", "Kilitle", delegate { Close(); N.LockWorkStation(); })
                .Item("", "Oturumu kapat", delegate { Close(); System.Diagnostics.Process.Start("shutdown.exe", "/l"); })
                .Item("", "Uyku", delegate { Close(); N.SetSuspendState(false, false, false); })
                .Line()
                .Item("", "Yeniden başlat", delegate { Close(); System.Diagnostics.Process.Start("shutdown.exe", "/r /t 0"); })
                .Item("", "Kapat", delegate { Close(); System.Diagnostics.Process.Start("shutdown.exe", "/s /t 0"); });
            ShowMenuAt(m, true);   // güç menüsü açıkken Başlat açık kalır (sağ tık menüsü gibi)
        }

        // ------------------------------------------------ uygulamalar
        public void EnsureApps()
        {
            if (appsLoaded) return;
            appsLoaded = true;
            try
            {
                Type t = Type.GetTypeFromProgID("Shell.Application");
                dynamic shell = Activator.CreateInstance(t);
                dynamic folder = shell.NameSpace("shell:AppsFolder");
                var list = new List<AppEntry>();
                foreach (dynamic item in folder.Items())
                {
                    string name = item.Name;
                    string path = item.Path;
                    if (string.IsNullOrEmpty(name) || string.IsNullOrEmpty(path)) continue;
                    string low = name.ToLower(Tr);
                    if (low.Contains("uninstall") || low.StartsWith("kaldır") || low.Contains("kaldırma")) continue;
                    list.Add(new AppEntry { Name = name, Path = "shell:AppsFolder\\" + path });
                }
                Marshal.ReleaseComObject(folder);
                Marshal.ReleaseComObject(shell);
                apps = list.GroupBy(a => a.Name).Select(g => g.First()).OrderBy(a => a.Name, StringComparer.Create(Tr, true)).ToList();
            }
            catch (Exception e) { App.Log("Uygulama listesi alinamadi: " + e.Message); }
            if (!File.Exists(PinFile)) DefaultPins();
        }

        void DefaultPins()
        {
            var wanted = new[] { "Dosya Gezgini", "File Explorer", "Brave", "Claude", "Gemini", "Ayarlar", "Settings", "Microsoft Store",
                "Hesap Makinesi", "Calculator", "Not Defteri", "Notepad", "Fotoğraflar", "Photos", "Terminal", "Excel", "Word", "PowerPoint", "Outlook", "Ekran Alıntısı Aracı", "Snipping Tool" };
            foreach (var w in wanted)
            {
                if (pins.Count >= 12) break;
                var a = apps.FirstOrDefault(x => string.Equals(x.Name, w, StringComparison.OrdinalIgnoreCase));
                if (a != null && !pins.Any(p => p.Path == a.Path)) pins.Add(new Pin { Path = a.Path, Name = a.Name, Key = a.Path.ToLowerInvariant() });
            }
            SavePins();
        }

        void LoadPins()
        {
            pins.Clear();
            if (!File.Exists(PinFile)) return;
            foreach (var line in File.ReadAllLines(PinFile))
            {
                var parts = line.Split('|');
                if (parts.Length >= 2) pins.Add(new Pin { Path = parts[0], Name = parts[1], Key = parts[0].ToLowerInvariant() });
            }
        }

        void SavePins()
        {
            try { File.WriteAllLines(PinFile, pins.Select(p => p.Path + "|" + p.Name).ToArray()); } catch { }
        }

        void PinToStart(AppEntry a)
        {
            if (pins.Any(p => p.Path == a.Path)) return;
            pins.Add(new Pin { Path = a.Path, Name = a.Name, Key = a.Path.ToLowerInvariant() });
            SavePins();
        }

        static string Who(IntPtr h)
        {
            if (h == IntPtr.Zero) return "yok";
            return (N.ClassOf(h) ?? "?") + "/" + System.IO.Path.GetFileName(N.ExeOf(N.PidOf(h)) ?? "?");
        }

        void Launch(string path)
        {
            App.Log("Baslat kapaniyor: uygulama acildi " + path);
            Close();
            Shell.Open(path);
        }

        // ------------------------------------------------ ana görünüm
        void RefreshHome()
        {
            pinGrid.Children.Clear();
            foreach (var p in pins.Take(18))
            {
                var pin = p;
                var cell = new StackPanel { Margin = new Thickness(0, 10, 0, 8) };
                var icon = Icons.Get(p.Path, 48);
                var holder = new Border { Width = 40, Height = 40, HorizontalAlignment = HorizontalAlignment.Center };
                holder.Child = icon != null ? (UIElement)Ui.Img(icon, 36) : Ui.G("", 24, Ui.Ink2);
                cell.Children.Add(holder);
                var t = Ui.T(p.Name, 11.5, FontWeights.Normal, Ui.Ink);
                t.HorizontalAlignment = HorizontalAlignment.Center; t.Margin = new Thickness(4, 7, 4, 0); t.MaxWidth = 92;
                cell.Children.Add(t);
                var b = Ui.Button(cell, 12, delegate { Launch(pin.Path); });
                b.Margin = new Thickness(2);
                b.ToolTip = p.Name;
                b.MouseRightButtonUp += delegate(object s, MouseButtonEventArgs e)
                {
                    e.Handled = true;
                    ShowMenu(new PopMenu()
                        .Item("", "Başlat'tan kaldır", delegate { pins.Remove(pin); SavePins(); RefreshHome(); })
                        .Item("", "Dock'a sabitle", delegate { App.DockBar.AddPin(pin.Path, pin.Name); }),
                        pin.Path, pin.Name);
                };
                pinGrid.Children.Add(b);
            }
            if (pins.Count == 0)
            {
                var hint = Ui.T("Tüm uygulamalar listesinde sağ tıklayıp \"Başlat'a sabitle\" diyebilirsin.", 12, FontWeights.Normal, Ui.Muted);
                hint.Margin = new Thickness(4, 14, 0, 14);
                pinGrid.Children.Add(hint);
            }
            recentGrid.Children.Clear();
            foreach (var f in RecentFiles(6)) recentGrid.Children.Add(FileRow(f));
        }

        UIElement FileRow(FileInfo f)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(8, 7, 8, 7) };
            var ib = new Border { Width = 36, Height = 36, CornerRadius = new CornerRadius(9), Background = Ui.B(Color.FromArgb(0x0E, 0x1B, 0x1D, 0x4E)) };
            var icon = Icons.Get(f.FullName, 32);
            ib.Child = icon != null ? (UIElement)Ui.Img(icon, 24) : Ui.G("", 16, Ui.Ink2);
            row.Children.Add(ib);
            var texts = new StackPanel { Margin = new Thickness(12, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, MaxWidth = 230 };
            texts.Children.Add(Ui.T(f.Name, 12.5, FontWeights.SemiBold, Ui.Ink));
            texts.Children.Add(Ui.T(When(f.LastAccessTime > f.LastWriteTime ? f.LastAccessTime : f.LastWriteTime), 11, FontWeights.Normal, Ui.Muted));
            row.Children.Add(texts);
            var path = f.FullName;
            var b = Ui.Button(row, 12, delegate { Launch(path); });
            b.ToolTip = path;
            b.MouseRightButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                e.Handled = true;
                ShowMenu(new PopMenu().Item("", "Dosya konumunu aç", delegate { Close(); Shell.Reveal(path); }), path, f.Name);
            };
            return b;
        }

        static string When(DateTime t)
        {
            var d = DateTime.Today - t.Date;
            if (d.TotalDays < 1) return Lang.S("Bugün ") + t.ToString("HH:mm", Tr);
            if (d.TotalDays < 2) return "Dün";
            if (d.TotalDays < 7) return (int)d.TotalDays + Lang.S(" gün önce");
            return t.ToString("d MMMM", Tr);
        }

        // Üst bar araması için: Başlat'ı açmadan uygulama ve son dosya listesi
        public List<AppEntry> FindApps(string q, int n)
        {
            EnsureApps();
            return apps.Where(a => Tr.CompareInfo.IndexOf(a.Name, q, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0)
                .OrderBy(a => Tr.CompareInfo.IsPrefix(a.Name, q, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) ? 0 : 1).ThenBy(a => a.Name.Length).Take(n).ToList();
        }
        public List<FileInfo> Recent(int n) { return RecentFiles(n); }

        List<FileInfo> RecentFiles(int n)
        {
            if (App.Demo) return Shots.DemoFiles(n);   // tanıtım görüntüsünde kullanıcının son dosyaları değil, örnekler
            var result = new List<FileInfo>();
            try
            {
                string dir = Environment.GetFolderPath(Environment.SpecialFolder.Recent);
                var links = new DirectoryInfo(dir).GetFiles("*.lnk").OrderByDescending(f => f.LastWriteTime).Take(n * 4);
                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var l in links)
                {
                    string t = Wins.LinkTarget(l.FullName);
                    if (string.IsNullOrEmpty(t) || !File.Exists(t) || seen.Contains(t)) continue;
                    seen.Add(t);
                    result.Add(new FileInfo(t));
                    if (result.Count >= n) break;
                }
            }
            catch { }
            return result;
        }

        // ------------------------------------------------ liste görünümleri
        void ShowAllApps()
        {
            listPanel.Children.Clear();
            listPanel.Children.Add(BackRow("Tüm uygulamalar"));
            string letter = "";
            foreach (var a in apps)
            {
                string l = a.Name.Substring(0, 1).ToUpper(Tr);
                if (!char.IsLetter(l[0])) l = "#";
                if (l != letter)
                {
                    letter = l;
                    var h = Ui.T(l, 12, FontWeights.Bold, Ui.Muted);
                    h.Margin = new Thickness(10, 12, 0, 4);
                    listPanel.Children.Add(h);
                }
                listPanel.Children.Add(AppRow(a));
            }
        }

        UIElement BackRow(string title)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(4, 4, 4, 4) };
            var back = Ui.Button(Ui.G("", 12, Ui.Ink2), 8, delegate { SetView("home"); });
            back.Width = 30; back.Height = 30;
            row.Children.Add(back);
            var t = Ui.T(title, 13, FontWeights.Bold, Ui.Ink);
            t.Margin = new Thickness(8, 0, 0, 0);
            row.Children.Add(t);
            return row;
        }

        UIElement AppRow(AppEntry a)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(8, 5, 8, 5) };
            var holder = new Border { Width = 28, Height = 28 };
            row.Children.Add(holder);
            var t = Ui.T(a.Name, 12.5, FontWeights.Normal, Ui.Ink);
            t.Margin = new Thickness(12, 0, 0, 0);
            row.Children.Add(t);
            var app = a;
            var b = Ui.Button(row, 8, delegate { Launch(app.Path); });
            b.MouseRightButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                e.Handled = true;
                ShowMenu(new PopMenu()
                    .Item("", "Başlat'a sabitle", delegate { PinToStart(app); })
                    .Item("", "Dock'a sabitle", delegate { App.DockBar.AddPin(app.Path, app.Name); }),
                    app.Path, app.Name);
            };
            // Simgeyi sonra yükle ki liste hızlı açılsın
            W.Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(delegate
            {
                var icon = Icons.Get(app.Path, 32);
                holder.Child = icon != null ? (UIElement)Ui.Img(icon, 24) : Ui.G("", 16, Ui.Ink2);
            }));
            return b;
        }

        void ShowDocs(int n)
        {
            listPanel.Children.Clear();
            listPanel.Children.Add(BackRow("Son dosyalar"));
            var grid = new UniformGrid { Columns = 2 };
            foreach (var f in RecentFiles(n)) grid.Children.Add(FileRow(f));
            listPanel.Children.Add(grid);
        }

        void OnSearch()
        {
            string q = search.Text.Trim();
            if (q.Length == 0) { SetView("home"); return; }
            view = "search";
            BuildChips();
            homeView.Visibility = Visibility.Collapsed;
            listView.Visibility = Visibility.Visible;
            listPanel.Children.Clear();
            var hits = apps.Where(a => Tr.CompareInfo.IndexOf(a.Name, q, CompareOptions.IgnoreCase) >= 0)
                .OrderBy(a => Tr.CompareInfo.IsPrefix(a.Name, q, CompareOptions.IgnoreCase) ? 0 : 1).ThenBy(a => a.Name.Length).Take(30).ToList();
            var h = Ui.T(hits.Count > 0 ? "Uygulamalar" : "Uygulama bulunamadı", 12, FontWeights.Bold, Ui.Muted);
            h.Margin = new Thickness(10, 8, 0, 4);
            listPanel.Children.Add(h);
            foreach (var a in hits) listPanel.Children.Add(AppRow(a));
            var web = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(8, 7, 8, 7) };
            web.Children.Add(Ui.G("", 14, Ui.Ink2));
            var wt = Ui.T(Lang.S("Dosyalarda ara: \"") + q + "\"", 12.5, FontWeights.Normal, Ui.Ink);
            wt.Margin = new Thickness(14, 0, 0, 0);
            web.Children.Add(wt);
            string query = q;
            var wb = Ui.Button(web, 8, delegate
            {
                Launch("search-ms:query=" + Uri.EscapeDataString(query) + "&crumb=location:" + Uri.EscapeDataString(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)));
            });
            wb.Margin = new Thickness(0, 10, 0, 0);
            listPanel.Children.Add(wb);
            listView.ScrollToTop();
        }

        void SearchKey(object s, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                e.Handled = true;
                string q = search.Text.Trim();
                if (q.Length == 0) return;
                var hit = apps.Where(a => Tr.CompareInfo.IndexOf(a.Name, q, CompareOptions.IgnoreCase) >= 0)
                    .OrderBy(a => Tr.CompareInfo.IsPrefix(a.Name, q, CompareOptions.IgnoreCase) ? 0 : 1).ThenBy(a => a.Name.Length).FirstOrDefault();
                if (hit != null) Launch(hit.Path);
            }
        }
    }
}
