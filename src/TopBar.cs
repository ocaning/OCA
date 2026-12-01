// OCA: üst ada (sol, orta, sağ parçalar)
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.NetworkInformation;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;

namespace OCA
{
    public class TopBar
    {
        public const double Inset = 10, PillH = 32, TopGap = 8;
        public ShellWindow LeftW, CenterW, RightW;
        public Reveal LeftR, CenterR, RightR;
        readonly Dictionary<IntPtr, Border> chipOf = new Dictionary<IntPtr, Border>();

        // Bir pencerenin üst bardaki simgesinin ekrandaki yeri (piksel). Ada gizliyse bile görünürkenki yeri.
        public RECT ChipRect(IntPtr h)
        {
            double s = N.GetSystemMetrics(0) / SystemParameters.PrimaryScreenWidth;
            double x, y, w, hh;
            Border b;
            if (chipOf.TryGetValue(h, out b) && b.IsLoaded && PresentationSource.FromVisual(b) != null)
            {
                var p = b.TransformToAncestor(CenterW).Transform(new Point(0, 0));
                x = CenterW.Left + p.X; y = CenterR.HomeTop + p.Y; w = b.ActualWidth; hh = b.ActualHeight;
            }
            else
            {
                w = 26; hh = 26;
                x = CenterW.Left + CenterW.ActualWidth / 2 - w / 2; y = CenterR.HomeTop + Inset + (PillH - hh) / 2;
            }
            return new RECT { Left = (int)(x * s), Top = (int)(y * s), Right = (int)((x + w) * s), Bottom = (int)((y + hh) * s) };
        }

        static readonly CultureInfo Tr = Lang.Culture;
        TextBlock clock, date, netGlyph, batText, batGlyph, playGlyph, mTitle, mArtist;
        StackPanel tasks, desktops;
        Border musicBox, batBox;
        UIElement musicSep;
        string taskSig = "", deskSig = "";
        readonly List<IntPtr> order = new List<IntPtr>();

        Border leftPill, centerPill, rightPill;

        public TopBar()
        {
            LeftW = MakeWindow(leftPill = (Border)BuildLeft());
            CenterW = MakeWindow(centerPill = (Border)BuildCenter());
            RightW = MakeWindow(rightPill = (Border)BuildRight());
            double home = TopGap - Inset;
            LeftR = new Reveal(LeftW, true, home, Inset);
            CenterR = new Reveal(CenterW, true, home, Inset);
            RightR = new Reveal(RightW, true, home, Inset);
            // Orta ada (saat) hep ortada sabit; yalnızca sol ve sağ ada sürüklenir. Orta ada uzayıp kısaldıkça
            // (açık pencere sayısı) yanlardakiler ona çarpmasın diye yeniden yerleşir.
            CenterW.SizeChanged += delegate { PlaceAll(); };
            foreach (var w in new[] { LeftW, RightW })
            {
                var win = w;
                win.SizeChanged += delegate { Place(win); };
                AttachDrag(win);
            }
            MouseButtonEventHandler look = delegate(object s, MouseButtonEventArgs e) { if (e.Handled) return; e.Handled = true; Look.TopLookMenu(); };
            leftPill.MouseRightButtonUp += look;
            rightPill.MouseRightButtonUp += look;
            Tint();
            ApplyIconSize();
            Media.Changed += UpdateMusic;
            // Çözünürlük/ölçek değişince (açılışta ekran sürücüsü geç hazır olunca da) adaları kayıtlı yerlerine yeniden koy.
            // Kırpma yalnızca ekrana uygulanır, kayıtlı kayma değişmez: ekran sonradan normale dönünce ada eski yerine gelir.
            SystemEvents.DisplaySettingsChanged += delegate
            {
                CenterW.Dispatcher.BeginInvoke(new Action(PlaceAll));
                Later(1500, PlaceAll);
            };
        }

        static void Later(int ms, Action a)
        {
            var t = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ms) };
            t.Tick += delegate { t.Stop(); a(); };
            t.Start();
        }

        public void Show()
        {
            foreach (var w in new[] { LeftW, CenterW, RightW }) { w.Top = TopGap - Inset; w.Show(); }
            PlaceAll();
            Later(3000, PlaceAll);   // oturum açılışında ekran boyutu birkaç saniye içinde değişebilir
        }

        // ---------------------------------------------------------- konum (sürükleyerek sağa sola)
        double DefaultLeft(ShellWindow w)
        {
            double sw = SystemParameters.PrimaryScreenWidth;
            if (w == LeftW) return 12 - Inset;
            if (w == CenterW) return Math.Round((sw - w.ActualWidth) / 2);
            return sw - 12 + Inset - w.ActualWidth;
        }

        int OffsetOf(ShellWindow w) { return w == LeftW ? Look.LeftX : w == RightW ? Look.RightX : 0; }

        void SetOffset(ShellWindow w, int v)
        {
            if (w == LeftW) Look.LeftX = v; else if (w == RightW) Look.RightX = v;
        }

        const double Gap = 8;   // yan ada ile orta ada arasında kalacak en az boşluk

        // Ada varsayılan yerinden kaydırılmış olarak konur. Sol ada kendi yarısında (ekranın sol kenarı ile orta ada
        // arasında), sağ ada da kendi yarısında kalır: orta adanın üstüne binemez, karşı tarafa geçemez. Kırpma yalnızca
        // ekrana uygulanır; kayıtlı kayma değişmez, orta ada kısalınca ada kaydedildiği yere döner.
        public void Place(ShellWindow w)
        {
            double sw = SystemParameters.PrimaryScreenWidth;
            if (w == CenterW) { w.Left = DefaultLeft(w); return; }
            double x = DefaultLeft(w) + OffsetOf(w);
            double cl = CenterW.Left + Inset, cr = CenterW.Left + CenterW.ActualWidth - Inset;   // orta adanın görünen kenarları
            double edgeMin = 4 - Inset, edgeMax = sw - 4 + Inset - w.ActualWidth;
            if (w == LeftW) x = Math.Max(edgeMin, Math.Min(Math.Min(edgeMax, cl - Gap - w.ActualWidth + Inset), x));
            else x = Math.Min(edgeMax, Math.Max(Math.Max(edgeMin, cr + Gap - Inset), x));
            w.Left = Math.Round(x);
        }

        public void PlaceAll() { Place(LeftW); Place(CenterW); Place(RightW); }

        // Adayı basılı tutup yatayda sürükle. 6 px'ten az oynayan basış normal tıklamadır; sürükleme bitince bırakma
        // yutulur ki altındaki düğme (masaüstü numarası, Ara, simge) tetiklenmesin. Varsayılan yerine yakınsa oraya oturur.
        void AttachDrag(ShellWindow w)
        {
            bool down = false, dragging = false;
            POINT p0 = new POINT();
            int off0 = 0;
            w.PreviewMouseLeftButtonDown += delegate { N.GetCursorPos(out p0); off0 = OffsetOf(w); down = true; dragging = false; };
            w.PreviewMouseMove += delegate(object s, MouseEventArgs e)
            {
                if (!down) return;
                if (e.LeftButton != MouseButtonState.Pressed) { down = false; dragging = false; return; }
                POINT p; N.GetCursorPos(out p);
                double sc = Ui.Scale, dx = (p.X - p0.X) / sc, dy = (p.Y - p0.Y) / sc;
                if (!dragging)
                {
                    if (Math.Abs(dx) < 6 && Math.Abs(dy) < 6) return;
                    dragging = true;
                    w.CaptureMouse();
                    w.ForceCursor = true; w.Cursor = Cursors.SizeWE;
                }
                int off = (int)Math.Round(off0 + dx);
                if (Math.Abs(off) < 12) off = 0;   // varsayılan yere mıknatıs
                SetOffset(w, off);
                Place(w);
                SetOffset(w, (int)Math.Round(w.Left - DefaultLeft(w)));   // ekran kenarında kırpıldıysa gerçek kayma
                e.Handled = true;
            };
            Action end = delegate
            {
                if (!dragging) { down = false; return; }
                down = false; dragging = false;
                w.ForceCursor = false; w.Cursor = null;
                if (w.IsMouseCaptured) w.ReleaseMouseCapture();
                Look.Save();
            };
            w.PreviewMouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { if (dragging) e.Handled = true; end(); };
            w.LostMouseCapture += delegate { if (dragging) end(); };
        }

        // ---------------------------------------------------------- görünüm
        public void Tint()
        {
            Look.Fade(leftPill, 0xEE, Look.TopTransparency, "");
            Look.Fade(centerPill, 0xF5, Look.TopTransparency, "");
            Look.Fade(rightPill, 0xEE, Look.TopTransparency, "");
        }

        double IconPx { get { return Math.Round(18 * Look.TopIconSize / 100.0); } }

        // Orta adadaki uygulama simgelerinin boyutu; büyük simgede ada da biraz uzar
        public void ApplyIconSize()
        {
            double h = Math.Max(PillH, IconPx + 14);
            centerPill.Height = h;
            centerPill.CornerRadius = new CornerRadius(h / 2);
            taskSig = "";
            if (lastWins != null) UpdateTasks(lastWins, lastFg);
        }

        List<AppWin> lastWins;
        IntPtr lastFg;

        static ShellWindow MakeWindow(UIElement pill)
        {
            var w = new ShellWindow(true, true);
            w.SizeToContent = SizeToContent.WidthAndHeight;
            var host = new Grid { Margin = new Thickness(Inset) };
            host.Children.Add(pill);
            w.Content = host;
            return w;
        }

        static Border Pill(UIElement content, byte alpha)
        {
            var g = Ui.Glass(PillH / 2, alpha, 14);
            g.Height = PillH;
            g.Child = content;
            return g;
        }

        // ---------------------------------------------------------- sol
        UIElement BuildLeft()
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(4, 0, 6, 0) };
            desktops = new StackPanel { Orientation = Orientation.Horizontal };
            row.Children.Add(desktops);
            row.Children.Add(Ui.Sep(16));
            var search = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(6, 0, 8, 0) };
            search.Children.Add(Ui.G("", 13, Ui.Ink2));
            var st = Ui.T("Ara", 12, FontWeights.SemiBold, Ui.Ink2);
            st.Margin = new Thickness(6, 0, 0, 0);
            search.Children.Add(st);
            var sb = Ui.Button(search, 12, delegate { TopSearch.Open(); });   // Başlat açılmaz: ada yerinde arama kutusu
            sb.Height = 24;
            row.Children.Add(sb);
            UpdateDesktops();
            return Pill(row, 0xEE);
        }

        static int[] DesktopInfo()
        {
            try
            {
                byte[] ids = null, cur = null;
                using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\VirtualDesktops"))
                {
                    if (k != null) { ids = k.GetValue("VirtualDesktopIDs") as byte[]; cur = k.GetValue("CurrentVirtualDesktop") as byte[]; }
                }
                if (cur == null)
                {
                    int sid = System.Diagnostics.Process.GetCurrentProcess().SessionId;
                    using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\SessionInfo\" + sid + @"\VirtualDesktops"))
                        if (k != null) cur = k.GetValue("CurrentVirtualDesktop") as byte[];
                }
                if (ids == null || ids.Length < 16) return new[] { 1, 0 };
                int n = ids.Length / 16, idx = 0;
                if (cur != null && cur.Length == 16)
                    for (int i = 0; i < n; i++)
                    {
                        bool eq = true;
                        for (int j = 0; j < 16; j++) if (ids[i * 16 + j] != cur[j]) { eq = false; break; }
                        if (eq) { idx = i; break; }
                    }
                return new[] { n, idx };
            }
            catch { return new[] { 1, 0 }; }
        }

        public void UpdateDesktops()
        {
            var info = DesktopInfo();
            string sig = info[0] + "/" + info[1];
            if (sig == deskSig) return;
            deskSig = sig;
            desktops.Children.Clear();
            int n = Math.Min(info[0], 6);
            for (int i = 0; i < n; i++)
            {
                int target = i;
                bool cur = i == info[1];
                var t = Ui.T((i + 1).ToString(), 11.5, cur ? FontWeights.Bold : FontWeights.SemiBold, cur ? Colors.White : Ui.Ink2);
                t.HorizontalAlignment = HorizontalAlignment.Center;
                var b = Ui.Button(t, 11, delegate { SwitchDesktop(target); });
                b.Width = 24; b.Height = 24;
                b.Margin = new Thickness(1, 0, 1, 0);
                if (cur) { b.Background = Ui.B(Ui.Accent); b.Tag = "sabit"; }
                desktops.Children.Add(b);
            }
            var plus = Ui.Button(Ui.G("", 10, Ui.Muted), 11, delegate { N.Keys(N.VK_CONTROL, N.VK_LWIN, 0x44); });
            plus.Width = 22; plus.Height = 24;
            plus.ToolTip = Lang.S("Yeni masaüstü");
            desktops.Children.Add(plus);
        }

        void SwitchDesktop(int target)
        {
            var info = DesktopInfo();
            int diff = target - info[1];
            byte dir = diff > 0 ? N.VK_RIGHT : N.VK_LEFT;
            for (int i = 0; i < Math.Abs(diff); i++) N.Keys(N.VK_CONTROL, N.VK_LWIN, dir);
        }

        // ---------------------------------------------------------- orta
        UIElement BuildCenter()
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(14, 0, 4, 0) };
            clock = Ui.T("", 14, FontWeights.Bold, Ui.Ink);
            clock.FontFamily = Ui.Display;
            row.Children.Add(clock);
            date = Ui.T("", 11.5, FontWeights.SemiBold, Ui.Muted);
            date.Margin = new Thickness(8, 0, 0, 0);
            row.Children.Add(date);
            row.Children.Add(Ui.Sep(16));
            tasks = new StackPanel { Orientation = Orientation.Horizontal };
            row.Children.Add(tasks);

            musicSep = Ui.Sep(16);
            row.Children.Add(musicSep);
            var mrow = new StackPanel { Orientation = Orientation.Horizontal };
            var tile = new Border { Width = 22, Height = 22, CornerRadius = new CornerRadius(7), Margin = new Thickness(2, 0, 8, 0) };
            tile.Background = new LinearGradientBrush(Color.FromRgb(0xB4, 0x8B, 0xFF), Color.FromRgb(0x35, 0x63, 0xF2), 45);
            tile.Child = Ui.G("", 11, Colors.White);
            var texts = new StackPanel { VerticalAlignment = VerticalAlignment.Center, MaxWidth = 150 };
            mTitle = Ui.T("", 11.5, FontWeights.SemiBold, Ui.Ink);
            mArtist = Ui.T("", 10, FontWeights.Normal, Ui.Muted);
            mArtist.Margin = new Thickness(0, -2, 0, 0);
            texts.Children.Add(mTitle); texts.Children.Add(mArtist);
            // Simge + başlık: tıklanınca çalan video widget'ı öne gelir (başka yere tıklanınca masaüstüne döner)
            var info = new StackPanel { Orientation = Orientation.Horizontal };
            info.Children.Add(tile); info.Children.Add(texts);
            var infoBtn = Ui.Button(info, 10, delegate { if (App.Widgets != null) App.Widgets.RaiseMedia(Media.Title); });
            infoBtn.ToolTip = Lang.S("Videoyu öne getir");
            mrow.Children.Add(infoBtn);
            playGlyph = Ui.G("", 9, Colors.White);
            var play = Ui.Button(playGlyph, 11, Media.PlayPause);
            play.Width = 22; play.Height = 22; play.Background = Ui.B(Ui.Accent); play.Tag = "sabit";
            play.Margin = new Thickness(10, 0, 2, 0);
            mrow.Children.Add(play);
            var next = Ui.Button(Ui.G("", 10, Ui.Ink2), 11, Media.Next);
            next.Width = 22; next.Height = 22;
            mrow.Children.Add(next);
            musicBox = new Border { CornerRadius = new CornerRadius(12), Background = Ui.B(Color.FromArgb(0x0E, 0x1B, 0x1D, 0x4E)), Padding = new Thickness(2, 2, 2, 2), Height = 26, Child = mrow };
            row.Children.Add(musicBox);
            UpdateMusic();
            Tick();
            var pill = Pill(row, 0xF5);
            pill.MouseRightButtonUp += delegate(object s, MouseButtonEventArgs e) { if (e.Handled) return; e.Handled = true; Look.ClockMenu(); };
            return pill;
        }

        public void Tick()
        {
            var now = DateTime.Now;
            clock.Text = now.ToString("HH:mm", Tr);
            date.Text = now.ToString("ddd d MMM", Tr);
        }

        void UpdateMusic()
        {
            bool on = Media.Has;
            musicBox.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
            musicSep.Visibility = musicBox.Visibility;
            mTitle.Text = Media.Title;
            mArtist.Text = Media.Artist;
            mArtist.Visibility = string.IsNullOrEmpty(Media.Artist) ? Visibility.Collapsed : Visibility.Visible;
            playGlyph.Text = Media.Playing ? "" : "";
        }

        public void UpdateTasks(List<AppWin> wins, IntPtr fg)
        {
            lastWins = wins; lastFg = fg;
            // Kararlı sıra: ilk görüldüğü sıra
            var alive = new HashSet<IntPtr>(wins.Select(w => w.Hwnd));
            order.RemoveAll(h => !alive.Contains(h));
            foreach (var w in wins) if (!order.Contains(w.Hwnd)) order.Add(w.Hwnd);
            var byH = wins.ToDictionary(w => w.Hwnd);
            var shown = order.Where(byH.ContainsKey).Select(h => byH[h]).ToList();

            string sig = fg.ToString() + "|" + string.Join(",", shown.Select(w => w.Hwnd.ToString() + (w.Hwnd == fg ? ":" + w.Title : "")).ToArray());
            if (sig == taskSig) return;
            taskSig = sig;
            tasks.Children.Clear();
            chipOf.Clear();
            int max = 7;
            double isz = IconPx, bh = Math.Max(26, isz + 8);
            foreach (var w in shown.Take(max))
            {
                var win = w;
                bool active = w.Hwnd == fg && !w.Minimized;
                var chip = new StackPanel { Orientation = Orientation.Horizontal };
                var icon = Icons.Get(w.IconName, isz * Ui.Scale > 30 ? 64 : 32);
                if (icon != null) chip.Children.Add(Ui.Img(icon, isz));
                else chip.Children.Add(Ui.G("", Math.Round(isz * 14 / 18), Ui.Ink2));
                if (active)
                {
                    string title = w.Title.Length > 20 ? w.Title.Substring(0, 19) + "…" : w.Title;
                    var t = Ui.T(title, 11.5, FontWeights.SemiBold, Ui.Ink);
                    t.Margin = new Thickness(7, 0, 4, 0);
                    t.MaxWidth = 150;
                    chip.Children.Add(t);
                }
                var b = Ui.Button(chip, 12, delegate { Wins.Toggle(win, win.Hwnd == N.GetForegroundWindow()); });
                b.Height = bh; b.MinWidth = bh;
                b.CornerRadius = new CornerRadius(Math.Max(12, bh / 2 - 1));
                b.Padding = new Thickness(4, 0, 4, 0);
                b.Margin = new Thickness(1, 0, 1, 0);
                b.ToolTip = w.Title;
                chipOf[win.Hwnd] = b;
                if (active) { b.Background = Ui.AccentSoft; b.Tag = "sabit"; }
                b.MouseRightButtonUp += delegate(object s, MouseButtonEventArgs e)
                {
                    e.Handled = true;
                    new PopMenu().Item("", "Pencereyi kapat", delegate { Wins.Close(win.Hwnd); }).ShowAtCursor(false);
                };
                tasks.Children.Add(b);
            }
            if (shown.Count > max)
            {
                var more = Ui.T("+" + (shown.Count - max), 11, FontWeights.SemiBold, Ui.Muted);
                more.Margin = new Thickness(4, 0, 4, 0);
                tasks.Children.Add(more);
            }
            if (shown.Count == 0)
            {
                var none = Ui.T("Açık pencere yok", 11, FontWeights.Normal, Ui.Muted);
                none.Margin = new Thickness(2, 0, 8, 0);
                tasks.Children.Add(none);
            }
        }

        // ---------------------------------------------------------- sağ
        UIElement BuildRight()
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(4, 0, 4, 0) };
            var chevron = Ui.Button(Ui.G("", 11, Ui.Ink2), 11, delegate
            {
                App.TrayPop.Toggle(RightW.Left + RightW.ActualWidth - Inset, TopGap + PillH + 6);
            });
            chevron.Width = 24; chevron.Height = 24; chevron.ToolTip = Lang.S("Gizli simgeler");
            row.Children.Add(chevron);

            var quick = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(6, 0, 6, 0) };
            netGlyph = Ui.G("", 13.5, Ui.Ink);
            quick.Children.Add(netGlyph);
            var vol = Ui.G("", 13.5, Ui.Ink);
            vol.Margin = new Thickness(10, 0, 0, 0);
            quick.Children.Add(vol);
            var bat = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(10, 0, 0, 0) };
            batGlyph = Ui.G("", 13.5, Ui.Ink);
            batText = Ui.T("", 11.5, FontWeights.SemiBold, Ui.Ink);
            batText.Margin = new Thickness(4, 0, 0, 0);
            bat.Children.Add(batGlyph); bat.Children.Add(batText);
            batBox = new Border { Child = bat };
            quick.Children.Add(batBox);
            var qb = Ui.Button(quick, 12, delegate { Flyouts.Open(0x41); });   // Win+A: hızlı ayarlar
            qb.Height = 24; qb.Padding = new Thickness(2, 0, 2, 0); qb.ToolTip = Lang.S("Hızlı ayarlar");
            qb.PreviewMouseLeftButtonDown += delegate { Flyouts.NoteDown(0x41); };
            row.Children.Add(qb);
            row.Children.Add(Ui.Sep(16));
            var bell = Ui.Button(Ui.G("", 13, Ui.Ink), 12, delegate { Flyouts.Open(0x4E); });  // Win+N: bildirimler
            bell.Width = 28; bell.Height = 24; bell.ToolTip = Lang.S("Bildirimler");
            bell.PreviewMouseLeftButtonDown += delegate { Flyouts.NoteDown(0x4E); };
            bell.Margin = new Thickness(0, 0, 2, 0);
            row.Children.Add(bell);
            UpdateSystem();
            return Pill(row, 0xEE);
        }

        public void UpdateSystem()
        {
            try
            {
                bool wifi = false, eth = false;
                foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up) continue;
                    if (ni.NetworkInterfaceType == NetworkInterfaceType.Wireless80211) wifi = true;
                    else if (ni.NetworkInterfaceType == NetworkInterfaceType.Ethernet || ni.NetworkInterfaceType == NetworkInterfaceType.GigabitEthernet) eth = true;
                }
                netGlyph.Text = wifi ? "" : "";
                netGlyph.Opacity = (wifi || eth) ? 1 : 0.4;
            }
            catch { }
            SYSTEM_POWER_STATUS ps;
            if (N.GetSystemPowerStatus(out ps) && (ps.BatteryFlag & 128) == 0 && ps.BatteryLifePercent <= 100)
            {
                batBox.Visibility = Visibility.Visible;
                batText.Text = ps.BatteryLifePercent + "%";
                int p = ps.BatteryLifePercent;
                batGlyph.Text = ps.ACLineStatus == 1 ? "" : p > 90 ? "" : p > 60 ? "" : p > 30 ? "" : p > 10 ? "" : "";
            }
            else batBox.Visibility = Visibility.Collapsed;
        }
    }
}
