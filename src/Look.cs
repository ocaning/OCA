// OCA: dock ve saat adası görünüm ayarları (saydamlık, hep önde kal)
using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;

namespace OCA
{
    // Ayar dosyasını çökmeye dayanıklı yaz/oku. Doğrudan üzerine yazarken mavi ekran ya da elektrik kesilirse dosya boş
    // ya da NUL baytlarla dolu kalabiliyor ve açılışta ayarlar (adaların yeri dahil) sıfırlanıyordu. Önce .tmp'ye yazılıp
    // diske boşaltılır, sonra tek adımda yer değiştirilir; önceki sürüm .bak olarak kalır.
    public static class SafeFile
    {
        public static void Write(string path, string[] lines)
        {
            string tmp = path + ".tmp";
            using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                var w = new StreamWriter(fs, new System.Text.UTF8Encoding(false));
                foreach (var l in lines) w.WriteLine(l);
                w.Flush();
                fs.Flush(true);
            }
            if (File.Exists(path)) File.Replace(tmp, path, path + ".bak", true);
            else File.Move(tmp, path);
        }

        // Asıl dosya yoksa, boşsa ya da bozuksa yedekten oku; ikisi de kullanılamazsa null
        public static string[] Read(string path)
        {
            foreach (var p in new[] { path, path + ".bak" })
            {
                try
                {
                    if (!File.Exists(p)) continue;
                    string text = File.ReadAllText(p);
                    if (text.Trim().Length == 0 || text.IndexOf('\0') >= 0) continue;
                    return text.Replace("\r", "").Split('\n');
                }
                catch { }
            }
            return null;
        }
    }

    public static class Look
    {
        public static int DockTransparency;     // 0 = opak, 100 = tamamen saydam (simgeler kalır)
        public static bool DockPinned, ClockPinned;
        public static string DockColor = "";     // widget/grup paletindeki anahtar ("" = beyaz)
        public static int DockSize = 100;        // yüzde (70–140)
        public static int TextSize = 100;        // OCA yazı boyutu, yüzde (80–150), Windows ayarından bağımsız
        public static int TopTransparency;      // üst adalar: 0 = opak, 100 = tamamen saydam (içindekiler kalır)
        public static int TopIconSize = 100;     // orta adadaki uygulama simgeleri, yüzde (70–170)
        public static int LeftX, CenterX, RightX; // üst adaların varsayılan yerinden yatay kayması (DIP)

        static string FilePath { get { return Path.Combine(App.DataDir, "gorunum.txt"); } }

        public static void Load()
        {
            try
            {
                var lines = SafeFile.Read(FilePath);
                if (lines == null) return;
                foreach (var line in lines)
                {
                    int i = line.IndexOf('=');
                    if (i <= 0) continue;
                    string k = line.Substring(0, i).Trim(), v = line.Substring(i + 1).Trim();
                    int n;
                    if (k == "dock.saydamlik" && int.TryParse(v, out n)) DockTransparency = Math.Max(0, Math.Min(100, n));
                    else if (k == "dock.onde") DockPinned = v == "1";
                    else if (k == "saat.onde") ClockPinned = v == "1";
                    else if (k == "dock.renk") DockColor = v;
                    else if (k == "dock.boyut" && int.TryParse(v, out n)) DockSize = Math.Max(70, Math.Min(140, n));
                    else if (k == "metin.boyutu" && int.TryParse(v, out n)) TextSize = Math.Max(80, Math.Min(150, n));
                    else if (k == "ada.saydamlik" && int.TryParse(v, out n)) TopTransparency = Math.Max(0, Math.Min(100, n));
                    else if (k == "ada.simge" && int.TryParse(v, out n)) TopIconSize = Math.Max(70, Math.Min(170, n));
                    else if (k == "ada.sol.x" && int.TryParse(v, out n)) LeftX = n;
                    else if (k == "ada.orta.x" && int.TryParse(v, out n)) CenterX = n;
                    else if (k == "ada.sag.x" && int.TryParse(v, out n)) RightX = n;
                }
            }
            catch (Exception e) { App.Log("Gorunum okunamadi: " + e.Message); }
            Ui.TextScale = TextSize / 100.0;   // pencereler oluşturulmadan önce: yazılar baştan doğru boyda gelsin
        }

        public static void Save()
        {
            try
            {
                SafeFile.Write(FilePath, new[]
                {
                    "dock.saydamlik=" + DockTransparency,
                    "dock.onde=" + (DockPinned ? "1" : "0"),
                    "saat.onde=" + (ClockPinned ? "1" : "0"),
                    "dock.renk=" + (DockColor ?? ""),
                    "dock.boyut=" + DockSize,
                    "metin.boyutu=" + TextSize,
                    "ada.saydamlik=" + TopTransparency,
                    "ada.simge=" + TopIconSize,
                    "ada.sol.x=" + LeftX,
                    "ada.orta.x=" + CenterX,
                    "ada.sag.x=" + RightX
                });
            }
            catch { }
        }

        // Ayarları açık pencerelere uygula
        public static void Apply()
        {
            if (App.DockBar != null) { App.DockBar.R.Pinned = DockPinned; App.DockBar.Tint(); App.DockBar.ApplySize(); }
            if (App.Top != null) App.Top.CenterR.Pinned = ClockPinned;
        }

        // Cam kartı saydamlığa göre boya: arka plan, kenarlık ve gölge birlikte söner
        public static void Fade(Border glass, byte alpha, int transparency, string colorKey)
        {
            double vis = 1 - Math.Max(0, Math.Min(100, transparency)) / 100.0;
            var c = Pal.Color(colorKey);
            glass.Background = Ui.B(Color.FromArgb((byte)Math.Round(alpha * vis), c.R, c.G, c.B));
            glass.BorderBrush = Ui.B(Color.FromArgb((byte)Math.Round(0x24 * vis), 0x1B, 0x1D, 0x4E));
            var ds = glass.Effect as DropShadowEffect;
            if (ds != null) ds.Opacity = 0.20 * vis;
        }

        const string Check = "";

        // Dock'un sağ tık menüsünden açılan görünüm paneli
        public static void DockLookMenu()
        {
            var m = new PopMenu();
            // Renk paleti (widget ve gruplarla aynı tonlar)
            var ctitle = Ui.T("Dock rengi", 11.5, FontWeights.SemiBold, Ui.Muted);
            ctitle.Margin = new Thickness(10, 8, 10, 2);
            var row = new WrapPanel { Width = 4 * 36, Margin = new Thickness(6, 4, 6, 2) };
            var dots = new System.Collections.Generic.List<System.Windows.Shapes.Ellipse>();
            Action ring = delegate
            {
                for (int i = 0; i < dots.Count; i++)
                {
                    bool cur = Pal.Keys[i] == (DockColor ?? "");
                    dots[i].Stroke = cur ? Ui.B(Ui.Accent) : Ui.B(Color.FromArgb(0x30, 0x1B, 0x1D, 0x4E));
                    dots[i].StrokeThickness = cur ? 2.5 : 1;
                }
            };
            foreach (var key in Pal.Keys)
            {
                string k = key;
                var dot = new System.Windows.Shapes.Ellipse { Width = 24, Height = 24, Fill = Ui.B(Pal.Color(k)) };
                dots.Add(dot);
                var b = Ui.Button(dot, 16, delegate { DockColor = k; ring(); if (App.DockBar != null) App.DockBar.Tint(); Save(); });
                b.Width = 34; b.Height = 34; b.Margin = new Thickness(1); b.ToolTip = Pal.Name(k);
                row.Children.Add(b);
            }
            ring();
            var head = new System.Windows.Controls.DockPanel { Margin = new Thickness(10, 8, 10, 0), Width = 180 };
            var val = Ui.T(DockTransparency + "%", 11, FontWeights.Normal, Ui.Muted);
            System.Windows.Controls.DockPanel.SetDock(val, System.Windows.Controls.Dock.Right);
            head.Children.Add(val);
            head.Children.Add(Ui.T("Dock saydamlığı", 11.5, FontWeights.SemiBold, Ui.Muted));
            var slider = new Slider { Minimum = 0, Maximum = 100, Value = DockTransparency, Width = 180, Margin = new Thickness(10, 4, 10, 6), IsSnapToTickEnabled = true, TickFrequency = 5, Foreground = Ui.B(Ui.Accent) };
            slider.ValueChanged += delegate
            {
                DockTransparency = (int)slider.Value;
                val.Text = DockTransparency + "%";
                if (App.DockBar != null) App.DockBar.Tint();
            };
            slider.PreviewMouseUp += delegate { Save(); };

            // Dock boyutu
            var shead = new System.Windows.Controls.DockPanel { Margin = new Thickness(10, 4, 10, 0), Width = 180 };
            var sval = Ui.T(DockSize + "%", 11, FontWeights.Normal, Ui.Muted);
            System.Windows.Controls.DockPanel.SetDock(sval, System.Windows.Controls.Dock.Right);
            shead.Children.Add(sval);
            shead.Children.Add(Ui.T("Dock boyutu", 11.5, FontWeights.SemiBold, Ui.Muted));
            var sslider = new Slider { Minimum = 70, Maximum = 140, Value = DockSize, Width = 180, Margin = new Thickness(10, 4, 10, 6), IsSnapToTickEnabled = true, TickFrequency = 5, Foreground = Ui.B(Ui.Accent) };
            sslider.ValueChanged += delegate
            {
                DockSize = (int)sslider.Value;
                sval.Text = DockSize + "%";
                if (App.DockBar != null) App.DockBar.ApplySize();
            };
            sslider.PreviewMouseUp += delegate { Save(); };
            var note = Ui.T("Hep önde açıkken, üzerinde pencere varsa dock %25 küçülür; fare yaklaşınca büyür.", 10, FontWeights.Normal, Ui.Muted);
            note.TextWrapping = TextWrapping.Wrap; note.MaxWidth = 180; note.Margin = new Thickness(10, 0, 10, 4);

            m.Closed += delegate { Save(); };
            m.Custom(ctitle).Custom(row).Custom(head).Custom(slider).Custom(shead).Custom(sslider).Custom(note).Line()
             .Item(DockPinned ? Check : "", "Dock hep önde kalsın", delegate { DockPinned = !DockPinned; Save(); Apply(); })
             .Item(ClockPinned ? Check : "", "Saat adası hep önde kalsın", delegate { ClockPinned = !ClockPinned; Save(); Apply(); })
             .ShowAtCursor(true);
        }

        // OCA metin boyutu (dock menüsünden): kaydırınca açık pencerelerdeki yazılar hemen büyür/küçülür
        public static void TextSizeMenu()
        {
            var m = new PopMenu();
            var head = new System.Windows.Controls.DockPanel { Margin = new Thickness(10, 8, 10, 0), Width = 200 };
            var val = Ui.T(TextSize + "%", 11, FontWeights.Normal, Ui.Muted);
            System.Windows.Controls.DockPanel.SetDock(val, System.Windows.Controls.Dock.Right);
            head.Children.Add(val);
            head.Children.Add(Ui.T("Metin boyutu", 11.5, FontWeights.SemiBold, Ui.Muted));
            var slider = new Slider { Minimum = 80, Maximum = 150, Value = TextSize, Width = 200, Margin = new Thickness(10, 4, 10, 6), IsSnapToTickEnabled = true, TickFrequency = 10, Foreground = Ui.B(Ui.Accent) };
            var note = Ui.T("Masaüstü grupları, üst bar, Başlat ve menüler. Windows'un ölçek ayarını değiştirmez.", 10, FontWeights.Normal, Ui.Muted);
            note.TextWrapping = TextWrapping.Wrap; note.MaxWidth = 200; note.Margin = new Thickness(10, 0, 10, 6);
            int before = TextSize;
            slider.ValueChanged += delegate
            {
                TextSize = (int)slider.Value;
                val.Text = TextSize + "%";
                Ui.SetTextScale(TextSize / 100.0);
            };
            slider.PreviewMouseUp += delegate { Save(); if (App.Groups != null) App.Groups.Restyle(); };
            m.Closed += delegate { Save(); if (TextSize != before && App.Groups != null) App.Groups.Restyle(); };
            m.Custom(head).Custom(slider).Custom(note)
             .Item("", "Varsayılana dön (%100)", delegate { TextSize = 100; Ui.SetTextScale(1.0); Save(); if (App.Groups != null) App.Groups.Restyle(); })
             .ShowAtCursor(true);
        }

        static FrameworkElement SliderHead(string title, TextBlock val)
        {
            var head = new System.Windows.Controls.DockPanel { Margin = new Thickness(10, 8, 10, 0), Width = 200 };
            System.Windows.Controls.DockPanel.SetDock(val, System.Windows.Controls.Dock.Right);
            head.Children.Add(val);
            head.Children.Add(Ui.T(title, 11.5, FontWeights.SemiBold, Ui.Muted));
            return head;
        }

        // Üst adaların görünümü: saydamlık, orta adadaki simge boyutu, konum
        public static void TopLookMenu()
        {
            var m = new PopMenu();
            var tval = Ui.T(TopTransparency + "%", 11, FontWeights.Normal, Ui.Muted);
            var tslider = new Slider { Minimum = 0, Maximum = 100, Value = TopTransparency, Width = 200, Margin = new Thickness(10, 4, 10, 6), IsSnapToTickEnabled = true, TickFrequency = 5, Foreground = Ui.B(Ui.Accent) };
            tslider.ValueChanged += delegate
            {
                TopTransparency = (int)tslider.Value;
                tval.Text = TopTransparency + "%";
                if (App.Top != null) App.Top.Tint();
            };
            tslider.PreviewMouseUp += delegate { Save(); };

            var ival = Ui.T(TopIconSize + "%", 11, FontWeights.Normal, Ui.Muted);
            var islider = new Slider { Minimum = 70, Maximum = 170, Value = TopIconSize, Width = 200, Margin = new Thickness(10, 4, 10, 6), IsSnapToTickEnabled = true, TickFrequency = 10, Foreground = Ui.B(Ui.Accent) };
            islider.ValueChanged += delegate
            {
                TopIconSize = (int)islider.Value;
                ival.Text = TopIconSize + "%";
                if (App.Top != null) App.Top.ApplyIconSize();
            };
            islider.PreviewMouseUp += delegate { Save(); };

            var note = Ui.T("Adaları tutup sürükleyerek sağa sola taşıyabilirsin.", 10, FontWeights.Normal, Ui.Muted);
            note.TextWrapping = TextWrapping.Wrap; note.MaxWidth = 200; note.Margin = new Thickness(10, 0, 10, 4);

            m.Closed += delegate { Save(); };
            m.Custom(SliderHead("Ada saydamlığı", tval)).Custom(tslider)
             .Custom(SliderHead("Orta ada simge boyutu", ival)).Custom(islider).Custom(note).Line()
             .Item("", "Adaları varsayılan yerine al", delegate { LeftX = CenterX = RightX = 0; Save(); if (App.Top != null) App.Top.PlaceAll(); })
             .ShowAtCursor(false);
        }

        // Saat adasına sağ tık
        public static void ClockMenu()
        {
            new PopMenu()
                .Item(ClockPinned ? Check : "", "Hep önde kalsın", delegate { ClockPinned = !ClockPinned; Save(); Apply(); })
                .Item("", "Ada görünümü (saydamlık, boyut, konum)", TopLookMenu)
                .Item("", "Tarih ve saat ayarları", delegate { Shell.Open("ms-settings:dateandtime"); })
                .ShowAtCursor(false);
        }
    }
}
