// OCA: üst bardaki "Ara" — Başlat açılmaz; ada yerinde bir arama kutusuna dönüşür, yazdıkça hemen altında
// öneriler çıkar (uygulamalar, ayarlar, son dosyalar, dosyalarda/web'de ara). ↑/↓ seç, Enter aç, Esc kapat.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace OCA
{
    public static class TopSearch
    {
        static ShellWindow W;
        static TextBox box;
        static Border results;
        static StackPanel list;
        static readonly List<Border> rows = new List<Border>();
        static readonly List<Action> acts = new List<Action>();
        static int sel;
        static DispatcherTimer debounce;
        static bool closing;
        static readonly CultureInfo Tr = new CultureInfo("tr-TR");
        const double Wd = 430;

        public static bool IsOpen { get { return W != null && W.IsVisible; } }

        // Ayarlar: ad | ek anahtar kelimeler | adres
        static readonly string[][] Settings =
        {
            new[] { "Ekran", "parlaklık çözünürlük gece ışığı ölçek monitör", "ms-settings:display" },
            new[] { "Ses", "hoparlör mikrofon ses düzeyi", "ms-settings:sound" },
            new[] { "Bluetooth ve cihazlar", "kulaklık eşleştir", "ms-settings:bluetooth" },
            new[] { "Wi-Fi", "kablosuz wifi internet", "ms-settings:network-wifi" },
            new[] { "Ağ ve İnternet", "internet ethernet vpn", "ms-settings:network" },
            new[] { "Bildirimler", "rahatsız etmeyin odak", "ms-settings:notifications" },
            new[] { "Güç ve pil", "uyku pil enerji", "ms-settings:powersleep" },
            new[] { "Depolama", "disk alan temizle", "ms-settings:storagesense" },
            new[] { "Yüklü uygulamalar", "kaldır program", "ms-settings:appsfeatures" },
            new[] { "Varsayılan uygulamalar", "tarayıcı varsayılan", "ms-settings:defaultapps" },
            new[] { "Başlangıç uygulamaları", "açılışta başlangıç", "ms-settings:startupapps" },
            new[] { "Kişiselleştirme", "görünüm", "ms-settings:personalization" },
            new[] { "Arka plan", "duvar kağıdı", "ms-settings:personalization-background" },
            new[] { "Renkler", "koyu açık tema rengi", "ms-settings:colors" },
            new[] { "Temalar", "tema", "ms-settings:themes" },
            new[] { "Tarih ve saat", "saat dilimi", "ms-settings:dateandtime" },
            new[] { "Dil ve bölge", "dil klavye bölge", "ms-settings:regionlanguage" },
            new[] { "Klavye", "yazma", "ms-settings:typing" },
            new[] { "Fare", "imleç dokunmatik", "ms-settings:mousetouchpad" },
            new[] { "Yazıcılar ve tarayıcılar", "yazıcı", "ms-settings:printers" },
            new[] { "Windows Update", "güncelleme güncelleştirme", "ms-settings:windowsupdate" },
            new[] { "Gizlilik ve güvenlik", "izin kamera konum", "ms-settings:privacy" },
            new[] { "Windows Güvenliği", "virüs defender güvenlik duvarı", "windowsdefender:" },
            new[] { "Hesaplar", "kullanıcı oturum parola", "ms-settings:yourinfo" },
            new[] { "Erişilebilirlik", "büyüteç metin boyutu", "ms-settings:easeofaccess" },
            new[] { "Oyun", "oyun çubuğu", "ms-settings:gaming" },
            new[] { "Sistem hakkında", "bilgisayar adı sürüm", "ms-settings:about" },
            new[] { "Denetim Masası", "control panel", "control.exe" },
            new[] { "Görev Yöneticisi", "işlem süreç", "taskmgr.exe" }
        };

        static bool Has(string text, string q) { return Tr.CompareInfo.IndexOf(text ?? "", q, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0; }
        static bool Starts(string text, string q) { return Tr.CompareInfo.IsPrefix(text ?? "", q, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace); }

        public static void Open()
        {
            if (IsOpen) { W.Activate(); box.Focus(); return; }
            Build();
            var left = App.Top.LeftW;
            // Ada yerinde: kutu, sol adanın tam üstüne gelir
            W.Left = Math.Max(0, Math.Min(left.Left, SystemParameters.PrimaryScreenWidth - W.Width));   // ada sağa taşınmışsa ekrana sığsın
            W.Top = App.Top.LeftR.HomeTop;
            closing = false;
            W.Show();
            W.Activate();
            N.ForceForeground(W.Handle);
            box.Text = "";
            Refresh();
            box.Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(delegate { box.Focus(); Keyboard.Focus(box); }));
        }

        public static void Close()
        {
            if (W == null || closing) return;
            closing = true;
            W.Hide();
        }

        static void Build()
        {
            if (W != null) return;
            W = new ShellWindow(true, false);
            W.SizeToContent = SizeToContent.Height;
            W.Width = Wd + 2 * TopBar.Inset;
            var stack = new StackPanel { Margin = new Thickness(TopBar.Inset) };

            // Arama kutusu (sol ada ile aynı boy ve köşe)
            var pill = Ui.Glass(TopBar.PillH / 2, 0xF8, 14);
            pill.Height = TopBar.PillH;
            var dock = new DockPanel { Margin = new Thickness(12, 0, 8, 0) };
            var g = Ui.G("", 13, Ui.Ink2);
            g.VerticalAlignment = VerticalAlignment.Center;
            dock.Children.Add(g);
            var hint = Ui.T("Uygulama, ayar ya da dosya ara", 12.5, FontWeights.Normal, Ui.Muted);
            hint.IsHitTestVisible = false;
            hint.VerticalAlignment = VerticalAlignment.Center;
            hint.Margin = new Thickness(10, 0, 0, 0);
            box = new TextBox
            {
                BorderThickness = new Thickness(0), Background = Brushes.Transparent, Foreground = Ui.B(Ui.Ink),
                FontFamily = Ui.Text, FontSize = 13, VerticalContentAlignment = VerticalAlignment.Center,
                Margin = new Thickness(6, 0, 0, 0), CaretBrush = Ui.B(Ui.Accent)
            };
            var field = new Grid();
            field.Children.Add(hint);
            field.Children.Add(box);
            dock.Children.Add(field);
            pill.Child = dock;
            stack.Children.Add(pill);

            // Öneriler (kutunun hemen altında)
            list = new StackPanel { Margin = new Thickness(6) };
            results = Ui.Glass(16, 0xF6, 18);
            results.Margin = new Thickness(0, 8, 0, 0);
            results.Child = list;
            results.Visibility = Visibility.Collapsed;
            stack.Children.Add(results);
            W.Content = stack;

            box.TextChanged += delegate
            {
                hint.Visibility = box.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
                if (debounce == null)
                {
                    debounce = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(70) };
                    debounce.Tick += delegate { debounce.Stop(); Refresh(); };
                }
                debounce.Stop(); debounce.Start();
            };
            box.PreviewKeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.Key == Key.Escape) { e.Handled = true; Close(); }
                else if (e.Key == Key.Down) { e.Handled = true; Select(sel + 1); }
                else if (e.Key == Key.Up) { e.Handled = true; Select(sel - 1); }
                else if (e.Key == Key.Enter) { e.Handled = true; if (debounce != null && debounce.IsEnabled) { debounce.Stop(); Refresh(); } Run(sel); }
            };
            // Odak gidince kapan (Windows odak geçişini bitirdikten sonra)
            W.Deactivated += delegate { W.Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(Close)); };
        }

        static void Refresh()
        {
            list.Children.Clear(); rows.Clear(); acts.Clear();
            string q = box.Text.Trim();
            if (q.Length == 0) { results.Visibility = Visibility.Collapsed; return; }

            var apps = App.Start.FindApps(q, 6);
            if (apps.Count > 0) Header("Uygulamalar");
            foreach (var a in apps)
            {
                var app = a;
                var icon = Icons.Get(app.Path, 32);
                Row(icon != null ? (UIElement)Ui.Img(icon, 20) : Ui.G("", 15, Ui.Ink2), app.Name, null, delegate { Shell.Open(app.Path); });
            }

            var sets = Settings.Where(s => Has(s[0], q) || Has(s[1], q))
                               .OrderBy(s => Starts(s[0], q) ? 0 : Has(s[0], q) ? 1 : 2).Take(4).ToList();
            if (sets.Count > 0) Header("Ayarlar");
            foreach (var s in sets) { var uri = s[2]; Row(Ui.G("", 15, Ui.Ink2), s[0], null, delegate { Shell.Open(uri); }); }

            var files = App.Start.Recent(60).Where(f => Has(f.Name, q)).Take(4).ToList();
            if (files.Count > 0) Header("Son dosyalar");
            foreach (var f in files)
            {
                string path = f.FullName;
                var icon = Icons.Get(path, 32);
                Row(icon != null ? (UIElement)Ui.Img(icon, 20) : Ui.G("", 15, Ui.Ink2), f.Name, f.DirectoryName, delegate { Shell.Open(path); });
            }

            Header("Diğer");
            string query = q;
            Row(Ui.G("", 15, Ui.Ink2), Lang.S("Dosyalarda ara: \"") + q + "\"", null, delegate
            {
                Shell.Open("search-ms:query=" + Uri.EscapeDataString(query) + "&crumb=location:" + Uri.EscapeDataString(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)));
            });
            Row(Ui.G("", 15, Ui.Ink2), Lang.S("Web'de ara: \"") + q + "\"", null, delegate { Shell.Open("https://www.google.com/search?q=" + Uri.EscapeDataString(query)); });

            results.Visibility = Visibility.Visible;
            Select(0);
        }

        static void Header(string text)
        {
            var h = Ui.T(text, 11, FontWeights.Bold, Ui.Muted);
            h.Margin = new Thickness(10, list.Children.Count == 0 ? 4 : 10, 0, 3);
            list.Children.Add(h);
        }

        static void Row(UIElement icon, string title, string sub, Action act)
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(8, 6, 10, 6) };
            var ib = new Grid { Width = 22, Height = 22, VerticalAlignment = VerticalAlignment.Center };
            ib.Children.Add(icon);
            sp.Children.Add(ib);
            var texts = new StackPanel { Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            var t = Ui.T(title, 12.5, FontWeights.Normal, Ui.Ink);
            t.TextTrimming = TextTrimming.CharacterEllipsis; t.MaxWidth = Wd - 70;
            texts.Children.Add(t);
            if (!string.IsNullOrEmpty(sub))
            {
                var st = Ui.T(sub, 10.5, FontWeights.Normal, Ui.Muted);
                st.TextTrimming = TextTrimming.CharacterEllipsis; st.MaxWidth = Wd - 70;
                texts.Children.Add(st);
            }
            sp.Children.Add(texts);
            int index = acts.Count;
            var b = Ui.Button(sp, 9, delegate { Run(index); });
            b.MouseEnter += delegate { Select(index); };
            rows.Add(b);
            acts.Add(act);
            list.Children.Add(b);
        }

        static void Select(int i)
        {
            if (rows.Count == 0) return;
            sel = Math.Max(0, Math.Min(rows.Count - 1, i));
            for (int k = 0; k < rows.Count; k++)
            {
                rows[k].Tag = k == sel ? "sabit" : null;   // seçili satır vurgulu kalsın (üzerine gelme rengi değiştirmesin)
                rows[k].Background = k == sel ? Ui.AccentSoft : Ui.HitClear;
            }
        }

        static void Run(int i)
        {
            if (i < 0 || i >= acts.Count) return;
            var a = acts[i];
            Close();
            try { a(); } catch (Exception e) { App.Log("Arama: " + e.Message); }
        }
    }
}
