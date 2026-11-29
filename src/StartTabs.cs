// OCA: Başlat menüsünde kullanıcının kendi sekmeleri.
// "+" ile yeni sekme açılır ve adı hemen yazılır; uygulamalar ve dosyalar sağ tık menüsündeki "… sekmesine ekle" ile,
// sekmenin içindeki "Dosya ekle" düğmesiyle ya da sürükle-bırakla eklenir. Sekmeler sekmeler.txt dosyasında saklanır.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace OCA
{
    public partial class StartMenu
    {
        class TabItem { public string Path, Name; }
        class Tab { public string Name; public readonly List<TabItem> Items = new List<TabItem>(); }

        readonly List<Tab> tabs = new List<Tab>();
        int editingTab = -1;      // adı yazılmakta olan sekme
        bool editingNew;          // yeni açılan sekme (Esc'te silinir)
        bool dialogOpen;          // dosya seçme penceresi açıkken Başlat kapanmasın

        static string TabFile { get { return System.IO.Path.Combine(App.DataDir, "sekmeler.txt"); } }

        // Biçim: "[Sekme adı]" satırı, ardından "yol|ad" satırları
        void LoadTabs()
        {
            tabs.Clear();
            try
            {
                if (!File.Exists(TabFile)) return;
                Tab cur = null;
                foreach (var line in File.ReadAllLines(TabFile))
                {
                    if (line.StartsWith("[") && line.EndsWith("]")) { cur = new Tab { Name = line.Substring(1, line.Length - 2) }; tabs.Add(cur); continue; }
                    var p = line.Split('|');
                    if (cur != null && p.Length >= 2 && p[0].Length > 0) cur.Items.Add(new TabItem { Path = p[0], Name = p[1] });
                }
            }
            catch (Exception e) { App.Log("Sekmeler okunamadi: " + e.Message); }
        }

        void SaveTabs()
        {
            try
            {
                var lines = new List<string>();
                foreach (var t in tabs)
                {
                    lines.Add("[" + t.Name.Replace("]", ")") + "]");
                    foreach (var i in t.Items) lines.Add(i.Path + "|" + i.Name.Replace("|", " "));
                }
                File.WriteAllLines(TabFile, lines.ToArray());
            }
            catch (Exception e) { App.Log("Sekmeler yazilamadi: " + e.Message); }
        }

        string UniqueTabName(string baseName)
        {
            string n = baseName;
            int k = 2;
            while (tabs.Any(t => string.Equals(t.Name, n, StringComparison.CurrentCultureIgnoreCase))) n = baseName + " " + k++;
            return n;
        }

        Tab CurrentTab
        {
            get
            {
                int i;
                if (view != null && view.StartsWith("tab:") && int.TryParse(view.Substring(4), out i) && i >= 0 && i < tabs.Count) return tabs[i];
                return null;
            }
        }

        // ------------------------------------------------ sekme çipleri
        Border Chip(UIElement content, bool on)
        {
            var b = Ui.Button(content, 14, null);
            b.Height = 30; b.Padding = new Thickness(14, 0, 14, 0); b.Margin = new Thickness(0, 0, 6, 0);
            b.BorderThickness = new Thickness(1); b.Tag = "sabit";
            if (on) b.Background = Ui.B(Ui.Accent);
            else { b.Background = Ui.B(Color.FromArgb(0x0C, 0x1B, 0x1D, 0x4E)); b.BorderBrush = Ui.B(Color.FromArgb(0x14, 0x1B, 0x1D, 0x4E)); }
            return b;
        }

        void AddTabChips()
        {
            for (int i = 0; i < tabs.Count; i++)
            {
                int idx = i;
                string key = "tab:" + i;
                bool on = key == view;
                if (idx == editingTab)
                {
                    var box = new TextBox
                    {
                        Text = tabs[idx].Name, FontFamily = Ui.Text, FontSize = 12.5, FontWeight = FontWeights.SemiBold,
                        Foreground = Brushes.White, CaretBrush = Brushes.White, Background = Brushes.Transparent,
                        BorderThickness = new Thickness(0), MinWidth = 70, MaxLength = 24, VerticalContentAlignment = VerticalAlignment.Center, Padding = new Thickness(0)
                    };
                    var editChip = Chip(box, true);
                    editChip.Padding = new Thickness(12, 0, 12, 0);
                    box.PreviewKeyDown += delegate(object s, KeyEventArgs e)
                    {
                        if (e.Key == Key.Enter) { e.Handled = true; CommitTabName(box.Text); }
                        else if (e.Key == Key.Escape) { e.Handled = true; CancelTabEdit(); }
                    };
                    box.LostKeyboardFocus += delegate { if (editingTab == idx) CommitTabName(box.Text); };
                    chips.Children.Add(editChip);
                    box.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Input, new Action(delegate { box.Focus(); Keyboard.Focus(box); box.SelectAll(); }));
                    continue;
                }
                var t = Ui.T(tabs[idx].Name, 12.5, on ? FontWeights.SemiBold : FontWeights.Normal, on ? Colors.White : Ui.Ink2);
                var chip = Chip(t, on);
                chip.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; search.Text = ""; SetView(key); };
                chip.MouseRightButtonUp += delegate(object s, MouseButtonEventArgs e)
                {
                    e.Handled = true;
                    ShowMenu(new PopMenu()
                        .Item("", "Yeniden adlandır", delegate { editingTab = idx; editingNew = false; SetView("tab:" + idx); })
                        .Item("", "Sekmeyi sil", delegate
                        {
                            tabs.RemoveAt(idx);
                            SaveTabs();
                            SetView("home");
                        }));
                };
                chips.Children.Add(chip);
            }
            // "+": yeni sekme
            var plus = Chip(Ui.G("", 12, Ui.Ink2), false);
            plus.Padding = new Thickness(10, 0, 10, 0);
            plus.ToolTip = Lang.S("Yeni sekme");
            plus.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; NewTab(null, null); };
            chips.Children.Add(plus);
        }

        // Yeni sekme aç; isteğe bağlı ilk öğesiyle. Adı hemen yazılabilir.
        void NewTab(string path, string name)
        {
            var t = new Tab { Name = UniqueTabName("Yeni sekme") };
            if (path != null) t.Items.Add(new TabItem { Path = path, Name = name ?? System.IO.Path.GetFileName(path) });
            tabs.Add(t);
            SaveTabs();
            editingTab = tabs.Count - 1;
            editingNew = path == null;
            search.Text = "";
            SetView("tab:" + editingTab);
        }

        void CommitTabName(string text)
        {
            if (editingTab < 0 || editingTab >= tabs.Count) { editingTab = -1; return; }
            int idx = editingTab;
            editingTab = -1;
            string n = (text ?? "").Trim();
            if (n.Length > 0 && !tabs.Where((t, i) => i != idx).Any(t => string.Equals(t.Name, n, StringComparison.CurrentCultureIgnoreCase))) tabs[idx].Name = n;
            SaveTabs();
            BuildChips();
            if (CurrentTab != null) ShowTab(CurrentTab);
        }

        void CancelTabEdit()
        {
            if (editingTab < 0) return;
            int idx = editingTab;
            editingTab = -1;
            if (editingNew && idx < tabs.Count && tabs[idx].Items.Count == 0) { tabs.RemoveAt(idx); SaveTabs(); SetView("home"); return; }
            BuildChips();
        }

        // ------------------------------------------------ sekmeye ekleme
        void AddToTab(Tab t, string path, string name)
        {
            if (t.Items.Any(i => string.Equals(i.Path, path, StringComparison.OrdinalIgnoreCase))) return;
            t.Items.Add(new TabItem { Path = path, Name = name ?? System.IO.Path.GetFileName(path) });
            SaveTabs();
            if (CurrentTab == t) ShowTab(t);
        }

        // Sağ tık menüsünün sonuna "… sekmesine ekle" seçenekleri
        void AddTabItems(PopMenu m, string path, string name)
        {
            if (string.IsNullOrEmpty(path)) return;
            m.Line();
            foreach (var t in tabs)
            {
                var tab = t;
                if (CurrentTab == tab) continue;
                m.Item("", "“" + tab.Name + Lang.S("” sekmesine ekle"), delegate { AddToTab(tab, path, name); });
            }
            m.Item("", "Yeni sekmeye ekle", delegate { NewTab(path, name); });
        }

        void ShowMenu(PopMenu m, string path, string name)
        {
            AddTabItems(m, path, name);
            ShowMenu(m);
        }

        static string DisplayName(string path)
        {
            string n = System.IO.Path.GetFileName(path.TrimEnd('\\'));
            if (n.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase) || n.EndsWith(".url", StringComparison.OrdinalIgnoreCase)) n = System.IO.Path.GetFileNameWithoutExtension(n);
            return n.Length > 0 ? n : path;
        }

        void AddFilesToCurrent(IEnumerable<string> files)
        {
            var t = CurrentTab;
            if (t == null) return;
            foreach (var f in files) AddToTab(t, f, DisplayName(f));
        }

        void PickFiles()
        {
            var t = CurrentTab;
            if (t == null) return;
            var dlg = new Microsoft.Win32.OpenFileDialog { Multiselect = true, Title = "“" + t.Name + Lang.S("” sekmesine dosya ekle"), DereferenceLinks = false };
            dialogOpen = true;
            bool? ok;
            try { ok = dlg.ShowDialog(W); }
            finally { dialogOpen = false; }
            W.Activate();
            if (ok == true) AddFilesToCurrent(dlg.FileNames);
        }

        // ------------------------------------------------ sekme görünümü
        void ShowTab(Tab t)
        {
            listPanel.Children.Clear();
            var head = new Grid { Margin = new Thickness(4, 4, 4, 4) };
            var left = new StackPanel { Orientation = Orientation.Horizontal };
            var title = Ui.T(t.Name, 13, FontWeights.Bold, Ui.Ink);
            title.VerticalAlignment = VerticalAlignment.Center;
            left.Children.Add(title);
            var count = Ui.T(t.Items.Count + Lang.S(" öğe"), 11.5, FontWeights.Normal, Ui.Muted);
            count.Margin = new Thickness(10, 0, 0, 0); count.VerticalAlignment = VerticalAlignment.Center;
            left.Children.Add(count);
            head.Children.Add(left);
            var addRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(10, 3, 10, 3) };
            addRow.Children.Add(Ui.G("", 10, Ui.Ink2));
            var addText = Ui.T("Dosya ekle", 12, FontWeights.Normal, Ui.Ink2);
            addText.Margin = new Thickness(6, 0, 0, 0);
            addRow.Children.Add(addText);
            var add = Ui.Button(addRow, 8, PickFiles);
            add.Background = Ui.B(Color.FromArgb(0x0E, 0x1B, 0x1D, 0x4E)); add.Tag = "sabit";
            add.HorizontalAlignment = HorizontalAlignment.Right;
            head.Children.Add(add);
            listPanel.Children.Add(head);

            if (t.Items.Count == 0)
            {
                var hint = Ui.T(Lang.S("Bu sekme boş. Bir uygulamaya ya da dosyaya sağ tıklayıp “") + t.Name + Lang.S(" sekmesine ekle”yi seç, “Dosya ekle”yi kullan ya da dosyaları buraya sürükle."), 12, FontWeights.Normal, Ui.Muted);
                hint.TextWrapping = TextWrapping.Wrap;
                hint.Margin = new Thickness(8, 18, 8, 18);
                listPanel.Children.Add(hint);
                return;
            }
            var grid = new WrapPanel { Margin = new Thickness(0, 4, 0, 0) };
            foreach (var it in t.Items) grid.Children.Add(TabTile(t, it));
            listPanel.Children.Add(grid);
        }

        UIElement TabTile(Tab t, TabItem it)
        {
            var cell = new StackPanel { Width = 92, Margin = new Thickness(0, 10, 0, 8) };
            var holder = new Border { Width = 40, Height = 40, HorizontalAlignment = HorizontalAlignment.Center };
            var icon = Icons.Get(it.Path, 48);
            holder.Child = icon != null ? (UIElement)Ui.Img(icon, 36) : Ui.G("", 24, Ui.Ink2);
            cell.Children.Add(holder);
            var name = Ui.T(it.Name, 11.5, FontWeights.Normal, Ui.Ink);
            name.HorizontalAlignment = HorizontalAlignment.Center; name.TextAlignment = TextAlignment.Center;
            name.Margin = new Thickness(4, 7, 4, 0); name.MaxWidth = 88; name.TextTrimming = TextTrimming.CharacterEllipsis;
            cell.Children.Add(name);
            var b = Ui.Button(cell, 12, delegate { Launch(it.Path); });
            b.Margin = new Thickness(2);
            b.ToolTip = it.Path.StartsWith("shell:", StringComparison.OrdinalIgnoreCase) ? it.Name : it.Path;
            bool isFile = !it.Path.StartsWith("shell:", StringComparison.OrdinalIgnoreCase);
            b.MouseRightButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                e.Handled = true;
                var m = new PopMenu().Item("", "Aç", delegate { Launch(it.Path); });
                if (isFile) m.Item("", "Dosya konumunu aç", delegate { Close(); Shell.Reveal(it.Path); });
                else m.Item("", "Dock'a sabitle", delegate { App.DockBar.AddPin(it.Path, it.Name); });
                m.Line().Item("", "Sekmeden kaldır", delegate { t.Items.Remove(it); SaveTabs(); ShowTab(t); });
                ShowMenu(m);
            };
            return b;
        }

        // Sekme açıkken Başlat'a dosya bırakılınca o sekmeye ekle
        void SetupTabDrop()
        {
            W.AllowDrop = true;
            W.DragOver += delegate(object s, DragEventArgs e)
            {
                e.Effects = CurrentTab != null && e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Link : DragDropEffects.None;
                e.Handled = true;
            };
            W.Drop += delegate(object s, DragEventArgs e)
            {
                var files = e.Data.GetData(DataFormats.FileDrop) as string[];
                if (files != null) AddFilesToCurrent(files);
            };
        }
    }
}
