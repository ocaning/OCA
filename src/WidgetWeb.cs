// OCA: Not widget'ı (yerinde düzenlenen masaüstü notu). Web sitesi / YouTube widget'ları WebHost.cs içinde.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Path = System.IO.Path;

namespace OCA
{
    // ------------------------------------------------------------------ Not
    public class NoteView
    {
        readonly Widget w;
        readonly Border root = new Border();
        int cols = 2, rows = 2;
        bool see, loaded;
        string text = "";

        public NoteView(Widget w) { this.w = w; }

        string Id
        {
            get
            {
                if (string.IsNullOrEmpty(w.Extra)) { w.Extra = Guid.NewGuid().ToString("N").Substring(0, 10); w.Saved(); }
                return w.Extra;
            }
        }
        string FilePath { get { return Path.Combine(App.DataDir, "notlar", Id + ".txt"); } }

        TextBlock L(string s, double size, FontWeight weight, Color dark) { return see ? Ui.Light(s, size, weight) : Ui.T(s, size, weight, dark); }

        public UIElement Build(int c, int r)
        {
            cols = c; rows = r;
            if (!loaded)
            {
                loaded = true;
                try { if (File.Exists(FilePath)) text = File.ReadAllText(FilePath, Encoding.UTF8); } catch { }
            }
            Fill();
            return root;
        }

        void SaveText()
        {
            try { Directory.CreateDirectory(Path.GetDirectoryName(FilePath)); File.WriteAllText(FilePath, text ?? "", Encoding.UTF8); }
            catch (Exception e) { App.Log("Not kaydedilemedi: " + e.Message); }
        }

        void Fill()
        {
            see = w.SeeThrough;
            double scale = Math.Min(1.4, Math.Max(0.9, cols / 2.2));
            var grid = new Grid { Margin = new Thickness(14, 10, 12, 12) };
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            var head = new DockPanel { LastChildFill = true, Margin = new Thickness(0, 0, 0, 6) };
            var edit = Ui.Button(Ui.G("\uE70F", 12, see ? Colors.White : Ui.Ink2), 8, Edit);
            edit.Width = 26; edit.Height = 24; edit.ToolTip = Lang.S("Düzenle");
            DockPanel.SetDock(edit, System.Windows.Controls.Dock.Right);
            head.Children.Add(edit);
            var icon = Ui.G("\uE70B", 13 * scale, see ? Colors.White : Ui.Accent);
            icon.VerticalAlignment = VerticalAlignment.Center;
            head.Children.Add(icon);
            var title = L("Not", 13.5 * scale, FontWeights.SemiBold, Ui.Ink);
            title.Margin = new Thickness(7, 0, 0, 0);
            title.VerticalAlignment = VerticalAlignment.Center;
            head.Children.Add(title);
            grid.Children.Add(head);

            bool empty = string.IsNullOrWhiteSpace(text);
            var body = L(empty ? "Not yazmak için tıkla" : text, 12.5 * scale, FontWeights.Normal, empty ? Ui.Muted : Ui.Ink);
            body.TextWrapping = TextWrapping.Wrap;
            body.TextTrimming = TextTrimming.CharacterEllipsis;
            body.VerticalAlignment = VerticalAlignment.Top;
            body.LineHeight = 17 * scale;
            if (empty) body.Opacity = 0.75;
            var bodyBtn = Ui.Button(body, 8, Edit);
            bodyBtn.Padding = new Thickness(2);
            bodyBtn.Cursor = Cursors.IBeam;
            bodyBtn.Tag = "yazi";   // tıklanabilir (sürükleme başlatmaz)
            Grid.SetRow(bodyBtn, 1);
            grid.Children.Add(bodyBtn);
            root.Child = grid;
        }

        // Widget'ın üstünde, aynı boyutta yazı alanı aç (yerinde düzenleme gibi)
        public void Edit()
        {
            var m = new PopMenu();
            bool cancel = false;
            double cw = Math.Max(220, w.Win.Width - 14 - 10), ch = Math.Max(110, w.Win.Height - 14 - 40);
            var box = new TextBox
            {
                Text = text, Width = cw, Height = ch, Margin = new Thickness(0),
                FontFamily = Ui.Text, FontSize = 13, Foreground = Ui.B(Ui.Ink), AcceptsReturn = true, AcceptsTab = true,
                TextWrapping = TextWrapping.Wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Background = Ui.White(0xFF), BorderBrush = Ui.B(Color.FromArgb(0x30, 0x1B, 0x1D, 0x4E)), BorderThickness = new Thickness(1), Padding = new Thickness(8)
            };
            box.PreviewKeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.Key == Key.Escape) { e.Handled = true; cancel = true; m.CloseMenu(); }
                else if (e.Key == Key.Enter && (Keyboard.Modifiers & ModifierKeys.Control) != 0) { e.Handled = true; m.CloseMenu(); }
            };
            var hint = Ui.T("Dışarı tıkla ya da Ctrl+Enter: kaydet · Esc: vazgeç", 10, FontWeights.Normal, Ui.Muted);
            hint.Margin = new Thickness(4, 6, 4, 2);
            m.Closed += delegate
            {
                if (cancel) return;
                if (box.Text != text) { text = box.Text; SaveText(); }
                Fill();
            };
            m.Custom(box).Custom(hint);
            m.ShowAt(w.Win.Left + 7, w.Win.Top + 7);
            box.Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(delegate { box.Focus(); box.CaretIndex = box.Text.Length; }));
        }
    }
}
