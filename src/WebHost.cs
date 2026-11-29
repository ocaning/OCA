// OCA: varsayılan tarayıcıda çalışan Web sitesi ve YouTube widget'ları.
// Tarayıcı (Chromium tabanlı varsayılan tarayıcı; değilse Edge) kenarlıksız "uygulama penceresi" (--app) olarak, TÜM
// widget'ların paylaştığı tek profille (web\ortak) açılır: bir kez oturum açmak yeter, kalıcıdır.
// Her pencere önce kabuğun yerel başlangıç sayfasını ("mm-<kimlik>" başlıklı) açar; böylece pencere ve sayfa kesin eşlenir.
// Sonra tarayıcının yerel denetim kanalı (DevTools, yalnızca 127.0.0.1) üzerinden sayfaya gidilir; YouTube'da sayfaya
// küçük bir stil/betik eklenir: oynatırken yalnızca video, arama ve çalma listelerinde liste görünür.
// Pencere görev listesinden gizlenir, başlık çubuğu bölge (SetWindowRgn) ile kırpılır ve kartın içerik alanına oturtulur.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Path = System.IO.Path;

namespace OCA
{
    // ------------------------------------------------------------------ Web sitesi / YouTube kartı
    public class WebCard
    {
        readonly Widget w;
        public readonly bool Yt;
        readonly Border root = new Border();
        Border area;
        TextBlock status, hintText;
        public BrowserHost Host;
        bool see;
        string lastQuery = "";
        const double HeadH = 30;

        public WebCard(Widget w, bool youtube) { this.w = w; Yt = youtube; }

        TextBlock L(string s, double size, FontWeight weight, Color dark) { return see ? Ui.Light(s, size, weight) : Ui.T(s, size, weight, dark); }

        // Kayıtlı bağlantı (widget'a sabit): YouTube için "" | "v=ID[&list=L]" | "list=L" | "q=aranan"; web için adres
        string Spec { get { return w.Extra ?? ""; } }

        string SavedUrl { get { return Yt ? YtUrl(Spec) : Spec; } }

        static string YtUrl(string s)
        {
            if (s.StartsWith("v=")) return "https://www.youtube.com/watch?" + s;
            if (s.StartsWith("list=")) return "https://www.youtube.com/playlist?" + s;
            if (s.StartsWith("q=")) return "https://www.youtube.com/results?search_query=" + s.Substring(2);
            return "https://www.youtube.com/";
        }

        string Title
        {
            get
            {
                Uri u;
                if (Uri.TryCreate(Spec, UriKind.Absolute, out u)) { string h = u.Host; return h.StartsWith("www.") ? h.Substring(4) : h; }
                return "Web sitesi";
            }
        }

        Border HeadButton(string glyph, string tip, Action act)
        {
            var b = Ui.Button(Ui.G(glyph, 11, see ? Colors.White : Ui.Ink2), 8, act);
            b.Width = 26; b.Height = 24; b.ToolTip = Lang.S(tip);
            DockPanel.SetDock(b, System.Windows.Controls.Dock.Right);
            return b;
        }

        public UIElement Build(int c, int r)
        {
            see = w.SeeThrough;
            var grid = new Grid { Margin = new Thickness(10, 0, 10, 10) };
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(HeadH) });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            var head = new DockPanel { LastChildFill = true };
            head.Children.Add(HeadButton("\uE72C", "Yeniden yükle", Reload));
            if (Yt)
            {
                head.Children.Add(HeadButton("\uE718", "Açık olan videoyu / listeyi bu widget'a kaydet", SaveCurrent));
                head.Children.Add(HeadButton("\uE80F", "Kayıtlı bağlantıya dön", Home));
                head.Children.Add(HeadButton("\uE72B", "Geri (listeye dön)", Back));
            }
            else
            {
                head.Children.Add(HeadButton("\uE70F", "Adresi değiştir", Ask));
                // Görünüm: telefon = mobil görünüm (varsayılan), ekran = masaüstü görünümü. Tıklayınca diğerine geçer.
                head.Children.Add(HeadButton(w.DesktopView ? "" : "",
                    w.DesktopView ? "Masaüstü görünümü · mobil görünüme geç" : "Mobil görünüm · masaüstü görünümüne geç", ToggleView));
                head.Children.Add(HeadButton("\uE72B", "Geri", Back));
            }

            var icon = Ui.G(Yt ? "\uE714" : "\uE774", 13, see ? Colors.White : (Yt ? Color.FromRgb(0xE5, 0x2D, 0x27) : Ui.Accent));
            icon.VerticalAlignment = VerticalAlignment.Center;
            head.Children.Add(icon);
            if (Yt)
            {
                // Arama çubuğu: tıklayınca yazı kutusu açılır (masaüstü kartı odak almaz; yazı açılır pencerede yazılır)
                var sp = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                sp.Children.Add(Ui.G("\uE721", 11, see ? Colors.White : Ui.Muted));
                hintText = L(lastQuery.Length > 0 ? lastQuery : "YouTube'da ara", 11.5, FontWeights.Normal, Ui.Muted);
                hintText.Margin = new Thickness(7, 0, 0, 0);
                hintText.TextTrimming = TextTrimming.CharacterEllipsis;
                sp.Children.Add(hintText);
                var bar = new Border
                {
                    CornerRadius = new CornerRadius(11), Height = 22, Margin = new Thickness(8, 0, 6, 0), Padding = new Thickness(9, 0, 9, 0),
                    Background = see ? Ui.B(Color.FromArgb(0x33, 0, 0, 0)) : Ui.B(Color.FromArgb(0x14, 0x1B, 0x1D, 0x4E)), Child = sp
                };
                var sb = Ui.Button(bar, 11, Search);
                sb.ToolTip = Lang.S("YouTube'da ara ya da bağlantı yapıştır");
                head.Children.Add(sb);
            }
            else
            {
                var title = L(Title, 12.5, FontWeights.SemiBold, Ui.Ink);
                title.Margin = new Thickness(7, 0, 0, 0);
                title.VerticalAlignment = VerticalAlignment.Center;
                title.TextTrimming = TextTrimming.CharacterEllipsis;
                head.Children.Add(title);
            }
            grid.Children.Add(head);

            // Tarayıcı penceresinin oturacağı alan (pencere gelene kadar durum yazısı görünür)
            area = new Border { CornerRadius = new CornerRadius(12), Background = Ui.B(Color.FromArgb(0x22, 0x1B, 0x1D, 0x4E)) };
            status = L(!Yt && string.IsNullOrEmpty(Spec) ? "Adres eklemek için ✎" : (Yt ? "YouTube açılıyor…" : "Tarayıcı açılıyor…"), 12, FontWeights.Normal, Ui.Muted);
            status.HorizontalAlignment = HorizontalAlignment.Center; status.VerticalAlignment = VerticalAlignment.Center;
            status.TextWrapping = TextWrapping.Wrap; status.TextAlignment = TextAlignment.Center; status.Margin = new Thickness(10);
            area.Child = status;
            area.SizeChanged += delegate { Sync(); };
            Grid.SetRow(area, 1);
            grid.Children.Add(area);
            root.Child = grid;
            if (Host != null && Host.Hwnd != IntPtr.Zero) status.Text = "";
            return root;
        }

        // Kartın içerik alanı (fiziksel piksel, ekran koordinatı)
        bool AreaRect(out int x, out int y, out int cw, out int ch)
        {
            x = y = cw = ch = 0;
            if (area == null || !area.IsLoaded || PresentationSource.FromVisual(area) == null) return false;
            var p = area.PointToScreen(new Point(0, 0));
            var q = area.PointToScreen(new Point(area.ActualWidth, area.ActualHeight));
            x = (int)Math.Round(p.X); y = (int)Math.Round(p.Y);
            cw = (int)Math.Round(q.X - p.X); ch = (int)Math.Round(q.Y - p.Y);
            return cw > 20 && ch > 20;
        }

        // Kayıtlı bağlantıyla pencereyi aç (kabuk açılışında ve widget eklenince)
        public void Start()
        {
            if (!Yt && string.IsNullOrEmpty(Spec)) return;
            int x, y, cw, ch;
            if (!AreaRect(out x, out y, out cw, out ch)) { w.Win.Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(Start)); return; }
            if (Host != null) Host.Close();
            if (status != null) status.Text = Lang.S(Yt ? "YouTube açılıyor…" : "Tarayıcı açılıyor…");
            Host = new BrowserHost(this, SavedUrl, Yt ? YouTubeScript : null, Mobile);
            Host.SetHidden(Hidden);
            Host.Start(x, y, cw, ch);
        }

        // Web sitesi widget'ı siteleri mobil görünümde açar (dar kartta daha okunaklı); YouTube'un kendi düzeni korunur
        bool Mobile { get { return !Yt && !w.DesktopView; } }

        void ToggleView()
        {
            w.DesktopView = !w.DesktopView;
            w.Saved();
            w.Build();
            if (Host != null && Host.Alive && Host.SetMobile(Mobile)) return;
            Start();
        }

        // Pencereyi yeniden açmadan aynı pencerede başka sayfaya git. Bu her zaman kullanıcının bilerek yaptığı bir açılış
        // (arama, bağlantı, kayıtlıya dön): video oynasın diye '#mmplay' eklenir. Açılıştaki Start() bunu eklemez → duraklar.
        void Go(string url)
        {
            if (Yt && url.Contains("/watch?") && !url.Contains("#")) url += "#mmplay";
            if (Host != null && Host.Alive && Host.Navigate(url)) return;
            if (Host != null) Host.Close();
            int x, y, cw, ch;
            if (!AreaRect(out x, out y, out cw, out ch)) return;
            Host = new BrowserHost(this, url, Yt ? YouTubeScript : null, Mobile);
            Host.SetHidden(Hidden);
            Host.Start(x, y, cw, ch);
        }

        public void Found(BrowserHost h) { if (h != Host) return; if (status != null) status.Text = ""; w.SendToBottom(); }
        // Tarayıcı penceresi öne geçti: kullanıcı widget'a tıkladıysa widget öne gelir; değilse (ör. açılışta tarayıcı
        // kendini öne aldıysa) masaüstü düzeyinde kalır
        public void Activated() { if (w.UserClickInside()) w.Raise(); else w.SendToBottom(); }
        public void Lost(BrowserHost h)
        {
            if (h != Host) return;
            if (status != null) status.Text = Lang.S("Tarayıcı penceresi kapandı. Yeniden açmak için ↻");
        }

        public void Sync()
        {
            int x, y, cw, ch;
            if (Host != null && AreaRect(out x, out y, out cw, out ch)) Host.Place(x, y, cw, ch);
        }

        public void Lower() { if (Host != null) Host.Lower(); }

        // Başka sanal masaüstüne geçilince tarayıcı penceresi de gizlenir (ses sürer, geri dönünce görünür)
        public bool Hidden;
        public void SetHidden(bool h) { Hidden = h; if (Host != null) Host.SetHidden(h); }

        public void Tick() { if (Host != null) Host.Tick(); Sync(); }

        public void Reload() { if (Host != null && Host.Alive && Host.Reload()) return; Start(); }
        public void Home() { Go(SavedUrl); }
        public void Back() { if (Host != null) Host.Back(); }

        public void Close() { if (Host != null) Host.Close(); Host = null; }

        // YouTube: yazılanı ara (kayıtlı bağlantı değişmez); bağlantı yapıştırılırsa o videoyu aç
        public void Search()
        {
            Prompt.Ask("YouTube'da ara", lastQuery, "Aramak istediğini yaz ya da bir YouTube bağlantısı yapıştır, Enter'a bas",
                delegate(string s)
                {
                    s = (s ?? "").Trim();
                    if (s.Length == 0) return "Bir şey yaz";
                    string link = ParseYouTube(s);
                    if (link != null) Go(YtUrl(link));
                    else { lastQuery = s; if (hintText != null) hintText.Text = s; Go(YtUrl("q=" + Uri.EscapeDataString(s))); }
                    return null;
                });
        }

        // Açık olan videoyu (oynatma listesindeyse liste bilgisiyle) ya da listeyi/aramayı bu widget'ın sabit bağlantısı yap
        public async void SaveCurrent()
        {
            if (Host == null || !Host.Alive) return;
            string spec = await Host.CurrentYouTube();
            if (spec == null) { Flash("Kaydedilecek bir video bulunamadı"); return; }
            w.Extra = spec; w.Saved();
            Flash(spec.StartsWith("v=") ? "Video bu widget'a kaydedildi ✓" : spec.StartsWith("list=") ? "Çalma listesi kaydedildi ✓" : "Arama kaydedildi ✓");
        }

        void Flash(string text)
        {
            if (hintText == null) return;
            string old = lastQuery.Length > 0 ? lastQuery : "YouTube'da ara";
            hintText.Text = Lang.S(text);
            var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2.2) };
            t.Tick += delegate { t.Stop(); if (hintText != null) hintText.Text = old; };
            t.Start();
        }

        // Bağlantıyı bu widget'a kaydet ve aç
        public void Ask()
        {
            string shown = Yt ? (Spec.StartsWith("v=") || Spec.StartsWith("list=") ? SavedUrl : "") : Spec;
            Prompt.Ask(Yt ? "YouTube bağlantısını kaydet" : "Web sitesi adresi", shown,
                Yt ? "Video, shorts ya da oynatma listesi bağlantısını yapıştır. Bu widget hep onu açar." : "Örn. haberler.com ya da https://…",
                delegate(string s)
                {
                    string v = Yt ? ParseYouTube(s) : NormalizeUrl(s);
                    if (v == null) return Yt ? "Bu bir YouTube bağlantısı değil" : "Geçerli bir adres yaz";
                    w.Extra = v; w.Saved(); w.Build(); Go(SavedUrl);
                    return null;
                });
        }

        // Bağlantıdan video / liste kimliği çıkar ("v=ID", "v=ID&list=L", "list=L"); bağlantı değilse null
        public static string ParseYouTube(string s)
        {
            s = (s ?? "").Trim();
            if (Regex.IsMatch(s, "^[A-Za-z0-9_-]{11}$") && Regex.IsMatch(s, "[0-9_-]")) return "v=" + s;
            if (s.IndexOf("youtu", StringComparison.OrdinalIgnoreCase) < 0 || s.Contains(" ")) return null;
            string v = null, list = null;
            var m = Regex.Match(s, @"(?:youtu\.be/|/shorts/|/embed/|/live/|[?&]v=)([A-Za-z0-9_-]{11})");
            if (m.Success) v = m.Groups[1].Value;
            var l = Regex.Match(s, @"[?&]list=([A-Za-z0-9_-]+)");
            if (l.Success) list = l.Groups[1].Value;
            if (v == null && list == null) return null;
            return v != null ? "v=" + v + (list != null ? "&list=" + list : "") : "list=" + list;
        }

        static string NormalizeUrl(string s)
        {
            s = (s ?? "").Trim();
            if (s.Length == 0 || s.Contains(" ")) return null;
            if (!s.StartsWith("http://", StringComparison.OrdinalIgnoreCase) && !s.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) s = "https://" + s;
            Uri u;
            if (!Uri.TryCreate(s, UriKind.Absolute, out u) || (u.Scheme != "http" && u.Scheme != "https") || !u.Host.Contains(".") && u.Host != "localhost") return null;
            return u.AbsoluteUri;
        }

        // YouTube sayfalarına eklenen stil/betik: video sayfasında yalnızca oynatıcı (tüm alanı kaplar), liste sayfalarında
        // (arama, çalma listesi, ana sayfa) üst çubuk ve kenar menüsü gizli; yeni pencere açan bağlantılar widget içinde kalır.
        const string YouTubeScript = @"(function(){
 if (location.hostname.indexOf('youtube.com') < 0) return;
 var css = 'html[data-mm] #masthead-container, html[data-mm] ytd-masthead, html[data-mm] tp-yt-app-drawer, html[data-mm] #guide, html[data-mm] ytd-mini-guide-renderer, html[data-mm] #chips-wrapper { display:none !important; }' +
  'html[data-mm] ytd-app { --ytd-masthead-height:0px !important; }' +
  'html[data-mm] #page-manager.ytd-app { margin-top:0 !important; margin-left:0 !important; }' +
  'html[data-mm] ytd-app[guide-persistent-and-visible] ytd-page-manager.ytd-app { margin-left:0 !important; }' +
  'html[data-mm=watch], html[data-mm=watch] body { overflow:hidden !important; background:#000 !important; }' +
  'html[data-mm=watch] #movie_player { position:fixed !important; left:0 !important; top:0 !important; width:100vw !important; height:100vh !important; z-index:2147483646 !important; background:#000 !important; }' +
  'html[data-mm=watch] #movie_player .html5-video-container { position:absolute !important; left:0 !important; top:0 !important; width:100% !important; height:100% !important; }' +
  'html[data-mm=watch] #movie_player video { position:absolute !important; width:100% !important; height:100% !important; left:0 !important; top:0 !important; object-fit:contain !important; }' +
  'html[data-mm=watch] #movie_player .ytp-chrome-bottom { width:calc(100% - 24px) !important; left:12px !important; }' +
  'html[data-mm=watch] #secondary, html[data-mm=watch] #below, html[data-mm=watch] #comments, html[data-mm=watch] ytd-popup-container { display:none !important; }';
 function root(fn){ if (document.documentElement) return fn(); var mo = new MutationObserver(function(){ if (document.documentElement){ mo.disconnect(); fn(); } }); mo.observe(document, {childList:true}); }
 function addCss(){ if (document.getElementById('mm-css')) return; var s = document.createElement('style'); s.id = 'mm-css'; s.textContent = css; (document.head || document.documentElement).appendChild(s); }
 function nudge(){ [150, 600, 1500].forEach(function(t){ setTimeout(function(){ window.dispatchEvent(new Event('resize')); }, t); }); }
 function mode(){
  var p = location.pathname;
  if (p.indexOf('/shorts/') === 0) { var id = p.split('/')[2]; if (id) { location.replace('/watch?v=' + id); return; } }
  var m = p === '/watch' ? 'watch' : 'list';
  if (document.documentElement.getAttribute('data-mm') !== m) { document.documentElement.setAttribute('data-mm', m); nudge(); }
 }
 root(function(){ addCss(); mode(); });
 document.addEventListener('DOMContentLoaded', function(){ addCss(); mode(); });
 window.addEventListener('yt-navigate-start', function(){ setTimeout(mode, 0); });
 window.addEventListener('yt-navigate-finish', function(){ addCss(); mode(); nudge(); });
 window.addEventListener('popstate', function(){ setTimeout(mode, 0); });
 window.open = function(u){ if (u) location.assign(u); return null; };
 // Kendiliğinden oynatma yok: widget açılırken (oturum açılışı / kabuk başlangıcı) kayıtlı video, kullanıcı sayfaya
 // dokunana kadar duraklatılır. Kullanıcı videoya tıklarsa ya da kabuk '#mmplay' ile bilerek açtıysa oynar.
 var allowAuto = location.hash.indexOf('mmplay') >= 0;
 // Asıl engel tarayıcının otomatik oynatma kuralı (kullanıcı dokunmadan sesli oynatma yok): YouTube videoyu kapak
 // resmi ve oynat düğmesiyle bekletir. Bu yalnızca yedek: video yine de gerçekten oynamaya başlarsa (ör. sessiz
 // otomatik oynatma) YouTube'un kendi komutuyla duraklat. 'play' anında araya girmek oynatıcıyı gri/takılı bırakıyordu.
 function guard(e){
  if (allowAuto || (navigator.userActivation && navigator.userActivation.hasBeenActive)) return;
  var p = document.getElementById('movie_player');
  if (p && typeof p.pauseVideo === 'function') { try { p.pauseVideo(); return; } catch (x) {} }
  var v = e.target; if (v && v.pause) { try { v.pause(); } catch (x) {} }
 }
 document.addEventListener('playing', guard, true);
 document.addEventListener('click', function(e){ var a = e.target && e.target.closest ? e.target.closest('a[target=_blank]') : null; if (a && a.href && a.href.indexOf('youtube.com') >= 0) { e.preventDefault(); e.stopPropagation(); location.assign(a.href); } }, true);
})();";
    }

    // ------------------------------------------------------------------ Kısa metin sorma (etkin açılır pencere)
    public static class Prompt
    {
        // ok: hata metni döndürürse pencere açık kalır ve metni gösterir; null döndürürse kapanır
        public static void Ask(string title, string initial, string hint, Func<string, string> ok)
        {
            var m = new PopMenu();
            var t = Ui.T(title, 12.5, FontWeights.SemiBold, Ui.Ink);
            t.Margin = new Thickness(10, 8, 10, 4);
            var box = new TextBox
            {
                Text = initial ?? "", Width = 300, Margin = new Thickness(10, 2, 10, 4),
                FontFamily = Ui.Text, FontSize = 12.5, Foreground = Ui.B(Ui.Ink),
                Background = Ui.White(0xFF), BorderBrush = Ui.B(Color.FromArgb(0x30, 0x1B, 0x1D, 0x4E)), BorderThickness = new Thickness(1), Padding = new Thickness(6, 5, 6, 5)
            };
            var h = Ui.T(hint, 10.5, FontWeights.Normal, Ui.Muted);
            h.Margin = new Thickness(10, 0, 10, 8); h.TextWrapping = TextWrapping.Wrap; h.MaxWidth = 300;
            box.PreviewKeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.Key == Key.Enter)
                {
                    e.Handled = true;
                    string err = ok(box.Text);
                    if (err == null) m.CloseMenu();
                    else { h.Text = Lang.S(err); h.Foreground = Ui.B(Color.FromRgb(0xC2, 0x35, 0x3A)); }
                }
                else if (e.Key == Key.Escape) { e.Handled = true; m.CloseMenu(); }
            };
            m.Custom(t).Custom(box).Custom(h).ShowAtCursor(false);
            box.Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(delegate { box.Focus(); box.SelectAll(); }));
        }
    }

    // ------------------------------------------------------------------ Tarayıcı penceresi yöneticisi
    public class BrowserHost
    {
        readonly WebCard card;
        readonly string url, script, id;
        public IntPtr Hwnd;
        Cdp cdp;
        DateTime started = DateTime.MinValue;
        bool closed;
        int iL, iT, iR, iB;          // pencere kenarı ile web içeriği arasındaki paylar
        bool insets, full, lostReported, forceRgn;
        int lx, ly, lw, lh;          // son yerleşim (içerik alanı, fiziksel piksel)
        DispatcherTimer finder;

        static string exePath, exeName;
        static readonly Dictionary<IntPtr, BrowserHost> all = new Dictionary<IntPtr, BrowserHost>();
        static Task stale;

        [DllImport("gdi32.dll")] static extern IntPtr CreateRoundRectRgn(int l, int t, int r, int b, int w, int h);
        [DllImport("user32.dll")] static extern int SetWindowRgn(IntPtr h, IntPtr rgn, bool redraw);
        [DllImport("user32.dll")] static extern int GetWindowRgnBox(IntPtr h, out RECT r);
        [DllImport("user32.dll")] static extern bool EnumChildWindows(IntPtr p, N.EnumProc cb, IntPtr l);
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int a, ref int v, int s);
        const uint SWP_ASYNC = 0x4000;

        public static string Profile { get { return Path.Combine(App.DataDir, "web", "ortak"); } }

        // Bu pencere bir web/YouTube widget'ına mı ait? (üst bar etkin uygulama sayarken yok sayar)
        public static bool IsWidget(IntPtr h) { return h != IntPtr.Zero && all.ContainsKey(h); }

        public BrowserHost(WebCard card, string url, string script, bool mobile)
        {
            this.card = card; this.url = url; this.script = script; this.mobile = mobile;
            id = Guid.NewGuid().ToString("N").Substring(0, 10);
        }

        // ---------------- mobil görünüm ----------------
        // Siteler, tarayıcı kendini Android telefon olarak tanıttığında mobil sayfalarını (büyük yazı, tek sütun) gönderiyor.
        // Bu yalnızca bu widget'ın sekmesine uygulanır (denetim kanalı üzerinden); tarayıcının kendisi ve diğer
        // widget'lar etkilenmez.
        bool mobile;
        static string mobileUa;
        static object brands;

        async Task ApplyMobile()
        {
            if (cdp == null || !cdp.Open) return;
            try
            {
                if (mobileUa == null)
                {
                    // Tarayıcının gerçek sürümü: mobil kimlik aynı Chrome sürümünü söylesin
                    const string expr = "JSON.stringify({ua:navigator.userAgent,b:(navigator.userAgentData&&navigator.userAgentData.brands)||[]})";
                    var res = await cdp.Send("Runtime.evaluate", new Dictionary<string, object> { { "expression", expr }, { "returnByValue", true } });
                    var result = res != null && res.ContainsKey("result") ? res["result"] as Dictionary<string, object> : null;
                    var inner = result != null && result.ContainsKey("result") ? result["result"] as Dictionary<string, object> : null;
                    string json = inner != null && inner.ContainsKey("value") ? inner["value"] as string : null;
                    var d = json != null ? new JavaScriptSerializer().DeserializeObject(json) as Dictionary<string, object> : null;
                    string ua = d != null && d.ContainsKey("ua") ? d["ua"] as string : "";
                    var m = Regex.Match(ua ?? "", @"Chrome/(\d+)");
                    mobileUa = "Mozilla/5.0 (Linux; Android 10; K) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/" +
                               (m.Success ? m.Groups[1].Value : "130") + ".0.0.0 Mobile Safari/537.36";
                    brands = d != null && d.ContainsKey("b") ? d["b"] : new object[0];
                }
                var meta = new Dictionary<string, object>
                {
                    { "brands", brands ?? new object[0] }, { "platform", "Android" }, { "platformVersion", "10.0.0" },
                    { "architecture", "" }, { "model", "K" }, { "mobile", true }
                };
                await cdp.Send("Emulation.setUserAgentOverride", new Dictionary<string, object>
                    { { "userAgent", mobileUa }, { "platform", "Linux armv8l" }, { "userAgentMetadata", meta } });
            }
            catch (Exception e) { App.Log("Mobil gorunum ayarlanamadi: " + e.Message); }
        }

        // Görünümü değiştir ve sayfayı yeniden yükle; denetim kanalı yoksa false (widget pencereyi yeniden açar)
        public bool SetMobile(bool on)
        {
            mobile = on;
            if (cdp == null || !cdp.Open) return false;
            SwitchView(on);
            return true;
        }

        async void SwitchView(bool on)
        {
            if (on) await ApplyMobile();
            else await cdp.Send("Emulation.setUserAgentOverride", new Dictionary<string, object> { { "userAgent", "" } });   // boş = geri al
            if (cdp != null && cdp.Open) await cdp.Send("Page.reload", new Dictionary<string, object> { { "ignoreCache", true } });
        }

        public bool Alive { get { return Hwnd != IntPtr.Zero && N.IsWindow(Hwnd); } }

        // Başka sanal masaüstündeyken gizli (pencere yaşar, video/ses sürer)
        bool hidden;
        public void SetHidden(bool h)
        {
            hidden = h;
            if (!Alive) return;
            N.ShowWindow(Hwnd, h ? 0 : 8);   // SW_HIDE / SW_SHOWNA
            if (!h) { forceRgn = true; Place(lx, ly, lw, lh); }
        }

        // Varsayılan tarayıcı Chromium tabanlıysa o, değilse Edge
        public static string BrowserExe()
        {
            try
            {
                string progId = null;
                using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\Shell\Associations\UrlAssociations\https\UserChoice"))
                    if (k != null) progId = k.GetValue("ProgId") as string;
                if (!string.IsNullOrEmpty(progId))
                    using (var k = Microsoft.Win32.Registry.ClassesRoot.OpenSubKey(progId + @"\shell\open\command"))
                    {
                        string cmd = k != null ? k.GetValue("") as string : null;
                        if (!string.IsNullOrEmpty(cmd))
                        {
                            string exe = cmd.StartsWith("\"") ? cmd.Substring(1, cmd.IndexOf('"', 1) - 1) : cmd.Split(' ')[0];
                            string n = Path.GetFileNameWithoutExtension(exe).ToLowerInvariant();
                            if (File.Exists(exe) && new[] { "chrome", "msedge", "brave", "vivaldi", "opera", "chromium", "yandex", "thorium" }.Contains(n)) return exe;
                        }
                    }
            }
            catch { }
            foreach (var p in new[] { @"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe", @"C:\Program Files\Microsoft\Edge\Application\msedge.exe" })
                if (File.Exists(p)) return p;
            return null;
        }

        public async void Start(int x, int y, int cw, int ch)
        {
            lx = x; ly = y; lw = cw; lh = ch;
            if (exePath == null) { exePath = BrowserExe(); exeName = exePath != null ? Path.GetFileNameWithoutExtension(exePath) : null; }
            if (exePath == null) { App.Log("Web widget: uygun tarayici bulunamadi"); card.Lost(this); return; }
            LocalWeb.Start();
            if (stale == null) stale = Task.Run(new Action(CloseStale));   // önceki oturumdan kalan tarayıcı varsa düzgünce kapat (bir kez)
            try { await stale; } catch { }
            if (closed) return;
            string start = "http://127.0.0.1:" + LocalWeb.Port + "/mm?id=" + id + "&u=" + Uri.EscapeDataString(url);
            string args = "--app=\"" + start + "\" --user-data-dir=\"" + Profile + "\" --no-first-run --no-default-browser-check" +
                          // Kapalı pencere takibi kapalı: widget başka pencerelerin altındayken de görüntü çizilmeye devam eder,
                          // öne getirilince video hemen görünür (yoksa ses gelir ama tıklanana kadar görüntü siyah kalıyordu)
                          " --disable-session-crashed-bubble --disable-features=Translate,CalculateNativeWinOcclusion" +
                          " --disable-backgrounding-occluded-windows --disable-direct-composition" +
                          " --remote-debugging-port=0 --autoplay-policy=document-user-activation-required" +
                          " --window-position=" + lx + "," + ly + " --window-size=" + lw + "," + (lh + 40);
            try
            {
                Process.Start(new ProcessStartInfo(exePath, args) { UseShellExecute = false });
                started = DateTime.Now;
                App.Log("Web widget baslatildi: " + exeName + " " + url);
            }
            catch (Exception e) { App.Log("Web widget acilamadi: " + e.Message); card.Lost(this); return; }
            // Pencereyi hızlıca bul: başlığı "mm-<kimlik>" olan tarayıcı penceresi
            finder = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(200) };
            finder.Tick += delegate { Tick(); };
            finder.Start();
        }

        // Kabuk kapanmadan (çökme/yeniden derleme) geride kalan ortak profil tarayıcısını düzgünce kapat:
        // pencerelerine "kapat" gönder (çerezler/oturum diske yazılsın), kapanmazsa sonlandır.
        static void CloseStale()
        {
            try
            {
                var mains = new List<int>();
                using (var q = new System.Management.ManagementObjectSearcher("SELECT ProcessId, CommandLine FROM Win32_Process WHERE Name = '" + exeName + ".exe'"))
                    foreach (System.Management.ManagementObject o in q.Get())
                    {
                        string cl = o["CommandLine"] as string;
                        if (cl == null || cl.IndexOf(Profile, StringComparison.OrdinalIgnoreCase) < 0 || cl.Contains("--type=")) continue;
                        mains.Add(Convert.ToInt32(o["ProcessId"]));
                    }
                foreach (int pid in mains)
                {
                    foreach (var h in BrowserWindows((uint)pid, null)) N.PostMessage(h, 0x0010, IntPtr.Zero, IntPtr.Zero);
                    try { var p = Process.GetProcessById(pid); if (!p.WaitForExit(6000)) p.Kill(); } catch { }
                }
                try { File.Delete(Path.Combine(Profile, "DevToolsActivePort")); } catch { }
            }
            catch { }
        }

        static List<IntPtr> BrowserWindows(uint pid, string title)
        {
            var list = new List<IntPtr>();
            N.EnumProc cb = delegate(IntPtr h, IntPtr l)
            {
                if (!N.IsWindowVisible(h) || N.ClassOf(h) != "Chrome_WidgetWin_1") return true;
                if (pid != 0 && N.PidOf(h) != pid) return true;
                if (title != null && N.TitleOf(h) != title) return true;
                list.Add(h);
                return true;
            };
            N.EnumWindows(cb, IntPtr.Zero);
            GC.KeepAlive(cb);
            return list;
        }

        public void Tick()
        {
            if (closed) return;
            if (Hwnd == IntPtr.Zero)
            {
                if (started == DateTime.MinValue) return;
                if ((DateTime.Now - started).TotalSeconds > 30)
                {
                    started = DateTime.MinValue; StopFinder();
                    App.Log("Web widget penceresi bulunamadi: " + url);
                    card.Lost(this);
                    return;
                }
                var found = BrowserWindows(0, "mm-" + id).FirstOrDefault();
                if (found == IntPtr.Zero) return;
                StopFinder();
                Hwnd = found;
                all[Hwnd] = this;
                Hook();
                HookSize(N.PidOf(Hwnd));
                Style();
                // Windows çerçevesini/kenar çizgisini kapat (bölge kesiminden ÖNCE: sonra yapılırsa tarayıcı bölgeyi sıfırlıyor)
                int v = 1; DwmSetWindowAttribute(Hwnd, 2, ref v, 4);                          // DWMWA_NCRENDERING_POLICY = DISABLED
                v = unchecked((int)0xFFFFFFFE); DwmSetWindowAttribute(Hwnd, 34, ref v, 4);   // DWMWA_BORDER_COLOR = yok
                insets = false;
                App.Log("Web widget penceresi bulundu");
                MeasureInsets();
                if (hidden) N.ShowWindow(Hwnd, 0);
                card.Found(this);
                Attach();
            }
            if (!N.IsWindow(Hwnd))
            {
                all.Remove(Hwnd); Hwnd = IntPtr.Zero; started = DateTime.MinValue;
                if (cdp != null) { cdp.Dispose(); cdp = null; }
                if (!lostReported) { lostReported = true; card.Lost(this); }
                return;
            }
            Style();
            if (hidden) { if (N.IsWindowVisible(Hwnd)) N.ShowWindow(Hwnd, 0); return; }
            if (N.IsIconic(Hwnd)) N.ShowWindow(Hwnd, 4);   // "Masaüstünü göster" küçülttüyse geri getir (etkinleştirmeden)
            MeasureInsets();   // bilgi çubuğu kapanınca/açılınca içerik kayar: her seferinde yeniden ölç
        }

        void StopFinder() { if (finder != null) { finder.Stop(); finder = null; } }

        // ---------------- tarayıcı denetim kanalı (DevTools, yalnızca 127.0.0.1) ----------------
        static int DevToolsPort()
        {
            try
            {
                string f = Path.Combine(Profile, "DevToolsActivePort");
                if (!File.Exists(f)) return 0;
                int p; return int.TryParse(File.ReadAllLines(f).FirstOrDefault(), out p) ? p : 0;
            }
            catch { return 0; }
        }

        static string HttpGet(string u)
        {
            using (var wc = new WebClient()) { wc.Proxy = null; wc.Encoding = Encoding.UTF8; return wc.DownloadString(u); }
        }

        async void Attach()
        {
            var js = new JavaScriptSerializer { MaxJsonLength = 8 * 1024 * 1024 };
            for (int i = 0; i < 40 && cdp == null && !closed; i++)
            {
                int port = DevToolsPort();
                if (port > 0)
                {
                    try
                    {
                        string list = await Task.Run(() => HttpGet("http://127.0.0.1:" + port + "/json/list"));
                        var arr = js.DeserializeObject(list) as object[];
                        string ws = null;
                        if (arr != null)
                            foreach (var o in arr)
                            {
                                var t = o as Dictionary<string, object>;
                                if (t == null) continue;
                                string type = t.ContainsKey("type") ? t["type"] as string : "", tu = t.ContainsKey("url") ? t["url"] as string : "";
                                if (type == "page" && tu != null && tu.Contains("/mm?id=" + id) && t.ContainsKey("webSocketDebuggerUrl")) { ws = t["webSocketDebuggerUrl"] as string; break; }
                            }
                        if (ws != null)
                        {
                            var c = new Cdp();
                            if (await c.Connect(ws)) cdp = c;
                        }
                    }
                    catch { }
                }
                if (cdp == null) await Task.Delay(300);
            }
            if (cdp == null) { App.Log("Web widget: tarayici denetimi kurulamadi, sayfa kendisi yonlenecek"); return; }
            if (closed) { cdp.Dispose(); cdp = null; return; }
            // Brave'de sayfa başı betiği yalnızca Page alanı etkinken çalışıyor
            await cdp.Send("Page.enable", new Dictionary<string, object>());
            if (script != null) await cdp.Send("Page.addScriptToEvaluateOnNewDocument", new Dictionary<string, object> { { "source", script } });
            if (mobile) await ApplyMobile();   // sayfaya gitmeden önce: site ilk istekte mobil sayfasını göndersin
            await cdp.Send("Page.navigate", new Dictionary<string, object> { { "url", url } });
            App.Log("Web widget sayfaya yonlendi: " + url);
            if (url.Contains("#mmplay")) PlayKick();
        }

        public bool Navigate(string u)
        {
            if (cdp == null || !cdp.Open) return false;
            cdp.Send("Page.navigate", new Dictionary<string, object> { { "url", u } });
            if (u.Contains("#mmplay")) PlayKick();
            return true;
        }

        // Kullanıcının bilerek açtığı video: sayfa yüklenince "kullanıcı tıkladı" bilgisiyle oynatmayı başlat
        // (otomatik oynatma kuralı kullanıcı dokunuşu istiyor; userGesture bunu sağlar)
        async void PlayKick()
        {
            const string expr = "(function(){var p=document.getElementById('movie_player'); if(p&&p.playVideo&&p.getPlayerState){var s=p.getPlayerState(); if(s!==1&&s!==3) p.playVideo();} return 1;})()";
            foreach (int wait in new[] { 1800, 2200 })
            {
                await Task.Delay(wait);
                if (cdp == null || !cdp.Open || closed) return;
                try { await cdp.Send("Runtime.evaluate", new Dictionary<string, object> { { "expression", expr }, { "userGesture", true } }); } catch { }
            }
        }

        public bool Reload()
        {
            if (cdp == null || !cdp.Open) return false;
            cdp.Send("Page.reload", new Dictionary<string, object>());
            return true;
        }

        // Bir önceki sayfaya (ör. videodan arama sonuçlarına / çalma listesine) dön; başlangıç sayfasına asla dönme
        public async void Back()
        {
            if (cdp == null || !cdp.Open) return;
            try
            {
                var res = await cdp.Send("Page.getNavigationHistory", new Dictionary<string, object>());
                var r = res != null && res.ContainsKey("result") ? res["result"] as Dictionary<string, object> : null;
                if (r == null || !r.ContainsKey("entries")) return;
                int idx = Convert.ToInt32(r["currentIndex"]);
                var entries = r["entries"] as object[];
                if (entries == null || idx < 1 || idx >= entries.Length) return;
                var prev = entries[idx - 1] as Dictionary<string, object>;
                string pu = prev != null && prev.ContainsKey("url") ? prev["url"] as string : "";
                if (prev == null || pu.Contains("/mm?id=")) return;
                await cdp.Send("Page.navigateToHistoryEntry", new Dictionary<string, object> { { "entryId", prev["id"] } });
            }
            catch { }
        }

        // Açık YouTube sayfasından kaydedilecek bağlantı: oynayan video (+liste), çalma listesi ya da arama
        public async Task<string> CurrentYouTube()
        {
            if (cdp == null || !cdp.Open) return null;
            const string expr = @"(function(){ var u = new URL(location.href), r = {};
 if (u.pathname === '/watch') { var p = document.getElementById('movie_player'); var d = p && p.getVideoData ? p.getVideoData() : null;
   r.v = (d && d.video_id) || u.searchParams.get('v'); r.list = u.searchParams.get('list'); }
 else if (u.pathname === '/playlist') r.list = u.searchParams.get('list');
 else if (u.pathname === '/results') r.q = u.searchParams.get('search_query');
 return JSON.stringify(r); })()";
            try
            {
                var res = await cdp.Send("Runtime.evaluate", new Dictionary<string, object> { { "expression", expr }, { "returnByValue", true } });
                var result = res != null && res.ContainsKey("result") ? res["result"] as Dictionary<string, object> : null;
                var inner = result != null && result.ContainsKey("result") ? result["result"] as Dictionary<string, object> : null;
                string json = inner != null && inner.ContainsKey("value") ? inner["value"] as string : null;
                if (json == null) return null;
                var d = new JavaScriptSerializer().DeserializeObject(json) as Dictionary<string, object>;
                Func<string, string> g = k => d != null && d.ContainsKey(k) ? d[k] as string : null;
                string v = g("v"), list = g("list"), q = g("q");
                if (v != null && Regex.IsMatch(v, "^[A-Za-z0-9_-]{11}$")) return "v=" + v + (list != null && Regex.IsMatch(list, "^[A-Za-z0-9_-]+$") ? "&list=" + list : "");
                if (list != null && Regex.IsMatch(list, "^[A-Za-z0-9_-]+$")) return "list=" + list;
                if (!string.IsNullOrEmpty(q)) return "q=" + Uri.EscapeDataString(q);
            }
            catch { }
            return null;
        }

        // Görev listesinde ve üst barda görünmesin
        void Style()
        {
            long ex = N.GetWindowLongPtr(Hwnd, N.GWL_EXSTYLE).ToInt64();
            long want = (ex | N.WS_EX_TOOLWINDOW) & ~N.WS_EX_APPWINDOW;
            if (want != ex) N.SetWindowLongPtr(Hwnd, N.GWL_EXSTYLE, new IntPtr(want));
        }

        // Web içeriğinin (Chrome_RenderWidgetHostHWND) pencereye göre konumu: başlık çubuğu ve kenarlar bunun dışında kalır
        void MeasureInsets()
        {
            IntPtr content = IntPtr.Zero;
            N.EnumProc cb = delegate(IntPtr h, IntPtr l)
            {
                // DirectComposition kapalıyken bu pencere gizli kalır ama yine de içerik alanının yerini doğru gösterir
                if (N.ClassOf(h) == "Chrome_RenderWidgetHostHWND") { content = h; return false; }
                return true;
            };
            EnumChildWindows(Hwnd, cb, IntPtr.Zero);
            GC.KeepAlive(cb);
            RECT wr, cr;
            if (!N.GetWindowRect(Hwnd, out wr) || full) return;
            int nl, nt, nr, nb;
            if (content != IntPtr.Zero && N.GetWindowRect(content, out cr) && cr.Right - cr.Left > 50)
            {
                nl = cr.Left - wr.Left; nt = cr.Top - wr.Top; nr = wr.Right - cr.Right; nb = wr.Bottom - cr.Bottom;
            }
            else if (!insets && (DateTime.Now - started).TotalSeconds > 15)
            {
                RECT fr;
                if (N.DwmGetWindowAttribute(Hwnd, 9, out fr, 16) == 0) { nl = fr.Left - wr.Left; nr = wr.Right - fr.Right; nb = wr.Bottom - fr.Bottom; nt = fr.Top - wr.Top + 32; }
                else { nl = nr = nb = 8; nt = 40; }
            }
            else return;
            if (insets && nl == iL && nt == iT && nr == iR && nb == iB) return;
            iL = nl; iT = nt; iR = nr; iB = nb;
            insets = true;
            App.Log("Web widget paylari: " + iL + "," + iT + "," + iR + "," + iB);
            forceRgn = true;
            Place(lx, ly, lw, lh);
        }

        // Tarayıcı her boyut değişiminde kendi bölgesini koyuyor: anında bizimkini geri uygula
        public void CheckRegion() { if (Alive && insets && !full && !closed) Place(lx, ly, lw, lh); }

        public void Place(int x, int y, int cw, int ch)
        {
            if (cw > 0) { lx = x; ly = y; lw = cw; lh = ch; }
            if (!Alive || !insets || lw <= 0 || closed) return;
            RECT wr; N.GetWindowRect(Hwnd, out wr);
            // Tarayıcı kendi tam ekranına geçtiyse (videoda ⛶) ona dokunma; çıkınca yeniden yerleştir
            int sw = N.GetSystemMetrics(0), sh = N.GetSystemMetrics(1);
            bool nowFull = wr.Left <= 0 && wr.Top <= 0 && wr.Right >= sw && wr.Bottom >= sh;
            if (nowFull) { if (!full) { full = true; SetWindowRgn(Hwnd, IntPtr.Zero, true); } return; }
            bool wasFull = full; full = false;
            int tx = lx - iL, ty = ly - iT, tw = lw + iL + iR, th = lh + iT + iB;
            bool resized = wr.Right - wr.Left != tw || wr.Bottom - wr.Top != th;
            if (resized || wr.Left != tx || wr.Top != ty)
                N.SetWindowPos(Hwnd, IntPtr.Zero, tx, ty, tw, th, N.SWP_NOZORDER | N.SWP_NOACTIVATE | SWP_ASYNC);
            RECT box;
            int kind = GetWindowRgnBox(Hwnd, out box);   // ERROR=0 / NULLREGION=1: bölge yok
            bool ours = kind > 1 && box.Left == iL && box.Top == iT && Math.Abs(box.Right - box.Left - lw) <= 1 && Math.Abs(box.Bottom - box.Top - lh) <= 1;
            if (resized || wasFull || !ours || forceRgn)
            {
                forceRgn = false;
                SetWindowRgn(Hwnd, CreateRoundRectRgn(iL, iT, iL + lw + 1, iT + lh + 1, 22, 22), true);
            }
        }

        // Öne getir (tıklanınca) / geri bırak
        bool raised;
        public void Raise()
        {
            raised = true;
            if (Alive) N.SetWindowPos(Hwnd, N.HWND_TOPMOST, 0, 0, 0, 0, N.SWP_NOMOVE | N.SWP_NOSIZE | N.SWP_NOACTIVATE);
        }
        public void Unraise()
        {
            raised = false;
            if (Alive) N.SetWindowPos(Hwnd, new IntPtr(-2), 0, 0, 0, 0, N.SWP_NOMOVE | N.SWP_NOSIZE | N.SWP_NOACTIVATE);   // HWND_NOTOPMOST
        }

        // Kartın hemen üstünde, diğer tüm pencerelerin altında (eşzamanlı: ardından kart en alta iner)
        public void Lower()
        {
            if (!Alive || full || closed || hidden || raised) return;
            N.SetWindowPos(Hwnd, N.HWND_BOTTOM, 0, 0, 0, 0, N.SWP_NOMOVE | N.SWP_NOSIZE | N.SWP_NOACTIVATE);
        }

        // Yalnızca bu widget'ın penceresini kapat (ortak tarayıcı diğer widget'lar için çalışmaya devam eder;
        // son pencere kapanınca tarayıcı kendisi düzgünce çıkar ve oturumu diske yazar)
        public void Close()
        {
            closed = true;
            StopFinder();
            if (cdp != null) { cdp.Dispose(); cdp = null; }
            if (Hwnd != IntPtr.Zero) { all.Remove(Hwnd); if (N.IsWindow(Hwnd)) N.PostMessage(Hwnd, 0x0010, IntPtr.Zero, IntPtr.Zero); }
            Hwnd = IntPtr.Zero;
        }

        // Tıklanınca öne gelmesin: etkinleştiği anda yeniden masaüstü düzeyine indir (klavye odağı onda kalır)
        delegate void WinEventProc(IntPtr hook, uint ev, IntPtr hwnd, int idObject, int idChild, uint thread, uint time);
        [DllImport("user32.dll")] static extern IntPtr SetWinEventHook(uint min, uint max, IntPtr mod, WinEventProc proc, uint pid, uint tid, uint flags);
        static WinEventProc fgProc, sizeProc;
        static readonly HashSet<uint> sizeHooked = new HashSet<uint>();

        static void Hook()
        {
            if (fgProc != null) return;
            fgProc = delegate(IntPtr hook, uint ev, IntPtr hwnd, int idObject, int idChild, uint thread, uint time)
            {
                BrowserHost b;
                if (hwnd != IntPtr.Zero && all.TryGetValue(hwnd, out b) && b.card != null)
                    Application.Current.Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(delegate { b.card.Activated(); }));
            };
            SetWinEventHook(0x0003, 0x0003, IntPtr.Zero, fgProc, 0, 0, 0x0002);   // EVENT_SYSTEM_FOREGROUND
        }

        static void HookSize(uint pid)
        {
            if (pid == 0 || !sizeHooked.Add(pid)) return;
            if (sizeProc == null)
                sizeProc = delegate(IntPtr hook, uint ev, IntPtr hwnd, int idObject, int idChild, uint thread, uint time)
                {
                    BrowserHost b;
                    if (idObject == 0 && hwnd != IntPtr.Zero && all.TryGetValue(hwnd, out b))
                        Application.Current.Dispatcher.BeginInvoke(DispatcherPriority.Normal, new Action(b.CheckRegion));
                };
            SetWinEventHook(0x800B, 0x800B, IntPtr.Zero, sizeProc, pid, 0, 0x0000);   // EVENT_OBJECT_LOCATIONCHANGE (yalnızca bu tarayıcı süreci)
        }
    }

    // ------------------------------------------------------------------ Tarayıcı denetim kanalı istemcisi (WebSocket)
    public class Cdp : IDisposable
    {
        ClientWebSocket ws;
        int nextId;
        readonly Dictionary<int, TaskCompletionSource<Dictionary<string, object>>> pending = new Dictionary<int, TaskCompletionSource<Dictionary<string, object>>>();
        readonly JavaScriptSerializer json = new JavaScriptSerializer { MaxJsonLength = 16 * 1024 * 1024 };
        Task sendChain = Task.FromResult(0);

        public bool Open { get { return ws != null && ws.State == WebSocketState.Open; } }

        public async Task<bool> Connect(string url)
        {
            try
            {
                ws = new ClientWebSocket();
                await ws.ConnectAsync(new Uri(url), CancellationToken.None);
                Loop();
                return true;
            }
            catch { return false; }
        }

        async void Loop()
        {
            var buf = new byte[65536];
            var ms = new MemoryStream();
            try
            {
                while (ws != null && ws.State == WebSocketState.Open)
                {
                    var r = await ws.ReceiveAsync(new ArraySegment<byte>(buf), CancellationToken.None);
                    if (r.MessageType == WebSocketMessageType.Close) break;
                    ms.Write(buf, 0, r.Count);
                    if (!r.EndOfMessage) continue;
                    string msg = Encoding.UTF8.GetString(ms.ToArray());
                    ms.SetLength(0);
                    Handle(msg);
                }
            }
            catch { }
            foreach (var t in pending.Values) t.TrySetResult(null);
            pending.Clear();
        }

        void Handle(string msg)
        {
            Dictionary<string, object> d;
            try { d = json.DeserializeObject(msg) as Dictionary<string, object>; } catch { return; }
            if (d == null || !d.ContainsKey("id")) return;   // olaylar (method) yok sayılır
            int id = Convert.ToInt32(d["id"]);
            TaskCompletionSource<Dictionary<string, object>> t;
            if (pending.TryGetValue(id, out t)) { pending.Remove(id); t.TrySetResult(d); }
        }

        public Task<Dictionary<string, object>> Send(string method, Dictionary<string, object> prms)
        {
            var tcs = new TaskCompletionSource<Dictionary<string, object>>();
            if (!Open) { tcs.TrySetResult(null); return tcs.Task; }
            int id = ++nextId;
            pending[id] = tcs;
            var bytes = Encoding.UTF8.GetBytes(json.Serialize(new Dictionary<string, object> { { "id", id }, { "method", method }, { "params", prms ?? new Dictionary<string, object>() } }));
            var sock = ws;
            // WebSocket aynı anda tek gönderime izin verir: gönderimleri sıraya diz
            sendChain = sendChain.ContinueWith(_ => sock.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, CancellationToken.None)).Unwrap();
            sendChain.ContinueWith(t => { if (t.IsFaulted) tcs.TrySetResult(null); });
            return tcs.Task;
        }

        public void Dispose()
        {
            var s = ws; ws = null;
            if (s != null) { try { s.Abort(); s.Dispose(); } catch { } }
        }
    }

    // ------------------------------------------------------------------ Yerel başlangıç sayfası (127.0.0.1)
    // Her widget penceresi önce bunu açar: başlığı "mm-<kimlik>" olur (pencere eşlemesi için); denetim kanalı
    // kurulamazsa birkaç saniye sonra sayfa kendisi hedefe gider.
    public static class LocalWeb
    {
        static TcpListener listener;
        public static int Port;

        public static void Start()
        {
            if (listener != null) return;
            for (int p = 47811; p < 47831; p++)
            {
                try { listener = new TcpListener(IPAddress.Loopback, p); listener.Start(); Port = p; break; }
                catch { listener = null; }
            }
            if (listener == null) { App.Log("Yerel sayfa sunucusu baslatilamadi"); return; }
            var t = new Thread(Loop) { IsBackground = true, Name = "OCALocalPage" };
            t.Start();
        }

        static void Loop()
        {
            while (true)
            {
                TcpClient c;
                try { c = listener.AcceptTcpClient(); } catch { return; }
                ThreadPool.QueueUserWorkItem(delegate { Serve(c); });
            }
        }

        static void Serve(TcpClient c)
        {
            try
            {
                using (c)
                {
                    var st = c.GetStream();
                    st.ReadTimeout = 3000;
                    var buf = new byte[8192];
                    int n = st.Read(buf, 0, buf.Length);
                    string req = Encoding.ASCII.GetString(buf, 0, Math.Max(0, n));
                    var parts = req.Split('\n')[0].Split(' ');
                    string path = parts.Length > 1 ? parts[1] : "/";
                    string body; int code = 200;
                    var m = Regex.Match(path, "^/mm\\?id=([0-9a-f]{6,32})");
                    if (m.Success)
                        body = "<!doctype html><html><head><meta charset=\"utf-8\"><title>mm-" + m.Groups[1].Value + "</title>" +
                               "<style>html,body{margin:0;height:100%;background:#0f0f0f}</style></head><body><script>" +
                               "setTimeout(function(){var u=new URLSearchParams(location.search).get('u');if(u&&/^https?:\\/\\//.test(u))location.replace(u);},9000);" +
                               "</script></body></html>";
                    else { code = 404; body = "<!doctype html><title>404</title>"; }
                    var b = Encoding.UTF8.GetBytes(body);
                    var h = Encoding.ASCII.GetBytes("HTTP/1.1 " + code + (code == 200 ? " OK" : " Not Found") + "\r\nContent-Type: text/html; charset=utf-8\r\nContent-Length: " + b.Length +
                        "\r\nCache-Control: no-store\r\nConnection: close\r\n\r\n");
                    st.Write(h, 0, h.Length); st.Write(b, 0, b.Length); st.Flush();
                }
            }
            catch { }
        }
    }
}
