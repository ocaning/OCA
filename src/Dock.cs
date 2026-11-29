// OCA: alt dock
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace OCA
{
    public class Dock
    {
        public const double Inset = 12, PillH = 46, BottomGap = 8;
        public ShellWindow W;
        public Reveal R;
        readonly StackPanel items = new StackPanel { Orientation = Orientation.Horizontal };
        public List<Pin> Pins = new List<Pin>();
        string sig = "";
        List<AppWin> lastWins = new List<AppWin>();
        IntPtr lastFg;
        static string PinFile { get { return System.IO.Path.Combine(App.DataDir, "dock.txt"); } }
        Border glass;

        // Saydamlık ayarını cam karta uygula (simgeler ve noktalar hep görünür kalır)
        public void Tint() { Look.Fade(glass, 0xEE, Look.DockTransparency, Look.DockColor); }

        public Dock()
        {
            W = new ShellWindow(true, true);
            W.SizeToContent = SizeToContent.WidthAndHeight;
            glass = Ui.Glass(16, 0xEE, 18);
            glass.Height = PillH;
            glass.Padding = new Thickness(5, 0, 5, 0);
            glass.Child = items;
            glass.MouseRightButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; DockMenu(); };
            host = new Grid { Margin = new Thickness(Inset) };
            host.Children.Add(glass);
            // Boyut ayarı (kalıcı ölçek) ve "hep önde"yken pencere açıkken küçülme (yalnızca görsel dönüşüm:
            // pencere boyutu/konumu ve ekrandaki başka hiçbir şey değişmez)
            host.LayoutTransform = baseScale;
            host.RenderTransform = dyn;
            host.RenderTransformOrigin = new Point(0.5, 1);
            baseScale.ScaleX = baseScale.ScaleY = Look.DockSize / 100.0;
            W.Content = host;
            W.SizeChanged += delegate { Place(); };
            Tint();
            LoadPins();
            R = new Reveal(W, false, 0, Inset);
            R.Hold = delegate { return App.Start != null && App.Start.IsOpen; };
        }

        Grid host;
        readonly ScaleTransform baseScale = new ScaleTransform(1, 1), dyn = new ScaleTransform(1, 1);
        double shrink = 1;

        double PillHeight { get { return PillH * Look.DockSize / 100.0; } }
        public double PanelTop { get { return SystemParameters.PrimaryScreenHeight - BottomGap - PillHeight; } }

        void Place()
        {
            W.Left = Math.Round((SystemParameters.PrimaryScreenWidth - W.ActualWidth) / 2);
            R.HomeTop = SystemParameters.PrimaryScreenHeight - BottomGap - PillHeight - Inset;
        }

        // Boyut ayarı değişti
        public void ApplySize() { baseScale.ScaleX = baseScale.ScaleY = Look.DockSize / 100.0; Place(); }

        // Her karede: dock "hep önde" iken üzerinde pencere varsa %25 küçük; fare yaklaşınca ya da Başlat açıkken tam boy
        public void Shrink()
        {
            if (WinAnim.Freezing) return;   // pencere geri açılırken donmuş kare ekrandayken bekle, sonra yumuşakça küçül
            bool small = R.Pinned && R.Covered && !R.Inside && !(App.Start != null && App.Start.IsOpen);
            double target = small ? 0.75 : 1.0;
            if (Math.Abs(target - shrink) < 0.004) { if (shrink == target) return; shrink = target; }
            else shrink += (target - shrink) * 0.28;
            dyn.ScaleX = dyn.ScaleY = shrink;
        }

        public void Show()
        {
            Rebuild(new List<AppWin>(), IntPtr.Zero);
            W.Top = SystemParameters.PrimaryScreenHeight - BottomGap - PillHeight - Inset;
            W.Show();
            Place();
            W.Top = R.HomeTop;
        }

        // ------------------------------------------------ sabitler
        void LoadPins()
        {
            Pins.Clear();
            if (File.Exists(PinFile))
            {
                foreach (var line in File.ReadAllLines(PinFile))
                {
                    var parts = line.Split('|');
                    if (parts.Length >= 2 && parts[0].Length > 0) Pins.Add(Pin.From(parts[0], parts[1]));
                }
                return;
            }
            // İlk açılış: Windows görev çubuğu sabitlerini al
            string dir = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                @"Microsoft\Internet Explorer\Quick Launch\User Pinned\TaskBar");
            if (Directory.Exists(dir))
                foreach (var f in new DirectoryInfo(dir).GetFiles("*.lnk").OrderBy(f => f.CreationTime))
                    Pins.Add(Pin.From(f.FullName, System.IO.Path.GetFileNameWithoutExtension(f.Name)));
            SavePins();
        }

        public void SavePins()
        {
            try { File.WriteAllLines(PinFile, Pins.Select(p => p.Path + "|" + p.Name).ToArray()); } catch { }
        }

        public void AddPin(string path, string name)
        {
            var p = Pin.From(path, name);
            if (Pins.Any(x => x.Key == p.Key)) return;
            Pins.Add(p);
            SavePins();
            sig = "";
            Rebuild(lastWins, lastFg);
        }

        void RemovePin(Pin p)
        {
            Pins.Remove(p);
            SavePins();
            sig = "";
            Rebuild(lastWins, lastFg);
        }

        // ------------------------------------------------ öğeler
        public void Rebuild(List<AppWin> wins, IntPtr fg)
        {
            lastWins = wins; lastFg = fg;
            var fgWin = wins.FirstOrDefault(w => w.Hwnd == fg);
            string fgKey = fgWin != null && !fgWin.Minimized ? fgWin.Key : "";
            var running = new HashSet<string>(wins.Select(w => w.Key));
            var extra = new List<AppWin>();
            var seen = new HashSet<string>(Pins.Select(p => p.Key));
            foreach (var w in wins) if (!seen.Contains(w.Key)) { seen.Add(w.Key); extra.Add(w); }
            extra.Sort((a, b) => string.Compare(a.Key, b.Key, StringComparison.Ordinal));

            string s = fgKey + "#" + string.Join(",", Pins.Select(p => p.Key + (running.Contains(p.Key) ? "*" : "")).ToArray());
            if (s == sig) return;
            sig = s;

            items.Children.Clear();
            var startMark = new Border { Width = 30, Height = 30, CornerRadius = new CornerRadius(9), Background = Ui.B(Ui.Accent) };
            startMark.Child = new Grid { Width = 14, Height = 14, Children = { Ui.StartMark(14, Colors.White) } };
            // Düğmeye basılınca Başlat odağı kaybedip kendiliğinden kapanıyor; tıklama bırakılınca da Toggle onu yeniden
            // açıyordu (ikinci tıklama kapatmıyordu). Karar, fareye basıldığı andaki duruma göre verilir.
            var start = Ui.Button(startMark, 11, delegate { if (startWasOpen) App.Start.Close(); else App.Start.Open(false); });
            start.PreviewMouseLeftButtonDown += delegate { startWasOpen = App.Start.IsOpen; };
            start.Width = 38; start.Height = 38; start.ToolTip = Lang.S("Başlat");
            start.MouseRightButtonUp += delegate(object o, MouseButtonEventArgs e) { e.Handled = true; DockMenu(); };
            items.Children.Add(start);
            var sep = Ui.Sep(22);
            sep.Margin = new Thickness(4, 0, 4, 0);
            items.Children.Add(sep);

            foreach (var p in Pins)
            {
                var pin = p;
                var ws = wins.Where(w => w.Key == pin.Key).ToList();
                items.Children.Add(Item(pin.Path, pin.Name, ws, pin.Key == fgKey, pin, null));
            }
            // Sabitlenmemiş açık uygulamalar dock'ta gösterilmez; onlar yalnızca üst bardaki adada
        }

        UIElement Item(string iconName, string name, List<AppWin> ws, bool active, Pin pin, AppWin sample)
        {
            var grid = new Grid { Width = 38, Height = 42 };
            var icon = Icons.Get(iconName, 48);
            UIElement img = icon != null ? (UIElement)Ui.Img(icon, 26) : Ui.G("", 20, Ui.Ink2);
            grid.Children.Add(img);
            if (ws.Count > 0)
            {
                var dot = new Rectangle
                {
                    Width = active ? 14 : 5, Height = 3, RadiusX = 1.5, RadiusY = 1.5,
                    Fill = active ? Ui.B(Ui.Accent) : Ui.B(Ui.Muted),
                    VerticalAlignment = VerticalAlignment.Bottom, HorizontalAlignment = HorizontalAlignment.Center,
                    Margin = new Thickness(0, 0, 0, 2)
                };
                grid.Children.Add(dot);
            }
            var b = Ui.Button(grid, 10, delegate { Click(pin, ws); });
            b.Margin = new Thickness(1, 0, 1, 0);
            b.ToolTip = name;
            if (active) { b.Background = Ui.AccentSoft; b.Tag = "sabit"; }
            b.MouseRightButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                e.Handled = true;
                var m = new PopMenu();
                if (pin != null) m.Item("", "Dock'tan kaldır", delegate { RemovePin(pin); });
                else if (sample != null && !string.IsNullOrEmpty(sample.Exe) && !sample.Key.StartsWith("aumid:"))
                    m.Item("", "Dock'a sabitle", delegate { AddPin(sample.Exe, System.IO.Path.GetFileNameWithoutExtension(sample.Exe)); });
                else if (sample != null && sample.Key.StartsWith("aumid:"))
                    m.Item("", "Dock'a sabitle", delegate { AddPin(sample.IconName, sample.Title); });
                if (pin != null || (sample != null && !string.IsNullOrEmpty(sample.Exe)))
                    m.Item("", "Yeni pencere", delegate { if (pin != null) pin.Launch(); else Shell.Open(sample.IconName.StartsWith("shell:") ? sample.IconName : sample.Exe); });
                if (ws.Count > 0)
                {
                    m.Line();
                    m.Item("", ws.Count > 1 ? "Tüm pencereleri kapat" : "Pencereyi kapat", delegate { foreach (var w in ws) Wins.Close(w.Hwnd); });
                }
                m.ShowAtCursor(true);
            };
            return b;
        }

        static int cycle;
        bool startWasOpen;

        void Click(Pin pin, List<AppWin> ws)
        {
            if (ws.Count == 0) { if (pin != null) pin.Launch(); return; }
            IntPtr fg = N.GetForegroundWindow();
            int idx = ws.FindIndex(w => w.Hwnd == fg);
            if (ws.Count == 1) { Wins.Toggle(ws[0], idx == 0); return; }
            if (idx >= 0) { cycle = (idx + 1) % ws.Count; N.ForceForeground(ws[cycle].Hwnd); }
            else N.ForceForeground(ws[0].Hwnd);
        }

        void DockMenu()
        {
            new PopMenu()
                .Item("", "Yeni masaüstü grubu", delegate { App.Groups.CreateGroup(); })
                .Item("", "Hava durumu widget'ı", delegate { App.Widgets.Create("hava"); })
                .Item("", "Takvim widget'ı", delegate { App.Widgets.Create("takvim"); })
                .Item("", "Not widget'ı", delegate { App.Widgets.Create("not"); })
                .Item("", "Web sitesi widget'ı", delegate { App.Widgets.Create("web"); })
                .Item("", "YouTube widget'ı", delegate { App.Widgets.Create("youtube"); })
                .Line()
                .Item("", "Dock görünümü (saydamlık, hep önde)", Look.DockLookMenu)
                .Item("\uE8E9", "Metin boyutu", Look.TextSizeMenu)
                .Item("", "Görev Yöneticisi", delegate { Shell.Open("taskmgr.exe"); })
                .Item("", "Windows Ayarları", delegate { Shell.Open("ms-settings:"); })
                .Line()
                .Item("", "Hakkında", About.Show)
                .Item("", "Kabuğu yeniden başlat", App.RestartSelf)
                .Item("", "OCA'dan çık", App.Quit)
                .ShowAtCursor(true);
        }
    }
}
