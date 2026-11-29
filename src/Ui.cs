// OCA: görsel yardımcılar (renkler, cam paneller, simgeler, menü)
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace OCA
{
    public static class Ui
    {
        public static readonly Color Ink = Color.FromRgb(0x1B, 0x1D, 0x4E);
        public static readonly Color Ink2 = Color.FromRgb(0x41, 0x46, 0x7F);
        public static readonly Color Muted = Color.FromRgb(0x5D, 0x62, 0x99);
        public static readonly Color Accent = Color.FromRgb(0x6D, 0x4A, 0xFF);
        public static readonly Color AccentDark = Color.FromRgb(0x55, 0x32, 0xE6);

        public static readonly FontFamily Text = new FontFamily("Segoe UI Variable Text, Segoe UI");
        public static readonly FontFamily Display = new FontFamily("Segoe UI Variable Display, Segoe UI");
        public static readonly FontFamily Glyphs = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");

        // Ekran ölçeği: bir WPF birimi (DIP) kaç fiziksel piksel? (%100'de 1, %150 ölçekli dizüstünde 1,5)
        // GetCursorPos / GetWindowRect fiziksel piksel verir; pencere Left/Top ise DIP'tir.
        public static double Scale { get { return Math.Max(0.5, N.GetSystemMetrics(0) / SystemParameters.PrimaryScreenWidth); } }

        // Metin boyutu ayarı (Windows'tan bağımsız): OCA'nın çizdiği yazılar bu oranla büyür/küçülür, açık pencerelerde de
        // anında. Büyük gösterge yazıları (saat, sıcaklık gibi 18 pt üstü) sabit kalır ki widget düzenleri bozulmasın.
        public static double TextScale = 1.0;
        static readonly List<KeyValuePair<WeakReference, double>> sized = new List<KeyValuePair<WeakReference, double>>();
        static int sizedAdds;

        static double Track(TextBlock t, double size)
        {
            if (size > 18) return size;
            sized.Add(new KeyValuePair<WeakReference, double>(new WeakReference(t), size));
            if (++sizedAdds >= 3000) { sizedAdds = 0; sized.RemoveAll(p => !p.Key.IsAlive); }
            return size * TextScale;
        }

        public static void SetTextScale(double s)
        {
            TextScale = s;
            sized.RemoveAll(p => !p.Key.IsAlive);
            foreach (var p in sized)
            {
                var t = p.Key.Target as TextBlock;
                if (t != null) t.FontSize = p.Value * s;
            }
        }

        // Masaüstü yazısının en fazla yüksekliği: normalde iki satır, büyük metinde tek satır (kutuya sığsın)
        public static double LabelMaxHeight()
        {
            double fs = SystemFonts.IconFontSize * TextScale;
            return Math.Ceiling(fs * 1.34 * (TextScale > 1.2 ? 1 : 2)) + 1;
        }

        public static SolidColorBrush B(Color c) { var b = new SolidColorBrush(c); b.Freeze(); return b; }
        public static SolidColorBrush B(byte a, Color c) { return B(Color.FromArgb(a, c.R, c.G, c.B)); }
        public static SolidColorBrush White(byte a) { return B(Color.FromArgb(a, 255, 255, 255)); }

        public static readonly SolidColorBrush Clear = B(Color.FromArgb(0, 0, 0, 0));
        public static readonly SolidColorBrush HitClear = B(Color.FromArgb(1, 255, 255, 255));
        public static readonly SolidColorBrush Hover = B(Color.FromArgb(0x14, 0x1B, 0x1D, 0x4E));
        public static readonly SolidColorBrush AccentSoft = B(Color.FromArgb(0x22, 0x6D, 0x4A, 0xFF));

        // Maketteki beyaz buzlu cam panel
        public static Border Glass(double radius, byte alpha, double shadow)
        {
            var b = new Border();
            b.CornerRadius = new CornerRadius(radius);
            b.Background = White(alpha);
            b.BorderBrush = B(Color.FromArgb(0x24, 0x1B, 0x1D, 0x4E));
            b.BorderThickness = new Thickness(1);
            if (shadow > 0)
            {
                b.Effect = new DropShadowEffect
                {
                    BlurRadius = shadow, ShadowDepth = shadow / 6, Direction = 270, Opacity = 0.20,
                    Color = Color.FromRgb(0x37, 0x30, 0xA3), RenderingBias = RenderingBias.Performance
                };
            }
            return b;
        }

        // Masaüstü kısayollarının yazısı gibi: Windows simge yazı tipi, beyaz, ince koyu gölge
        public static TextBlock DesktopLabel(string s)
        {
            var t = new TextBlock();
            t.Text = s;
            t.FontFamily = SystemFonts.IconFontFamily;
            t.FontSize = Track(t, SystemFonts.IconFontSize);
            t.FontWeight = SystemFonts.IconFontWeight;
            t.FontStyle = SystemFonts.IconFontStyle;
            t.Foreground = Brushes.White;
            t.TextWrapping = TextWrapping.Wrap;
            t.TextTrimming = TextTrimming.CharacterEllipsis;
            t.MaxHeight = LabelMaxHeight();
            t.Effect = new DropShadowEffect { Color = Colors.Black, ShadowDepth = 1, Direction = 315, BlurRadius = 3, Opacity = 0.9 };
            return t;
        }

        public static TextBlock T(string s, double size, FontWeight w, Color c)
        {
            s = Lang.S(s);   // arayüz dili (sistem dili Türkçe değilse İngilizce)
            var t = new TextBlock();
            t.Text = s;
            t.FontFamily = Text;
            t.FontSize = Track(t, size);
            t.FontWeight = w;
            t.Foreground = B(c);
            t.VerticalAlignment = VerticalAlignment.Center;
            t.TextTrimming = TextTrimming.CharacterEllipsis;
            TextOptions.SetTextFormattingMode(t, TextFormattingMode.Display);
            return t;
        }

        // Saydam zeminde okunaklı: normal yazı tipi, beyaz, ince koyu gölge (widget'lar saydamken)
        public static TextBlock Light(string s, double size, FontWeight w)
        {
            s = Lang.S(s);
            var t = new TextBlock();
            t.Text = s;
            t.FontFamily = Text;
            t.FontSize = Track(t, size);
            t.FontWeight = w;
            t.Foreground = Brushes.White;
            t.VerticalAlignment = VerticalAlignment.Center;
            t.TextTrimming = TextTrimming.CharacterEllipsis;
            t.Effect = new DropShadowEffect { Color = Colors.Black, ShadowDepth = 1, Direction = 315, BlurRadius = 3, Opacity = 0.92 };
            return t;
        }

        public static TextBlock G(string glyph, double size, Color c)
        {
            var t = new TextBlock();
            t.Text = glyph;
            t.FontFamily = Glyphs;
            t.FontSize = size;
            t.Foreground = B(c);
            t.VerticalAlignment = VerticalAlignment.Center;
            t.HorizontalAlignment = HorizontalAlignment.Center;
            return t;
        }

        public static Rectangle Sep(double h)
        {
            var r = new Rectangle();
            r.Width = 1; r.Height = h;
            r.Fill = B(Color.FromArgb(0x22, 0x1B, 0x1D, 0x4E));
            r.Margin = new Thickness(6, 0, 6, 0);
            r.VerticalAlignment = VerticalAlignment.Center;
            return r;
        }

        // Tıklanabilir yüzey: üstüne gelince hafif arka plan
        public static Border Button(UIElement content, double radius, Action click)
        {
            var b = new Border();
            b.Child = content;
            b.CornerRadius = new CornerRadius(radius);
            b.Background = HitClear;
            b.Cursor = Cursors.Hand;
            var normal = (Brush)HitClear;
            b.MouseEnter += delegate { if (b.Tag == null) b.Background = Hover; };
            b.MouseLeave += delegate { if (b.Tag == null) b.Background = normal; };
            if (click != null) b.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; click(); };
            return b;
        }

        public static Image Img(ImageSource src, double size)
        {
            var i = new Image();
            i.Source = src;
            i.Width = size; i.Height = size;
            RenderOptions.SetBitmapScalingMode(i, BitmapScalingMode.HighQuality);
            i.VerticalAlignment = VerticalAlignment.Center;
            return i;
        }

        // Başlat düğmesi işareti: yuvarlak pencere çizimi
        public static UIElement StartMark(double size, Color c)
        {
            var g = new Canvas();
            g.Width = size; g.Height = size;
            var outer = new Rectangle { Width = size, Height = size, RadiusX = size * 0.26, RadiusY = size * 0.26, Stroke = B(c), StrokeThickness = 1.8 };
            var h = new Line { X1 = 0, Y1 = size * 0.38, X2 = size, Y2 = size * 0.38, Stroke = B(c), StrokeThickness = 1.8 };
            var v = new Line { X1 = size * 0.38, Y1 = size * 0.38, X2 = size * 0.38, Y2 = size, Stroke = B(c), StrokeThickness = 1.8 };
            g.Children.Add(outer); g.Children.Add(h); g.Children.Add(v);
            return g;
        }
    }

    // Kabuk pencereleri için ortak taban: çerçevesiz, saydam, görev çubuğunda görünmez
    public class ShellWindow : Window
    {
        public IntPtr Handle;
        readonly bool noActivate;

        public ShellWindow(bool topmost, bool noActivate)
        {
            this.noActivate = noActivate;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            ShowActivated = !noActivate;
            Topmost = topmost;
            UseLayoutRounding = true;
            SnapsToDevicePixels = true;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
            SourceInitialized += delegate
            {
                Handle = new WindowInteropHelper(this).Handle;
                N.MakeToolWindow(Handle, this.noActivate);
            };
        }
    }

    // Maketteki açık renkli açılır menü
    public class PopMenu : ShellWindow
    {
        readonly StackPanel list = new StackPanel();
        bool closing;
        public bool Back;   // bir öğe seçildi ya da Esc'e basıldı: açan pencereye geri dönülmeli

        public PopMenu() : base(true, false)
        {
            SizeToContent = SizeToContent.WidthAndHeight;
            var glass = Ui.Glass(12, 0xF4, 18);
            glass.Margin = new Thickness(12);
            glass.Padding = new Thickness(5);
            glass.Child = list;
            Content = glass;
            // Odak kaybında hemen değil, Windows odak geçişini bitirdikten sonra kapan: aktif pencereyi odak geçişinin
            // ortasında yok etmek Windows'un odağı arkadaki bir pencereye vermesine ve tıklamanın kaybolmasına yol açıyor.
            Deactivated += delegate { Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background, new Action(SafeClose)); };
            KeyDown += delegate(object s, KeyEventArgs e) { if (e.Key == Key.Escape) { Back = true; SafeClose(); } };
        }

        void SafeClose() { if (closing) return; closing = true; Close(); }

        // Menüye özel içerik (ör. renk seçici) ekle / menüyü dışarıdan kapat
        public PopMenu Custom(UIElement e) { list.Children.Add(e); return this; }
        public void CloseMenu() { Back = true; SafeClose(); }

        public PopMenu Item(string glyph, string text, Action act)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(10, 7, 18, 7) };
            var g = Ui.G(glyph ?? "", 13, Ui.Ink2);
            g.Width = 20;
            row.Children.Add(g);
            var t = Ui.T(text, 12.5, FontWeights.Normal, Ui.Ink);   // Ui.T metni çevirir
            t.Margin = new Thickness(8, 0, 0, 0);
            row.Children.Add(t);
            list.Children.Add(Ui.Button(row, 7, delegate { Back = true; SafeClose(); if (act != null) act(); }));
            return this;
        }

        public PopMenu Line()
        {
            var r = new Rectangle { Height = 1, Fill = Ui.B(Color.FromArgb(0x1A, 0x1B, 0x1D, 0x4E)), Margin = new Thickness(8, 4, 8, 4) };
            list.Children.Add(r);
            return this;
        }

        // Verilen ekran noktasında (DIP) aç: menünün cam kartının sol üst köşesi tam bu noktaya gelir
        public void ShowAt(double x, double y)
        {
            Left = -9999; Top = -9999;
            Show();
            UpdateLayout();
            double sw = SystemParameters.PrimaryScreenWidth, sh = SystemParameters.PrimaryScreenHeight;
            Left = Math.Min(Math.Max(0, x - 17), sw - ActualWidth);
            Top = Math.Min(Math.Max(0, y - 17), sh - ActualHeight);
            Activate();
        }

        // Fare imlecinin yanında, ekrana sığacak şekilde aç
        public void ShowAtCursor(bool above)
        {
            POINT p; N.GetCursorPos(out p);
            // İmleç fiziksel pikselde, pencere konumu DIP'te: ölçekli ekranda (%125, %150) çevirmeden açınca menü
            // imlecin çok sağında / ekranın en sağında açılıyordu
            double s = Ui.Scale, px = p.X / s, py = p.Y / s;
            Left = -9999; Top = -9999;
            Show();
            UpdateLayout();
            double w = ActualWidth, h = ActualHeight;
            double sw = SystemParameters.PrimaryScreenWidth, sh = SystemParameters.PrimaryScreenHeight;
            double x = Math.Min(Math.Max(0, px - 12), sw - w);
            double y = above ? py - h + 12 : py - 12;
            y = Math.Min(Math.Max(0, y), sh - h);
            Left = x; Top = y;
            Activate();
        }
    }

    // Kabuk simgeleri: dosya, kısayol, klasör ya da shell:AppsFolder\... için şeffaf simge
    public static class Icons
    {
        static readonly Dictionary<string, ImageSource> cache = new Dictionary<string, ImageSource>(StringComparer.OrdinalIgnoreCase);

        public static ImageSource Get(string parsingName, int size)
        {
            if (string.IsNullOrEmpty(parsingName)) return null;
            string key = size + "|" + parsingName;
            ImageSource img;
            if (cache.TryGetValue(key, out img)) return img;
            img = Load(parsingName, size);
            cache[key] = img;
            return img;
        }

        static ImageSource Load(string name, int size)
        {
            IShellItemImageFactory f = null;
            try
            {
                Guid iid = new Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b");
                if (N.SHCreateItemFromParsingName(name, IntPtr.Zero, ref iid, out f) != 0 || f == null) return null;
                IntPtr hbm;
                // 0x4: yalnızca simge (küçük resim değil), 0x1: daha büyüğü olabilir
                int hr = f.GetImage(new SIZE { cx = size, cy = size }, 0x4 | 0x1, out hbm);
                if (hr != 0 || hbm == IntPtr.Zero) return null;
                try { return FromHBitmap(hbm); }
                finally { N.DeleteObject(hbm); }
            }
            catch { return null; }
            finally { if (f != null) Marshal.ReleaseComObject(f); }
        }

        static BitmapSource FromHBitmap(IntPtr hbm)
        {
            DIBSECTION ds;
            if (N.GetObject(hbm, Marshal.SizeOf(typeof(DIBSECTION)), out ds) == 0 || ds.dsBm.bmBits == IntPtr.Zero || ds.dsBm.bmBitsPixel != 32)
            {
                var s = Imaging.CreateBitmapSourceFromHBitmap(hbm, IntPtr.Zero, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                s.Freeze();
                return s;
            }
            int w = ds.dsBm.bmWidth, h = Math.Abs(ds.dsBm.bmHeight), stride = w * 4;
            var px = new byte[stride * h];
            Marshal.Copy(ds.dsBm.bmBits, px, 0, px.Length);
            if (ds.dsBmih.biHeight > 0)
            {
                var row = new byte[stride];
                for (int y = 0; y < h / 2; y++)
                {
                    Buffer.BlockCopy(px, y * stride, row, 0, stride);
                    Buffer.BlockCopy(px, (h - 1 - y) * stride, px, y * stride, stride);
                    Buffer.BlockCopy(row, 0, px, (h - 1 - y) * stride, stride);
                }
            }
            bool anyAlpha = false;
            for (int i = 3; i < px.Length; i += 4) if (px[i] != 0) { anyAlpha = true; break; }
            if (!anyAlpha) for (int i = 3; i < px.Length; i += 4) px[i] = 255;
            var src = BitmapSource.Create(w, h, 96, 96, PixelFormats.Pbgra32, null, px, stride);
            src.Freeze();
            return src;
        }
    }
}
