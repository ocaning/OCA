// OCA: One UI tarzı masaüstü grupları
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.VisualBasic.FileIO;

namespace OCA
{
    public class Groups
    {
        public static string Root { get { return System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Masaüstü Grupları"); } }
        static string MetaFile { get { return System.IO.Path.Combine(App.DataDir, "gruplar.txt"); } }
        public readonly List<GroupTile> Tiles = new List<GroupTile>();

        public void Load()
        {
            Directory.CreateDirectory(Root);
            // Satır biçimi: ad|x|y|renk|sütun|satır (eski kayıtlarda yalnızca ad|x|y)
            var meta = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
            if (File.Exists(MetaFile))
                foreach (var line in File.ReadAllLines(MetaFile))
                {
                    var p = line.Split('|');
                    if (p.Length >= 3) meta[p[0]] = p;
                }
            int i = 0;
            foreach (var dir in Directory.GetDirectories(Root).OrderBy(d => d))
            {
                string name = System.IO.Path.GetFileName(dir);
                string[] m;
                double x, y;
                Point pos = Slot(i);
                if (meta.TryGetValue(name, out m) && double.TryParse(m[1], out x) && double.TryParse(m[2], out y)) pos = new Point(x, y);
                var t = AddTile(name, pos);
                if (m != null) t.ApplyMeta(m);
                i++;
            }
        }

        public void Save()
        {
            try
            {
                File.WriteAllLines(MetaFile, Tiles.Select(t => t.GroupName + "|" + (int)t.Win.Left + "|" + (int)t.Win.Top + "|" + t.ColorKey + "|" + t.Cols + "|" + t.Rows + "|" + t.Transparency).ToArray());
            }
            catch { }
        }

        static Point Slot(int i)
        {
            int perCol = Math.Max(1, (int)((SystemParameters.PrimaryScreenHeight - 160) / 112));
            return new Point(20 + (i / perCol) * 100, 60 + (i % perCol) * 112);
        }

        GroupTile AddTile(string name, Point pos)
        {
            var t = new GroupTile(this, name);
            t.Win.Left = pos.X; t.Win.Top = pos.Y;
            t.Win.Show();
            t.SendToBottom();
            Tiles.Add(t);
            return t;
        }

        public void CreateGroup()
        {
            string baseName = "Yeni grup", name = baseName;
            int n = 2;
            while (Directory.Exists(System.IO.Path.Combine(Root, name))) name = baseName + " " + n++;
            Directory.CreateDirectory(System.IO.Path.Combine(Root, name));
            var t = AddTile(name, Slot(Tiles.Count));
            Save();
            t.OpenPanel(true);
        }

        public void Remove(GroupTile t)
        {
            Tiles.Remove(t);
            t.Win.Close();
            Save();
        }

        public void KeepAtBottom() { foreach (var t in Tiles) if (t.Panel == null) t.SendToBottom(); }

        public void RefreshAll() { foreach (var t in Tiles) t.Refresh(); }
        public void Restyle() { foreach (var t in Tiles) t.Restyle(); }   // metin boyutu değişti: grupları yeniden diz

        // Dosya/klasörü taşı; aynı ad varsa (2), (3) ekle
        public static string MoveInto(string src, string destDir)
        {
            try
            {
                string name = System.IO.Path.GetFileName(src.TrimEnd('\\'));
                string target = System.IO.Path.Combine(destDir, name);
                if (string.Equals(System.IO.Path.GetFullPath(src).TrimEnd('\\'), target, StringComparison.OrdinalIgnoreCase)) return null;
                bool isDir = Directory.Exists(src);
                int k = 2;
                while (File.Exists(target) || Directory.Exists(target))
                {
                    string stem = isDir ? name : System.IO.Path.GetFileNameWithoutExtension(name);
                    string ext = isDir ? "" : System.IO.Path.GetExtension(name);
                    target = System.IO.Path.Combine(destDir, stem + " (" + k++ + ")" + ext);
                }
                if (isDir) FileSystem.MoveDirectory(src, target, UIOption.OnlyErrorDialogs, UICancelOption.DoNothing);
                else FileSystem.MoveFile(src, target, UIOption.OnlyErrorDialogs, UICancelOption.DoNothing);
                return target;
            }
            catch (Exception e) { App.Log("Tasinamadi: " + src + " " + e.Message); return null; }
        }

        public static string Desktop { get { return Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory); } }
    }

    public class GroupTile
    {
        readonly Groups owner;
        public string GroupName;
        public ShellWindow Win;
        public GroupPanel Panel;
        public DateTime PanelClosedAt = DateTime.MinValue;
        bool panelWasOpen;
        readonly Border face;
        readonly UniformGrid minis;
        readonly TextBlock label;
        Point downAt;
        bool down, moved, dragging;
        Point dragCursor, dragWin;
        const double SnapDist = 12, EdgeMargin = 12;

        static double Scale { get { return N.GetSystemMetrics(0) / SystemParameters.PrimaryScreenWidth; } }

        // Sürüklerken yeni konum: imlecin kayması kadar, ardından en yakın hizaya (12 px içindeyse) yapıştır
        void DragTo()
        {
            POINT c; N.GetCursorPos(out c);
            double sc = Scale;
            double x = dragWin.X + c.X / sc - dragCursor.X, y = dragWin.Y + c.Y / sc - dragCursor.Y;
            double w = Win.Width, h = Win.Height;
            double sw = SystemParameters.PrimaryScreenWidth, sh = SystemParameters.PrimaryScreenHeight;
            double top = TopBar.TopGap + TopBar.PillH + 8, bottom = sh - Dock.BottomGap - Dock.PillH - 10;

            // Hiza çizgileri: sol kenar için / sağ kenar için (aynısı dikeyde)
            var lefts = new List<double> { EdgeMargin };
            var rights = new List<double> { sw - EdgeMargin };
            var tops = new List<double> { top };
            var bottoms = new List<double> { bottom };
            for (int k = 0; EdgeMargin + k * CellW < sw; k++) { lefts.Add(EdgeMargin + k * CellW); rights.Add(EdgeMargin + k * CellW); }
            for (int k = 0; top + k * CellH < sh; k++) { tops.Add(top + k * CellH); bottoms.Add(top + k * CellH); }
            foreach (var o in owner.Tiles)
            {
                if (o == this) continue;
                double ol = o.Win.Left, ot = o.Win.Top, or = ol + o.Win.Width, ob = ot + o.Win.Height;
                lefts.Add(ol); lefts.Add(or);        // sol kenarlar hizalı ya da yan yana
                rights.Add(or); rights.Add(ol);
                tops.Add(ot); tops.Add(ob);
                bottoms.Add(ob); bottoms.Add(ot);
            }
            x = Snap(x, w, lefts, rights);
            y = Snap(y, h, tops, bottoms);
            // Ekranın dışına taşmasın
            x = Math.Max(0, Math.Min(sw - w, x));
            y = Math.Max(0, Math.Min(sh - h, y));
            Win.Left = Math.Round(x);
            Win.Top = Math.Round(y);
        }

        static double Snap(double pos, double size, List<double> starts, List<double> ends)
        {
            double best = pos, dist = SnapDist + 1;
            foreach (var s in starts) { double d = Math.Abs(pos - s); if (d < dist) { dist = d; best = s; } }
            foreach (var e in ends) { double d = Math.Abs(pos + size - e); if (d < dist) { dist = d; best = e - size; } }
            return dist <= SnapDist ? best : pos;
        }
        readonly Border hit;
        readonly StackPanel compact;
        Border bigPanel;
        string sig;

        // Renk ve boyut (masaüstü ızgarasında hücre sayısı); 1x1 klasör simgesi, daha büyüğü içindekileri doğrudan gösterir
        public string ColorKey = "";
        public int Cols = 1, Rows = 1;
        public int Transparency;   // arka plan saydamlığı, yüzde (0 = opak)
        public const double CellW = 104, CellH = 118;
        const int MaxCells = 4;

        static readonly string[][] Palette =
        {
            new[] { "", "Varsayılan", "FFFFFF" }, new[] { "lavanta", "Lavanta", "E3DBFF" }, new[] { "mavi", "Mavi", "D3E6FF" },
            new[] { "nane", "Nane", "CFF2E3" }, new[] { "seftali", "Şeftali", "FFDFCB" }, new[] { "pembe", "Pembe", "FFD6E8" },
            new[] { "limon", "Limon", "FFF0B8" }, new[] { "gri", "Gri", "E3E5EE" }
        };

        public static Color ColorOf(string key)
        {
            var e = Palette.FirstOrDefault(p => p[0] == (key ?? "")) ?? Palette[0];
            string h = e[2];
            return Color.FromRgb(Convert.ToByte(h.Substring(0, 2), 16), Convert.ToByte(h.Substring(2, 2), 16), Convert.ToByte(h.Substring(4, 2), 16));
        }

        public static Brush Back(string key, bool big, int transparency)
        {
            var c = ColorOf(key);
            double a = string.IsNullOrEmpty(key) ? (big ? 0xEE : 0xD8) : 0xF2;
            a *= 1 - Math.Max(0, Math.Min(100, transparency)) / 100.0;
            return Ui.B(Color.FromArgb((byte)Math.Round(a), c.R, c.G, c.B));
        }

        // Arka plan iyice saydamsa yazılar duvar kağıdı üstünde okunsun diye masaüstü yazısı gibi olur
        bool SeeThrough { get { return Transparency >= 50; } }

        public void ApplyMeta(string[] m)
        {
            if (m.Length > 3) ColorKey = Palette.Any(p => p[0] == m[3]) ? m[3] : "";
            int c, r;
            if (m.Length > 5 && int.TryParse(m[4], out c) && int.TryParse(m[5], out r))
            {
                Cols = Math.Max(1, Math.Min(MaxCells, c));
                Rows = Math.Max(1, Math.Min(MaxCells, r));
            }
            int tr;
            if (m.Length > 6 && int.TryParse(m[6], out tr)) Transparency = Math.Max(0, Math.Min(100, tr));
            sig = null;
            Refresh();
        }

        public string Dir { get { return System.IO.Path.Combine(Groups.Root, GroupName); } }

        public GroupTile(Groups owner, string name)
        {
            this.owner = owner;
            GroupName = name;
            Win = new ShellWindow(false, true);
            Win.Width = 104; Win.Height = 118;
            Win.AllowDrop = true;
            var stack = new StackPanel { Margin = new Thickness(8) };
            face = Ui.Glass(22, 0xD8, 14);
            face.Width = 72; face.Height = 72;
            face.HorizontalAlignment = HorizontalAlignment.Center;
            minis = new UniformGrid { Columns = 2, Rows = 2, Margin = new Thickness(10) };
            face.Child = minis;
            stack.Children.Add(face);
            label = Ui.DesktopLabel(name);
            label.HorizontalAlignment = HorizontalAlignment.Center;
            label.TextAlignment = TextAlignment.Center;
            label.Margin = new Thickness(0, 6, 0, 0);
            label.MaxWidth = 92;
            stack.Children.Add(label);
            compact = stack;
            hit = new Border { Background = Ui.HitClear, Child = stack, CornerRadius = new CornerRadius(14) };
            var root = new Grid();
            root.Children.Add(hit);
            AddGrips(root);
            Win.Content = root;
            Win.Cursor = Cursors.Hand;

            // Açık grubun kutusuna yeniden tıklamak onu kapatır. Panel odağı kaybedince fareye basılır basılmaz kapanabildiği
            // için, basıldığı anda açık mıydı (ya da az önce mi kapandı) ona bakılır; yoksa bırakınca yeniden açılırdı.
            hit.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                down = true; moved = false; downAt = e.GetPosition(Win);
                panelWasOpen = Panel != null || (DateTime.Now - PanelClosedAt).TotalMilliseconds < 400;
            };
            // Taşıma: kendi sürüklememiz; yakındaki ızgaraya / diğer grupların kenarlarına mıknatıs gibi yapışır
            hit.MouseMove += delegate(object s, MouseEventArgs e)
            {
                if (dragging) { DragTo(); return; }
                if (!down || e.LeftButton != MouseButtonState.Pressed) return;
                var p = e.GetPosition(Win);
                if (Math.Abs(p.X - downAt.X) + Math.Abs(p.Y - downAt.Y) > 5)
                {
                    moved = true; down = false; dragging = true;
                    POINT c; N.GetCursorPos(out c);
                    double sc = Scale;
                    dragCursor = new Point(c.X / sc, c.Y / sc);
                    dragWin = new Point(Win.Left, Win.Top);
                    hit.CaptureMouse();
                }
            };
            hit.MouseLeftButtonUp += delegate
            {
                if (dragging)
                {
                    dragging = false;
                    hit.ReleaseMouseCapture();
                    owner.Save();
                    SendToBottom();
                    return;
                }
                if (down && !moved)
                {
                    if (!panelWasOpen) OpenPanel(false);
                    else if (Panel != null) Panel.CloseNow();
                }
                down = false;
            };
            hit.LostMouseCapture += delegate { if (dragging) { dragging = false; owner.Save(); SendToBottom(); } };
            hit.MouseRightButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; Menu(); };
            Win.DragEnter += delegate(object s, DragEventArgs e) { DragFx(e, true); };
            Win.DragOver += delegate(object s, DragEventArgs e) { DragFx(e, true); };
            Win.DragLeave += delegate { Highlight(false); };
            Win.Drop += delegate(object s, DragEventArgs e) { Highlight(false); AddFrom(e); };
            Refresh();
        }

        void DragFx(DragEventArgs e, bool on)
        {
            e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Move : DragDropEffects.None;
            e.Handled = true;
            Highlight(on && e.Effects != DragDropEffects.None);
        }

        void Highlight(bool on)
        {
            bool big = (Cols > 1 || Rows > 1) && bigPanel != null;
            var target = big ? bigPanel : face;
            double k = big ? 1.02 : 1.08;
            target.BorderBrush = on ? Ui.B(Ui.Accent) : Ui.B(Color.FromArgb(0x24, 0x1B, 0x1D, 0x4E));
            target.BorderThickness = new Thickness(on ? 2 : 1);
            target.RenderTransformOrigin = new Point(0.5, 0.5);
            target.RenderTransform = on ? new ScaleTransform(k, k) : null;
        }

        // ------------------------------------------------ boyutlandırma: sağ kenar, alt kenar, sağ alt köşe
        void AddGrips(Grid root)
        {
            var right = new Border { Width = 8, HorizontalAlignment = HorizontalAlignment.Right, Background = Ui.HitClear, Cursor = Cursors.SizeWE, Margin = new Thickness(0, 10, 0, 16) };
            var bottom = new Border { Height = 8, VerticalAlignment = VerticalAlignment.Bottom, Background = Ui.HitClear, Cursor = Cursors.SizeNS, Margin = new Thickness(10, 0, 16, 0) };
            var corner = new Border { Width = 18, Height = 18, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, Background = Ui.HitClear, Cursor = Cursors.SizeNWSE };
            // Köşede, üzerine gelince beliren küçük tutamak
            var mark = new Canvas { Width = 12, Height = 12, Opacity = 0, IsHitTestVisible = false, Margin = new Thickness(0, 0, 3, 3), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom };
            mark.Children.Add(new System.Windows.Shapes.Line { X1 = 11, Y1 = 3, X2 = 3, Y2 = 11, Stroke = Ui.B(Ui.Muted), StrokeThickness = 1.5, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round });
            mark.Children.Add(new System.Windows.Shapes.Line { X1 = 11, Y1 = 7, X2 = 7, Y2 = 11, Stroke = Ui.B(Ui.Muted), StrokeThickness = 1.5, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round });
            Win.MouseEnter += delegate { mark.Opacity = 0.85; };
            Win.MouseLeave += delegate { mark.Opacity = 0; };
            Grip(right, true, false);
            Grip(bottom, false, true);
            Grip(corner, true, true);
            root.Children.Add(right);
            root.Children.Add(bottom);
            root.Children.Add(mark);
            root.Children.Add(corner);
        }

        void Grip(Border g, bool horiz, bool vert)
        {
            bool drag = false;
            g.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; drag = true; g.CaptureMouse(); };
            g.MouseMove += delegate(object s, MouseEventArgs e)
            {
                if (!drag) return;
                var p = e.GetPosition(Win);
                int c = horiz ? Math.Max(1, Math.Min(MaxCells, (int)Math.Round(p.X / CellW))) : Cols;
                int r = vert ? Math.Max(1, Math.Min(MaxCells, (int)Math.Round(p.Y / CellH))) : Rows;
                if (c != Cols || r != Rows) { Cols = c; Rows = r; Refresh(); }
            };
            g.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                if (!drag) return;
                drag = false;
                g.ReleaseMouseCapture();
                e.Handled = true;
                owner.Save();
                SendToBottom();
            };
        }

        // ------------------------------------------------ renk
        void PickColor()
        {
            var m = new PopMenu();
            var title = Ui.T("Grup rengi", 11.5, FontWeights.SemiBold, Ui.Muted);
            title.Margin = new Thickness(10, 6, 10, 2);
            var row = new WrapPanel { Width = 4 * 36, Margin = new Thickness(6, 4, 6, 2) };
            var dots = new List<System.Windows.Shapes.Ellipse>();
            Action ring = delegate
            {
                for (int i = 0; i < dots.Count; i++)
                {
                    bool cur = Palette[i][0] == ColorKey;
                    dots[i].Stroke = cur ? Ui.B(Ui.Accent) : Ui.B(Color.FromArgb(0x30, 0x1B, 0x1D, 0x4E));
                    dots[i].StrokeThickness = cur ? 2.5 : 1;
                }
            };
            foreach (var p in Palette)
            {
                string key = p[0];
                var dot = new System.Windows.Shapes.Ellipse { Width = 24, Height = 24, Fill = Ui.B(ColorOf(key)) };
                dots.Add(dot);
                var b = Ui.Button(dot, 16, delegate
                {
                    ColorKey = key;
                    ring();
                    Refresh();
                    owner.Save();
                    if (Panel != null) Panel.Tint();
                });
                b.Width = 34; b.Height = 34; b.Margin = new Thickness(1); b.ToolTip = p[1];
                row.Children.Add(b);
            }
            ring();

            // Saydamlık: 0 opak, 100 tamamen saydam (yalnızca içindekiler görünür)
            var head = new DockPanel { Margin = new Thickness(10, 8, 10, 0), Width = 4 * 36 - 8 };
            var val = Ui.T(Transparency + "%", 11, FontWeights.Normal, Ui.Muted);
            DockPanel.SetDock(val, System.Windows.Controls.Dock.Right);
            head.Children.Add(val);
            head.Children.Add(Ui.T("Saydamlık", 11.5, FontWeights.SemiBold, Ui.Muted));
            var slider = new Slider { Minimum = 0, Maximum = 100, Value = Transparency, Width = 4 * 36 - 8, Margin = new Thickness(10, 4, 10, 8), IsSnapToTickEnabled = true, TickFrequency = 5, Foreground = Ui.B(Ui.Accent) };
            slider.ValueChanged += delegate
            {
                Transparency = (int)slider.Value;
                val.Text = Transparency + "%";
                Refresh();
            };
            slider.PreviewMouseUp += delegate { owner.Save(); };
            slider.KeyUp += delegate { owner.Save(); };
            m.Closed += delegate { owner.Save(); };
            m.Custom(title).Custom(row).Custom(head).Custom(slider).ShowAtCursor(false);
        }

        // ------------------------------------------------ büyük grup: içindekileri doğrudan göster
        UIElement Big(List<string> list)
        {
            // Kutu üstte, grup adı One UI'daki gibi altında (masaüstü yazısı stilinde)
            var outer = new DockPanel { LastChildFill = true };
            var name = Ui.DesktopLabel(GroupName);
            name.TextWrapping = TextWrapping.NoWrap;
            name.HorizontalAlignment = HorizontalAlignment.Center;
            name.Margin = new Thickness(8, 3, 8, 4);
            DockPanel.SetDock(name, System.Windows.Controls.Dock.Bottom);
            outer.Children.Add(name);
            bigPanel = Ui.Glass(20, 0xEE, 14);
            bigPanel.Background = Back(ColorKey, true, Transparency);
            bigPanel.Margin = new Thickness(6, 6, 6, 0);
            var dock = new DockPanel { LastChildFill = true };
            var wrap = new WrapPanel { Margin = new Thickness(6, 6, 6, 6) };
            double innerW = CellW * Cols - 12 - 12 - 2, innerH = CellH * Rows - 6 - 26 - 14;
            double rowH = 74 + SystemFonts.IconFontSize * 1.34 * Math.Max(0, Ui.TextScale - 1);
            int perRow = Math.Max(1, (int)(innerW / (72 * Widen))), rowsFit = Math.Max(1, (int)(innerH / rowH));
            int cap = perRow * rowsFit;
            bool more = list.Count > cap;
            foreach (var p in list.Take(more ? cap - 1 : list.Count)) wrap.Children.Add(BigItem(p));
            if (more)
            {
                var plus = SeeThrough ? Ui.DesktopLabel("+" + (list.Count - cap + 1)) : Ui.T("+" + (list.Count - cap + 1), 15, FontWeights.SemiBold, Ui.Ink2);
                plus.FontSize = 15;
                plus.HorizontalAlignment = HorizontalAlignment.Center; plus.VerticalAlignment = VerticalAlignment.Center;
                var pb = Ui.Button(new Grid { Width = 68, Height = 66, Children = { plus } }, 12, delegate { OpenPanel(false); });
                pb.Margin = new Thickness(2); pb.ToolTip = Lang.S("Tümünü göster");
                pb.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; };
                wrap.Children.Add(pb);
            }
            if (list.Count == 0)
            {
                var empty = SeeThrough ? Ui.DesktopLabel("Dosyaları buraya sürükle") : Ui.T("Dosyaları buraya sürükle", 11, FontWeights.Normal, Ui.Muted);
                empty.Margin = new Thickness(8, 6, 8, 6);
                empty.TextWrapping = TextWrapping.Wrap;
                wrap.Children.Add(empty);
            }
            dock.Children.Add(wrap);
            bigPanel.Child = dock;
            outer.Children.Add(bigPanel);
            return outer;
        }

        UIElement BigItem(string path)
        {
            double k = Widen;
            var cell = new StackPanel { Width = Math.Round(66 * k), Margin = new Thickness(0, 5, 0, 3) };
            var icon = Icons.Get(path, 48);
            var holder = new Border { Width = 34, Height = 34, HorizontalAlignment = HorizontalAlignment.Center };
            holder.Child = icon != null ? (UIElement)Ui.Img(icon, 30) : Ui.G("", 22, Ui.Ink2);
            cell.Children.Add(holder);
            string name = Directory.Exists(path) || !path.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase) ? System.IO.Path.GetFileName(path) : System.IO.Path.GetFileNameWithoutExtension(path);
            var t = SeeThrough ? Ui.DesktopLabel(name) : Ui.T(name, 10.5, FontWeights.Normal, Ui.Ink);
            t.TextWrapping = TextWrapping.NoWrap;
            t.HorizontalAlignment = HorizontalAlignment.Center; t.TextAlignment = TextAlignment.Center;
            t.Margin = new Thickness(2, 4, 2, 0); t.MaxWidth = Math.Round(64 * k); t.TextTrimming = TextTrimming.CharacterEllipsis;
            cell.Children.Add(t);
            var b = Ui.Button(cell, 10, null);
            b.Width = Math.Round(70 * k); b.Margin = new Thickness(1);
            b.ToolTip = name;
            Point start = new Point();
            bool pressed = false;
            // Tıkla: aç · sürükle: gruptan çıkar · sağ tık: menü (taşıma için grubun boş yerinden tut)
            b.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; pressed = true; start = e.GetPosition(Win); b.CaptureMouse(); };
            b.MouseMove += delegate(object s, MouseEventArgs e)
            {
                if (!pressed || e.LeftButton != MouseButtonState.Pressed) return;
                var p = e.GetPosition(Win);
                if (Math.Abs(p.X - start.X) + Math.Abs(p.Y - start.Y) < 6) return;
                pressed = false;
                b.ReleaseMouseCapture();
                try { DragDrop.DoDragDrop(b, new DataObject(DataFormats.FileDrop, new[] { path }), DragDropEffects.Move | DragDropEffects.Copy); }
                catch { }
                sig = null;
                owner.RefreshAll();
            };
            b.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                if (!pressed) return;
                pressed = false;
                b.ReleaseMouseCapture();
                e.Handled = true;
                Shell.Open(path);
            };
            b.MouseRightButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                e.Handled = true;
                new PopMenu()
                    .Item("", "Aç", delegate { Shell.Open(path); })
                    .Item("", "Dosya konumunu aç", delegate { Shell.Reveal(path); })
                    .Item("", "Masaüstüne çıkar", delegate { Groups.MoveInto(path, Groups.Desktop); sig = null; owner.RefreshAll(); })
                    .ShowAtCursor(false);
            };
            return b;
        }

        public void AddFrom(DragEventArgs e)
        {
            var files = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (files == null) return;
            Directory.CreateDirectory(Dir);
            foreach (var f in files) Groups.MoveInto(f, Dir);
            owner.RefreshAll();
            if (Panel != null) Panel.Fill();
        }

        public List<string> Entries()
        {
            try
            {
                return Directory.GetDirectories(Dir).OrderBy(d => d)
                    .Concat(Directory.GetFiles(Dir).Where(f => !f.EndsWith("desktop.ini", StringComparison.OrdinalIgnoreCase)).OrderBy(f => f)).ToList();
            }
            catch { return new List<string>(); }
        }

        public void Restyle()
        {
            if (label != null) label.MaxHeight = Ui.LabelMaxHeight();
            sig = null;
            Refresh();
            if (Panel != null) Panel.Fill();
        }

        // Büyük metinde öğe hücreleri biraz genişler (adlar daha az kısalır)
        public static double Widen { get { return 1 + Math.Max(0, Ui.TextScale - 1) * 0.6; } }

        public void Refresh()
        {
            var list = Entries();
            string s = string.Join("|", list.ToArray()) + "#" + ColorKey + "#" + Transparency + "#" + Cols + "x" + Rows + "#" + GroupName;
            if (s == sig) return;
            sig = s;
            Win.Width = CellW * Cols;
            Win.Height = CellH * Rows;
            Win.ToolTip = GroupName + " · " + list.Count + Lang.S(" öğe");
            if (Cols > 1 || Rows > 1) { hit.Child = Big(list); return; }
            bigPanel = null;
            hit.Child = compact;
            face.Background = Back(ColorKey, false, Transparency);
            minis.Children.Clear();
            foreach (var p in list.Take(4))
            {
                var icon = Icons.Get(p, 32);
                minis.Children.Add(icon != null ? (UIElement)Ui.Img(icon, 22) : Ui.G("", 16, Ui.Ink2));
            }
            if (list.Count == 0) minis.Children.Add(Ui.G("", 14, Ui.Muted));
            label.Text = GroupName;
        }

        public void SendToBottom()
        {
            if (Win.Handle != IntPtr.Zero)
                N.SetWindowPos(Win.Handle, N.HWND_BOTTOM, 0, 0, 0, 0, N.SWP_NOMOVE | N.SWP_NOSIZE | N.SWP_NOACTIVATE);
        }

        public void OpenPanel(bool rename)
        {
            if (Panel != null) { Panel.W.Activate(); return; }
            Panel = new GroupPanel(this, owner);
            Panel.ShowNear(Win.Left, Win.Top, rename);
        }

        void Menu()
        {
            new PopMenu()
                .Item("", "Aç", delegate { OpenPanel(false); })
                .Item("", "Yeniden adlandır", delegate { OpenPanel(true); })
                .Item("", "Klasörü Gezgin'de aç", delegate { Shell.Open(Dir); })
                .Item("", "Renk ve saydamlık", PickColor)
                .Line()
                .Item("", "Yeni grup", owner.CreateGroup)
                .Item("", "Grubu dağıt (masaüstüne çıkar)", Dissolve)
                .ShowAtCursor(false);
        }

        void Dissolve()
        {
            foreach (var p in Entries()) Groups.MoveInto(p, Groups.Desktop);
            try { if (!Directory.EnumerateFileSystemEntries(Dir).Any()) Directory.Delete(Dir); } catch { }
            if (Panel != null) Panel.W.Close();
            owner.Remove(this);
        }

        public bool Rename(string newName)
        {
            newName = (newName ?? "").Trim();
            foreach (var c in System.IO.Path.GetInvalidFileNameChars()) newName = newName.Replace(c.ToString(), "");
            if (newName.Length == 0 || newName == GroupName) return false;
            string target = System.IO.Path.Combine(Groups.Root, newName);
            if (Directory.Exists(target)) return false;
            try { Directory.Move(Dir, target); } catch (Exception e) { App.Log("Ad degismedi: " + e.Message); return false; }
            GroupName = newName;
            Refresh();
            owner.Save();
            return true;
        }
    }

    public class GroupPanel
    {
        readonly GroupTile tile;
        readonly Groups owner;
        public ShellWindow W;
        readonly TextBox title;
        readonly TextBlock count;
        readonly WrapPanel grid;
        Border glass;
        bool dragging, closed;

        // Grubun rengini açık panele de uygula
        public void Tint()
        {
            if (glass != null) glass.Background = string.IsNullOrEmpty(tile.ColorKey) ? Ui.White(0xF2) : GroupTile.Back(tile.ColorKey, true, 0);
        }

        public GroupPanel(GroupTile tile, Groups owner)
        {
            this.tile = tile; this.owner = owner;
            W = new ShellWindow(true, false);
            W.Width = 380;
            W.SizeToContent = SizeToContent.Height;
            W.AllowDrop = true;
            glass = Ui.Glass(22, 0xF2, 22);
            glass.Margin = new Thickness(12);
            Tint();
            var root = new StackPanel { Margin = new Thickness(16, 14, 16, 14) };
            var head = new Grid();
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            title = new TextBox
            {
                Text = tile.GroupName, FontFamily = Ui.Display, FontSize = 16, FontWeight = FontWeights.SemiBold, Foreground = Ui.B(Ui.Ink),
                BorderThickness = new Thickness(0), Background = Brushes.Transparent, CaretBrush = Ui.B(Ui.Accent), Padding = new Thickness(2, 0, 2, 0)
            };
            title.KeyDown += delegate(object s, KeyEventArgs e) { if (e.Key == Key.Enter) { e.Handled = true; Commit(); grid.Focus(); } };
            title.LostKeyboardFocus += delegate { Commit(); };
            head.Children.Add(title);
            var right = new StackPanel { Orientation = Orientation.Horizontal };
            count = Ui.T("", 11, FontWeights.Normal, Ui.Muted);
            count.Margin = new Thickness(8, 0, 8, 0);
            right.Children.Add(count);
            var open = Ui.Button(Ui.G("", 12, Ui.Ink2), 8, delegate { Shell.Open(tile.Dir); });
            open.Width = 28; open.Height = 28; open.ToolTip = Lang.S("Gezgin'de aç");
            right.Children.Add(open);
            Grid.SetColumn(right, 1);
            head.Children.Add(right);
            root.Children.Add(head);
            grid = new WrapPanel { Margin = new Thickness(-4, 10, -4, 0), Focusable = true };
            var scroll = new ScrollViewer { Content = grid, MaxHeight = 400, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            root.Children.Add(scroll);
            var hint = Ui.T("Dosyaları buraya sürükle · dışarı sürükleyerek çıkar", 10.5, FontWeights.Normal, Ui.Muted);
            hint.Margin = new Thickness(2, 10, 0, 0);
            root.Children.Add(hint);
            glass.Child = root;
            W.Content = glass;

            W.Deactivated += delegate { if (!dragging) Close(); };
            W.KeyDown += delegate(object s, KeyEventArgs e) { if (e.Key == Key.Escape) Close(); };
            W.DragOver += delegate(object s, DragEventArgs e) { e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Move : DragDropEffects.None; e.Handled = true; };
            W.Drop += delegate(object s, DragEventArgs e) { if (!dragging) tile.AddFrom(e); };
            Fill();
        }

        void Commit()
        {
            if (closed) return;
            if (!tile.Rename(title.Text)) title.Text = tile.GroupName;
        }

        public void ShowNear(double tileLeft, double tileTop, bool rename)
        {
            double sw = SystemParameters.PrimaryScreenWidth, sh = SystemParameters.PrimaryScreenHeight;
            W.Left = -9999; W.Top = -9999;
            W.Show();
            W.UpdateLayout();
            double x = tileLeft + 96, y = tileTop - 8;
            if (x + W.ActualWidth > sw) x = tileLeft - W.ActualWidth + 8;
            if (y + W.ActualHeight > sh - 8) y = sh - 8 - W.ActualHeight;
            W.Left = Math.Max(0, x); W.Top = Math.Max(0, y);
            W.Activate();
            N.ForceForeground(W.Handle);
            if (rename) { title.Focus(); title.SelectAll(); }
            Current = this;
            shownAt = DateTime.Now;
        }

        // Açık grup paneli: dışarıya (masaüstü, başka pencere, dock, üst bar) tıklanınca kapanır. Panel odağı alamadığında
        // (Windows ön plan kilidi) "odak kaybı" hiç gelmediği için yalnızca ona güvenilemiyordu; fare tuşu da izlenir.
        public static GroupPanel Current;
        static bool wasDown;
        DateTime shownAt;
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern short GetAsyncKeyState(int vk);

        public static void ClickWatch()
        {
            var p = Current;
            if (p == null || p.closed) { wasDown = false; return; }
            bool down = (GetAsyncKeyState(0x01) & 0x8000) != 0 || (GetAsyncKeyState(0x02) & 0x8000) != 0 || (GetAsyncKeyState(0x04) & 0x8000) != 0;
            if (down && !wasDown && !p.dragging && (DateTime.Now - p.shownAt).TotalMilliseconds > 250)
            {
                POINT c; N.GetCursorPos(out c);
                IntPtr h = N.WindowFromPoint(c), root = h == IntPtr.Zero ? IntPtr.Zero : N.GetAncestor(h, 2);
                if (root == IntPtr.Zero) root = h;
                // Panelin kendisi, kendi grup kutusu (orası aç/kapa yapar) ve panelden açılan menüler hariç
                bool keep = root == p.W.Handle || root == p.tile.Win.Handle || IsOurMenu(root);
                if (!keep) p.Close();
            }
            wasDown = down;
        }

        static bool IsOurMenu(IntPtr h)
        {
            if (h == IntPtr.Zero || N.PidOf(h) != N.GetCurrentProcessId()) return false;
            var src = System.Windows.Interop.HwndSource.FromHwnd(h);
            return src != null && src.RootVisual is PopMenu;
        }

        public void CloseNow() { Close(); }

        void Close()
        {
            if (closed) return;
            Commit();
            closed = true;
            if (Current == this) Current = null;
            tile.PanelClosedAt = DateTime.Now;
            tile.Panel = null;
            W.Close();
            tile.Refresh();
            tile.SendToBottom();
        }

        public void Fill()
        {
            grid.Children.Clear();
            var list = tile.Entries();
            count.Text = list.Count + Lang.S(" öğe");
            foreach (var p in list) grid.Children.Add(Item(p));
            if (list.Count == 0)
            {
                var empty = Ui.T("Boş grup. Masaüstünden dosya sürükleyip bırak.", 12, FontWeights.Normal, Ui.Muted);
                empty.Margin = new Thickness(6, 16, 6, 16);
                grid.Children.Add(empty);
            }
        }

        UIElement Item(string path)
        {
            double k = GroupTile.Widen;
            var cell = new StackPanel { Width = Math.Round(78 * k), Margin = new Thickness(0, 8, 0, 6) };
            var icon = Icons.Get(path, 48);
            var holder = new Border { Width = 40, Height = 40, HorizontalAlignment = HorizontalAlignment.Center };
            holder.Child = icon != null ? (UIElement)Ui.Img(icon, 36) : Ui.G("", 24, Ui.Ink2);
            cell.Children.Add(holder);
            string name = Directory.Exists(path) || !path.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase) ? System.IO.Path.GetFileName(path) : System.IO.Path.GetFileNameWithoutExtension(path);
            var t = Ui.T(name, 11, FontWeights.Normal, Ui.Ink);
            t.HorizontalAlignment = HorizontalAlignment.Center; t.TextAlignment = TextAlignment.Center;
            t.Margin = new Thickness(3, 6, 3, 0); t.MaxWidth = Math.Round(74 * k);
            cell.Children.Add(t);
            var b = Ui.Button(cell, 12, null);
            b.Margin = new Thickness(2);
            b.ToolTip = name;
            Point start = new Point();
            bool pressed = false;
            // Tek tık: aç (masaüstündeki gibi çift tık gerekmez) · sürükle: gruptan çıkar · sağ tık: menü
            b.PreviewMouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { pressed = true; start = e.GetPosition(W); };
            b.PreviewMouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                if (!pressed) return;   // sürükleme olduysa açma
                pressed = false;
                e.Handled = true;
                Close();
                Shell.Open(path);
            };
            b.PreviewMouseMove += delegate(object s, MouseEventArgs e)
            {
                if (!pressed || e.LeftButton != MouseButtonState.Pressed) return;
                var p = e.GetPosition(W);
                if (Math.Abs(p.X - start.X) + Math.Abs(p.Y - start.Y) < 6) return;
                pressed = false;
                dragging = true;
                try { DragDrop.DoDragDrop(b, new DataObject(DataFormats.FileDrop, new[] { path }), DragDropEffects.Move | DragDropEffects.Copy); }
                catch { }
                dragging = false;
                Fill();
                owner.RefreshAll();
            };
            b.MouseRightButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                e.Handled = true;
                dragging = true;
                var m = new PopMenu()
                    .Item("", "Aç", delegate { Close(); Shell.Open(path); })
                    .Item("", "Dosya konumunu aç", delegate { Close(); Shell.Reveal(path); })
                    .Item("", "Masaüstüne çıkar", delegate { Groups.MoveInto(path, Groups.Desktop); Fill(); owner.RefreshAll(); })
                    .Line()
                    .Item("", "Geri Dönüşüm Kutusu'na gönder", delegate
                    {
                        try
                        {
                            if (Directory.Exists(path)) FileSystem.DeleteDirectory(path, UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin);
                            else FileSystem.DeleteFile(path, UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin);
                        }
                        catch { }
                        Fill(); owner.RefreshAll();
                    });
                m.Closed += delegate { dragging = false; if (!closed) W.Activate(); };
                m.ShowAtCursor(false);
            };
            return b;
        }
    }
}
