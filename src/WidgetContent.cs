// OCA: widget içerikleri — işlevsel takvim ve gerçek hava durumu.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace OCA
{
    // ------------------------------------------------------------------ Takvim
    public class CalendarView
    {
        readonly Widget w;
        static readonly CultureInfo Tr = Widgets.Culture;
        readonly Border root = new Border();
        DateTime shown = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
        DateTime selected = DateTime.Today;
        DateTime today = DateTime.Today;
        int cols = 2, rows = 2;
        bool see, wheelHooked;

        public CalendarView(Widget w) { this.w = w; }

        TextBlock L(string s, double size, FontWeight weight, Color dark) { return see ? Ui.Light(s, size, weight) : Ui.T(s, size, weight, dark); }
        Color Gc { get { return see ? Colors.White : Ui.Ink2; } }

        public UIElement Build(int c, int r)
        {
            cols = c; rows = r;
            if (!wheelHooked)
            {
                wheelHooked = true;
                root.MouseWheel += delegate(object s, MouseWheelEventArgs e) { e.Handled = true; shown = shown.AddMonths(e.Delta > 0 ? -1 : 1); Fill(); };
            }
            Fill();
            return root;
        }

        public void Tick()
        {
            if (today != DateTime.Today) { today = DateTime.Today; Fill(); }
        }

        void Fill()
        {
            see = w.SeeThrough;
            double scale = Math.Min(1.5, Math.Max(0.86, cols / 2.2));
            var grid = new Grid { Margin = new Thickness(12 * scale, 10, 12 * scale, 10) };
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });   // başlık
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });   // hafta günleri
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // günler
            bool showNote = rows >= 2;
            if (showNote) grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            // Başlık: ‹ Ay Yıl › + bugün
            var head = new Grid();
            var title = L(shown.ToString("MMMM yyyy", Tr), 14.5 * scale, FontWeights.SemiBold, Ui.Ink);
            title.VerticalAlignment = VerticalAlignment.Center;
            head.Children.Add(title);
            var nav = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            nav.Children.Add(NavBtn("", delegate { shown = shown.AddMonths(-1); Fill(); }, scale));
            var todayBtn = Ui.Button(Ui.T("Bugün", 11 * scale, FontWeights.SemiBold, Ui.Accent), 8, delegate { shown = new DateTime(today.Year, today.Month, 1); selected = today; Fill(); });
            todayBtn.Padding = new Thickness(8 * scale, 2, 8 * scale, 2); todayBtn.Margin = new Thickness(2, 0, 2, 0);
            nav.Children.Add(todayBtn);
            nav.Children.Add(NavBtn("", delegate { shown = shown.AddMonths(1); Fill(); }, scale));
            head.Children.Add(nav);
            Grid.SetRow(head, 0);
            grid.Children.Add(head);

            // Hafta günleri (Pazartesi başı)
            var wd = new UniformGrid { Columns = 7, Margin = new Thickness(0, 8 * scale, 0, 2) };
            string[] names = Lang.WeekDays();
            foreach (var n in names)
            {
                var t = L(n, 10.5 * scale, FontWeights.SemiBold, n == "Ct" || n == "Pz" ? Ui.Muted : Ui.Ink2);
                t.HorizontalAlignment = HorizontalAlignment.Center;
                wd.Children.Add(t);
            }
            Grid.SetRow(wd, 1);
            grid.Children.Add(wd);

            // Günler
            var days = new UniformGrid { Columns = 7, Rows = 6 };
            int firstDow = ((int)new DateTime(shown.Year, shown.Month, 1).DayOfWeek + 6) % 7; // Pazartesi=0
            DateTime start = new DateTime(shown.Year, shown.Month, 1).AddDays(-firstDow);
            for (int i = 0; i < 42; i++)
            {
                DateTime d = start.AddDays(i);
                days.Children.Add(DayCell(d, d.Month == shown.Month, scale));
            }
            Grid.SetRow(days, 2);
            grid.Children.Add(days);

            if (showNote)
            {
                var note = Widgets.Note(selected);
                var strip = new StackPanel { Margin = new Thickness(0, 6 * scale, 0, 0) };
                var dl = L(selected.ToString("d MMMM dddd", Tr), 11 * scale, FontWeights.SemiBold, Ui.Ink);
                strip.Children.Add(dl);
                var nt = L(note.Length > 0 ? note.Replace("\n", "  ") : "Not eklemek için güne çift tıkla", 11 * scale, FontWeights.Normal, note.Length > 0 ? Ui.Ink2 : Ui.Muted);
                nt.TextTrimming = TextTrimming.CharacterEllipsis; nt.Margin = new Thickness(0, 1, 0, 0);
                strip.Children.Add(nt);
                var sb = Ui.Button(strip, 10, delegate { EditNote(selected); });
                sb.Padding = new Thickness(6, 4, 6, 4);
                Grid.SetRow(sb, 3);
                grid.Children.Add(sb);
            }
            root.Child = grid;
        }

        UIElement NavBtn(string glyph, Action act, double scale)
        {
            var b = Ui.Button(Ui.G(glyph, 12 * scale, Gc), 8, act);
            b.Width = 26 * scale; b.Height = 26 * scale;
            return b;
        }

        UIElement DayCell(DateTime d, bool inMonth, double scale)
        {
            bool isToday = d == today, isSel = d == selected;
            var cell = new Grid();
            if (isToday)
                cell.Children.Add(new Ellipse { Width = 26 * scale, Height = 26 * scale, Fill = Ui.B(Ui.Accent), VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center });
            else if (isSel)
                cell.Children.Add(new Ellipse { Width = 26 * scale, Height = 26 * scale, Stroke = Ui.B(Ui.Accent), StrokeThickness = 1.6, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center });
            FontWeight fw = isToday || isSel ? FontWeights.SemiBold : FontWeights.Normal;
            TextBlock t;
            if (isToday) t = Ui.T(d.Day.ToString(), 12 * scale, fw, Colors.White);   // accent daire üstünde beyaz
            else if (see) { t = Ui.Light(d.Day.ToString(), 12 * scale, fw); if (!inMonth) t.Opacity = 0.5; }
            else { Color fg = !inMonth ? Color.FromArgb(0x60, 0x5D, 0x62, 0x99) : (d.DayOfWeek == DayOfWeek.Sunday || d.DayOfWeek == DayOfWeek.Saturday) ? Ui.Muted : Ui.Ink; t = Ui.T(d.Day.ToString(), 12 * scale, fw, fg); }
            t.HorizontalAlignment = HorizontalAlignment.Center; t.VerticalAlignment = VerticalAlignment.Center;
            cell.Children.Add(t);
            if (Widgets.HasNote(d))
                cell.Children.Add(new Ellipse { Width = 4, Height = 4, Fill = Ui.B(isToday ? Colors.White : Ui.Accent), VerticalAlignment = VerticalAlignment.Bottom, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 2 * scale) });
            var b = Ui.Button(cell, 13, null);
            b.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                e.Handled = true;
                if (e.ClickCount == 2) { selected = d; EditNote(d); }
                else { selected = d; Fill(); }
            };
            return b;
        }

        // Güne not yaz (etkin açılır pencere)
        void EditNote(DateTime d)
        {
            var m = new PopMenu();
            var title = Ui.T(d.ToString("d MMMM dddd", Tr), 12.5, FontWeights.SemiBold, Ui.Ink);
            title.Margin = new Thickness(10, 8, 10, 2);
            var box = new TextBox
            {
                Text = Widgets.Note(d), Width = 240, MinHeight = 60, Margin = new Thickness(10, 4, 10, 6),
                FontFamily = Ui.Text, FontSize = 12.5, Foreground = Ui.B(Ui.Ink), AcceptsReturn = true, TextWrapping = TextWrapping.Wrap,
                Background = Ui.White(0xFF), BorderBrush = Ui.B(Color.FromArgb(0x30, 0x1B, 0x1D, 0x4E)), BorderThickness = new Thickness(1), Padding = new Thickness(6)
            };
            box.PreviewKeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.Key == Key.Enter && (Keyboard.Modifiers & ModifierKeys.Shift) == 0) { e.Handled = true; Widgets.SetNote(d, box.Text); m.CloseMenu(); Fill(); }
                else if (e.Key == Key.Escape) { e.Handled = true; m.CloseMenu(); }
            };
            var hint = Ui.T("Enter: kaydet · Shift+Enter: alt satır · Esc: iptal", 10, FontWeights.Normal, Ui.Muted);
            hint.Margin = new Thickness(10, 0, 10, 8);
            m.Closed += delegate { Widgets.SetNote(d, box.Text); Fill(); };
            m.Custom(title).Custom(box).Custom(hint).ShowAtCursor(false);
            box.Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(delegate { box.Focus(); box.SelectAll(); }));
        }
    }

    // ------------------------------------------------------------------ Hava durumu
    public class WeatherView
    {
        readonly Widget w;
        static readonly CultureInfo Tr = Widgets.Culture;
        readonly Border root = new Border();
        int cols = 2, rows = 2;
        bool see;
        TextBlock L(string s, double size, FontWeight weight, Color dark) { return see ? Ui.Light(s, size, weight) : Ui.T(s, size, weight, dark); }

        // seçili şehir (Extra alanında saklanır: lat~lon~ad~ulke)
        double lat, lon;
        string city = "", country = "";
        bool hasCity;

        // en son tahmin
        bool haveData;
        double curTemp, feels, wind;
        int humidity, curCode, isDay = 1;
        string[] dayTime; int[] dayCode; double[] dayMax, dayMin;
        DateTime lastFetch = DateTime.MinValue;
        string status = "";

        public WeatherView(Widget w) { this.w = w; ParseExtra(); }

        // Tanıtım görüntüsü için örnek veri (ağa çıkmaz)
        public void Demo(string cityName, string countryName, double temp, double feelsLike, int hum, double windKmh, int code,
                         string[] days, int[] codes, double[] max, double[] min)
        {
            city = cityName; country = countryName; hasCity = true; haveData = true; lastFetch = DateTime.Now;
            curTemp = temp; feels = feelsLike; humidity = hum; wind = windKmh; curCode = code; isDay = 1;
            dayTime = days; dayCode = codes; dayMax = max; dayMin = min;
        }

        void ParseExtra()
        {
            var p = (w.Extra ?? "").Split('~');
            if (p.Length >= 4 && double.TryParse(p[0], NumberStyles.Float, CultureInfo.InvariantCulture, out lat)
                && double.TryParse(p[1], NumberStyles.Float, CultureInfo.InvariantCulture, out lon))
            { city = p[2]; country = p[3]; hasCity = true; }
        }
        void SaveCity()
        {
            w.Extra = lat.ToString(CultureInfo.InvariantCulture) + "~" + lon.ToString(CultureInfo.InvariantCulture) + "~" + city + "~" + country;
            w.Saved();
        }

        public UIElement Build(int c, int r)
        {
            cols = c; rows = r;
            if (!hasCity) ParseExtra();   // Extra, Widget yüklendikten sonra atanıyor
            Fill();
            if (hasCity && !haveData) Fetch();
            return root;
        }

        public void Tick()
        {
            if (hasCity && (DateTime.Now - lastFetch).TotalMinutes >= 15) Fetch();
        }

        // ---- tahmini çek ----
        void Fetch()
        {
            if (!hasCity) return;
            lastFetch = DateTime.Now;
            string url = "https://api.open-meteo.com/v1/forecast?latitude=" + lat.ToString(CultureInfo.InvariantCulture)
                + "&longitude=" + lon.ToString(CultureInfo.InvariantCulture)
                + "&current=temperature_2m,weather_code,is_day,relative_humidity_2m,wind_speed_10m,apparent_temperature"
                + "&daily=weather_code,temperature_2m_max,temperature_2m_min&timezone=auto&forecast_days=6";
            Http.Get(url, delegate(object data)
            {
                try
                {
                    var d = (Dictionary<string, object>)data;
                    var cur = (Dictionary<string, object>)d["current"];
                    curTemp = Http.Num(cur["temperature_2m"]); feels = Http.Num(cur["apparent_temperature"]);
                    curCode = (int)Http.Num(cur["weather_code"]); isDay = (int)Http.Num(cur["is_day"]);
                    humidity = (int)Http.Num(cur["relative_humidity_2m"]); wind = Http.Num(cur["wind_speed_10m"]);
                    var dy = (Dictionary<string, object>)d["daily"];
                    dayTime = ((object[])dy["time"]).Select(Http.Str).ToArray();
                    dayCode = ((object[])dy["weather_code"]).Select(x => (int)Http.Num(x)).ToArray();
                    dayMax = ((object[])dy["temperature_2m_max"]).Select(Http.Num).ToArray();
                    dayMin = ((object[])dy["temperature_2m_min"]).Select(Http.Num).ToArray();
                    haveData = true; status = "";
                    Fill();
                }
                catch (Exception e) { status = "Veri okunamadı"; App.Log("Hava ayrıştırma: " + e.Message); Fill(); }
            }, delegate { status = "Bağlanılamadı"; Fill(); });
        }

        void Fill()
        {
            see = w.SeeThrough;
            double scale = Math.Min(1.6, Math.Max(0.9, cols / 2.1));
            var outer = new DockPanel { LastChildFill = true, Margin = new Thickness(14 * scale, 12, 14 * scale, 12) };

            // Üst: şehir adı + ayar düğmesi
            var top = new Grid();
            DockPanel.SetDock(top, System.Windows.Controls.Dock.Top);
            var cityT = L(hasCity ? city : "Şehir seç", 13.5 * scale, FontWeights.SemiBold, Ui.Ink);
            cityT.TextTrimming = TextTrimming.CharacterEllipsis;
            top.Children.Add(cityT);
            var gear = Ui.Button(Ui.G("", 13 * scale, see ? Colors.White : Ui.Ink2), 8, OpenSearch);
            gear.Width = 26 * scale; gear.Height = 26 * scale; gear.HorizontalAlignment = HorizontalAlignment.Right; gear.ToolTip = Lang.S("Şehir değiştir");
            top.Children.Add(gear);
            outer.Children.Add(top);

            if (!hasCity)
            {
                var hint = Ui.Button(L("Hava durumu için bir şehir seç", 12 * scale, FontWeights.Normal, Ui.Muted), 10, OpenSearch);
                hint.VerticalAlignment = VerticalAlignment.Center; hint.Padding = new Thickness(8);
                outer.Children.Add(hint);
                root.Child = outer;
                return;
            }
            if (!haveData)
            {
                var msg = L(status.Length > 0 ? status : "Yükleniyor…", 12 * scale, FontWeights.Normal, Ui.Muted);
                msg.VerticalAlignment = VerticalAlignment.Center; msg.HorizontalAlignment = HorizontalAlignment.Center;
                if (status.Length > 0)
                {
                    var retry = Ui.Button(msg, 10, delegate { status = ""; Fill(); Fetch(); });
                    outer.Children.Add(retry);
                }
                else outer.Children.Add(msg);
                root.Child = outer;
                return;
            }

            // Çok günlü tahmin (geniş widget'ta altta)
            if (cols >= 3 && dayTime != null)
            {
                var fc = new UniformGrid { Rows = 1, Columns = Math.Min(5, dayTime.Length - 1), Margin = new Thickness(0, 8, 0, 0) };
                DockPanel.SetDock(fc, System.Windows.Controls.Dock.Bottom);
                for (int i = 1; i <= fc.Columns; i++)
                {
                    DateTime dd = DateTime.Today.AddDays(i);
                    var col = new StackPanel { Margin = new Thickness(2, 0, 2, 0) };
                    col.Children.Add(Center(L(dd.ToString("ddd", Tr), 11 * scale, FontWeights.SemiBold, Ui.Ink2)));
                    col.Children.Add(Center(Ico(dayCode[i], 1, 26 * scale)));
                    col.Children.Add(Center(L(Math.Round(dayMax[i]) + "°", 11.5 * scale, FontWeights.SemiBold, Ui.Ink)));
                    col.Children.Add(Center(L(Math.Round(dayMin[i]) + "°", 11 * scale, FontWeights.Normal, Ui.Muted)));
                    fc.Children.Add(col);
                }
                outer.Children.Add(fc);
            }

            // Orta: büyük sıcaklık + ikon + açıklama (tahmin varken üste yasla, yoksa ortala)
            var mid = new StackPanel { VerticalAlignment = cols >= 3 ? VerticalAlignment.Top : VerticalAlignment.Center, Margin = new Thickness(0, cols >= 3 ? 4 : 0, 0, 0) };
            var tempRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Left };
            tempRow.Children.Add(Ico(curCode, isDay, 54 * scale));
            var tnum = L(Math.Round(curTemp) + "°", 36 * scale, FontWeights.SemiBold, Ui.Ink);
            tnum.Margin = new Thickness(6, 0, 0, 0); tnum.VerticalAlignment = VerticalAlignment.Center;
            tempRow.Children.Add(tnum);
            mid.Children.Add(tempRow);
            mid.Children.Add(L(Desc(curCode), 12.5 * scale, FontWeights.Normal, Ui.Ink2));
            // Detaylar yalnızca yer varken (tahmin yoksa ya da 3+ sıra yüksekken)
            bool hasForecast = cols >= 3;
            if (rows >= 2 && dayTime != null && (!hasForecast || rows >= 3))
            {
                mid.Children.Add(L(Lang.S("En yüksek ") + Math.Round(dayMax[0]) + Lang.S("°  ·  En düşük ") + Math.Round(dayMin[0]) + "°", 11.5 * scale, FontWeights.Normal, Ui.Muted));
                var det = L(Lang.S("Hissedilen ") + Math.Round(feels) + "°   Nem %" + humidity + Lang.S("   Rüzgar ") + Math.Round(wind) + " km/s", 11 * scale, FontWeights.Normal, Ui.Muted);
                det.Margin = new Thickness(0, 2, 0, 0); det.TextWrapping = TextWrapping.Wrap;
                mid.Children.Add(det);
            }
            outer.Children.Add(mid);
            root.Child = outer;
        }

        static UIElement Center(UIElement e)
        {
            if (e is FrameworkElement) ((FrameworkElement)e).HorizontalAlignment = HorizontalAlignment.Center;
            return e;
        }

        // ---- renkli vektör hava ikonu (WPF renkli emoji çizemediği için kendimiz çiziyoruz) ----
        static readonly Color Sun = Color.FromRgb(0xFF, 0xC4, 0x3B), SunDeep = Color.FromRgb(0xFB, 0xA7, 0x1B);
        static readonly Color CloudL = Color.FromRgb(0xE8, 0xEC, 0xF5), CloudD = Color.FromRgb(0xB9, 0xC1, 0xD6), CloudLine = Color.FromRgb(0x9A, 0xA2, 0xBE);
        static readonly Color Drop = Color.FromRgb(0x4F, 0x8E, 0xF7), Snow = Color.FromRgb(0xCF, 0xE2, 0xFF), Bolt = Color.FromRgb(0xFF, 0xC4, 0x3B), MoonC = Color.FromRgb(0xF4, 0xDD, 0x98), Fog = Color.FromRgb(0xB9, 0xC1, 0xD6);

        static UIElement Ico(int code, int day, double size)
        {
            var c = new Canvas { Width = size, Height = size, HorizontalAlignment = HorizontalAlignment.Center };
            double u = size / 100.0;
            Action<double, double, double, Color> circle = delegate(double cx, double cy, double r, Color col)
            { var e = new Ellipse { Width = r * 2 * u, Height = r * 2 * u, Fill = Ui.B(col) }; Canvas.SetLeft(e, (cx - r) * u); Canvas.SetTop(e, (cy - r) * u); c.Children.Add(e); };

            Action<double, double> cloud = delegate(double dx, double dy)
            {
                // Bulut: dört beyaz-gri daire + düz taban, ince kenar
                circle(34 + dx, 56 + dy, 18, CloudD); circle(66 + dx, 56 + dy, 16, CloudD);
                circle(46 + dx, 46 + dy, 22, CloudL); circle(68 + dx, 52 + dy, 18, CloudL); circle(32 + dx, 54 + dy, 16, CloudL);
                var baseR = new System.Windows.Shapes.Rectangle { Width = 56 * u, Height = 16 * u, Fill = Ui.B(CloudL) };
                Canvas.SetLeft(baseR, (20 + dx) * u); Canvas.SetTop(baseR, (56 + dy) * u); c.Children.Add(baseR);
            };
            Action sun = delegate
            {
                for (int i = 0; i < 8; i++)
                {
                    double a = i * Math.PI / 4;
                    var ray = new Line { X1 = (50 + Math.Cos(a) * 30) * u, Y1 = (48 + Math.Sin(a) * 30) * u, X2 = (50 + Math.Cos(a) * 42) * u, Y2 = (48 + Math.Sin(a) * 42) * u, Stroke = Ui.B(SunDeep), StrokeThickness = Math.Max(1.4, 4 * u), StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round };
                    c.Children.Add(ray);
                }
                circle(50, 48, 22, Sun);
            };
            Action<Color> drops = delegate(Color col)
            {
                foreach (double dx in new[] { 32.0, 50.0, 68.0 })
                {
                    var l = new Line { X1 = dx * u, Y1 = 74 * u, X2 = (dx - 6) * u, Y2 = 92 * u, Stroke = Ui.B(col), StrokeThickness = Math.Max(1.4, 4 * u), StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round };
                    c.Children.Add(l);
                }
            };

            if (code == 0) { sun(); return c; }                                   // açık
            if (code == 1) { if (day == 0) { circle(58, 42, 26, MoonC); circle(68, 36, 22, CloudL); } else { sun(); } return c; }  // az bulutlu
            if (code == 2) { sun(); cloud(8, 10); return c; }                     // parçalı
            if (code == 3) { cloud(0, 0); return c; }                             // bulutlu
            if (code == 45 || code == 48) { for (int i = 0; i < 4; i++) { var l = new Line { X1 = 20 * u, Y1 = (40 + i * 16) * u, X2 = 80 * u, Y2 = (40 + i * 16) * u, Stroke = Ui.B(Fog), StrokeThickness = Math.Max(1.4, 5 * u), StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round }; c.Children.Add(l); } return c; } // sis
            if ((code >= 51 && code <= 67) || (code >= 80 && code <= 82)) { cloud(0, -8); drops(Drop); return c; } // yağmur/çisenti/sağanak
            if ((code >= 71 && code <= 77) || code == 85 || code == 86) { cloud(0, -8); foreach (double dx in new[] { 32.0, 50.0, 68.0 }) circle(dx, 84, 4, Snow); return c; } // kar
            if (code >= 95) { cloud(0, -8); var bolt = new System.Windows.Shapes.Polygon { Fill = Ui.B(Bolt), Points = new PointCollection { new Point(52 * u, 72 * u), new Point(40 * u, 92 * u), new Point(50 * u, 92 * u), new Point(44 * u, 100 * u), new Point(62 * u, 80 * u), new Point(52 * u, 80 * u) } }; c.Children.Add(bolt); return c; } // fırtına
            cloud(0, 0); return c;
        }

        // ---- şehir arama (etkin açılır pencere, yazdıkça öneri) ----
        public void OpenSearch()
        {
            var m = new PopMenu();
            var title = Ui.T("Şehir ara", 11.5, FontWeights.SemiBold, Ui.Muted);
            title.Margin = new Thickness(10, 8, 10, 2);
            var box = new TextBox
            {
                Width = 250, Margin = new Thickness(10, 4, 10, 2), FontFamily = Ui.Text, FontSize = 13, Foreground = Ui.B(Ui.Ink),
                Background = Ui.White(0xFF), BorderBrush = Ui.B(Color.FromArgb(0x30, 0x1B, 0x1D, 0x4E)), BorderThickness = new Thickness(1), Padding = new Thickness(7, 5, 7, 5)
            };
            var results = new StackPanel { Margin = new Thickness(6, 2, 6, 6), MinWidth = 258 };
            var info = Ui.T("En az 2 harf yaz (örn. zon)", 11, FontWeights.Normal, Ui.Muted);
            info.Margin = new Thickness(10, 2, 10, 8);
            results.Children.Add(info);

            var debounce = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(350) };
            string lastQuery = "";
            debounce.Tick += delegate
            {
                debounce.Stop();
                string q = box.Text.Trim();
                if (q.Length < 2 || q == lastQuery) return;
                lastQuery = q;
                info.Text = Lang.S("Aranıyor…");
                Search(q, delegate(List<string[]> list)
                {
                    results.Children.Clear();
                    if (list.Count == 0) { info.Text = Lang.S("Sonuç yok"); results.Children.Add(info); return; }
                    foreach (var it in list)
                    {
                        var city2 = it[0]; var sub = it[1]; var la = it[2]; var lo = it[3]; var co = it[4];
                        var row = new StackPanel();
                        row.Children.Add(Ui.T(city2, 13, FontWeights.SemiBold, Ui.Ink));
                        if (sub.Length > 0) row.Children.Add(Ui.T(sub, 11, FontWeights.Normal, Ui.Muted));
                        var b = Ui.Button(row, 10, delegate
                        {
                            double la2, lo2;
                            double.TryParse(la, NumberStyles.Float, CultureInfo.InvariantCulture, out la2);
                            double.TryParse(lo, NumberStyles.Float, CultureInfo.InvariantCulture, out lo2);
                            lat = la2; lon = lo2; city = city2; country = co; hasCity = true; haveData = false;
                            SaveCity(); Fill(); Fetch();
                            m.CloseMenu();
                        });
                        b.Padding = new Thickness(8, 5, 8, 5);
                        results.Children.Add(b);
                    }
                }, delegate { info.Text = Lang.S("Bağlanılamadı"); results.Children.Clear(); results.Children.Add(info); });
            };
            box.TextChanged += delegate { debounce.Stop(); debounce.Start(); };
            m.Custom(title).Custom(box).Custom(results).ShowAtCursor(false);
            box.Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(delegate { box.Focus(); }));
        }

        // Open-Meteo coğrafi arama; çok sonuç çekip nüfusa göre sırala (kısa sorguda büyük şehir öne gelsin)
        void Search(string q, Action<List<string[]>> ok, Action fail)
        {
            string url = "https://geocoding-api.open-meteo.com/v1/search?name=" + Uri.EscapeDataString(q) + "&count=100&language=" + (Lang.Tr ? "tr" : "en") + "&format=json";
            Http.Get(url, delegate(object data)
            {
                try
                {
                    var d = (Dictionary<string, object>)data;
                    var list = new List<string[]>();
                    object ro;
                    if (d.TryGetValue("results", out ro) && ro is object[])
                    {
                        var arr = ((object[])ro).Cast<Dictionary<string, object>>()
                            .OrderByDescending(r => r.ContainsKey("population") ? Http.Num(r["population"]) : 0).Take(7);
                        foreach (var r in arr)
                        {
                            string name = Http.Str(r.ContainsKey("name") ? r["name"] : "");
                            string admin = r.ContainsKey("admin1") ? Http.Str(r["admin1"]) : "";
                            string co = r.ContainsKey("country") ? Http.Str(r["country"]) : "";
                            if (co.EndsWith(" Cumhuriyeti")) co = co.Substring(0, co.Length - 12);
                            string sub = (admin.Length > 0 && !admin.Equals(name, StringComparison.OrdinalIgnoreCase) ? admin + ", " : "") + co;
                            list.Add(new[] { name, sub,
                                Http.Num(r["latitude"]).ToString(CultureInfo.InvariantCulture),
                                Http.Num(r["longitude"]).ToString(CultureInfo.InvariantCulture), co });
                        }
                    }
                    ok(list);
                }
                catch (Exception e) { App.Log("Sehir arama: " + e.Message); fail(); }
            }, fail);
        }

        // ---- hava kodu → emoji + açıklama (WMO) ----
        static string Icon(int c, int day)
        {
            if (c == 0) return day == 0 ? "\U0001F319" : "☀️";
            if (c == 1) return day == 0 ? "\U0001F319" : "\U0001F324️";
            if (c == 2) return "⛅";
            if (c == 3) return "☁️";
            if (c == 45 || c == 48) return "\U0001F32B️";
            if (c >= 51 && c <= 57) return "\U0001F326️";
            if (c >= 61 && c <= 67) return "\U0001F327️";
            if (c >= 71 && c <= 77) return "❄️";
            if (c >= 80 && c <= 82) return "\U0001F326️";
            if (c == 85 || c == 86) return "❄️";
            if (c >= 95) return "⛈️";
            return "☁️";
        }
        static string Desc(int c)
        {
            switch (c)
            {
                case 0: return "Açık";
                case 1: return "Az bulutlu";
                case 2: return "Parçalı bulutlu";
                case 3: return "Bulutlu";
                case 45: case 48: return "Sisli";
                case 51: case 53: case 55: return "Çisenti";
                case 56: case 57: return "Dondurucu çisenti";
                case 61: case 63: case 65: return "Yağmurlu";
                case 66: case 67: return "Dondurucu yağmur";
                case 71: case 73: case 75: case 77: return "Karlı";
                case 80: case 81: case 82: return "Sağanak yağış";
                case 85: case 86: return "Kar sağanağı";
                case 95: return "Gök gürültülü";
                case 96: case 99: return "Dolu ve fırtına";
                default: return "—";
            }
        }
    }

    // ------------------------------------------------------------------ HTTP (arka planda, UI iş parçacığına döner)
    static class Http
    {
        public static void Get(string url, Action<object> ok, Action fail)
        {
            var t = new Thread(delegate()
            {
                try
                {
                    using (var wc = new WebClient())
                    {
                        wc.Encoding = Encoding.UTF8;
                        wc.Headers.Add("User-Agent", "OCA/1.0");
                        string json = wc.DownloadString(url);
                        object data = new JavaScriptSerializer().DeserializeObject(json);
                        App.OnUi(delegate { try { ok(data); } catch (Exception e) { App.Log("Http ok: " + e.Message); } });
                    }
                }
                catch (Exception e) { App.Log("Http hata: " + e.Message); App.OnUi(delegate { try { fail(); } catch { } }); }
            });
            t.IsBackground = true; t.Start();
        }
        public static double Num(object o)
        {
            if (o == null) return 0;
            if (o is double) return (double)o;
            if (o is int) return (int)o;
            if (o is decimal) return (double)(decimal)o;
            double v; return double.TryParse(o.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out v) ? v : 0;
        }
        public static string Str(object o) { return o == null ? "" : o.ToString(); }
    }
}
