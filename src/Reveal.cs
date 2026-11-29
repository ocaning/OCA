// OCA: kenarda gizlen / üzerine gelince aç davranışı
using System;
using System.Collections.Generic;
using System.Windows;

namespace OCA
{
    // Bir kabuk penceresini (ada parçası ya da dock) ekran kenarına göre gizleyip gösterir.
    // Kural: altında uygulama penceresi yoksa hep görünür; varsa gizlenir, kenara gelince o parça açılır.
    public class Reveal
    {
        public readonly ShellWindow Win;
        readonly bool atTop;
        public double HomeTop;          // görünürken pencerenin Top değeri
        public double Inset;            // pencere kenarı ile görünen panel arasındaki gölge payı
        public Func<bool> Hold;         // açık menü vb. varken gizlenmesin
        public bool Shown = true;
        public bool Enabled = true;
        public bool Pinned;             // "Hep önde kal": pencerelerin üstünde ada olarak hep görünür (gerçek tam ekran hariç)
        public bool Covered, Inside;    // son karede: üzerinde uygulama penceresi var mı / fare yakında mı
        DateTime lastInside = DateTime.Now;
        DateTime? edgeSince;
        double y;

        const double EdgeDwell = 0.20, FullDwell = 0.60, HideDelay = 0.55, XMargin = 14;

        public Reveal(ShellWindow w, bool atTop, double homeTop, double inset)
        {
            Win = w; this.atTop = atTop; HomeTop = homeTop; Inset = inset; y = homeTop;
        }

        double HiddenTop
        {
            get
            {
                // Gölge de görünmesin diye pencerenin tamamı ekran dışına
                double h = Win.ActualHeight;
                return atTop ? -h - 2 : SystemParameters.PrimaryScreenHeight + 2;
            }
        }

        public void Tick(POINT c, List<RECT> wins, bool fullscreen, bool popupOver)
        {
            if (!Win.IsVisible) return;
            double l = Win.Left + Inset, r = Win.Left + Win.ActualWidth - Inset;
            double panelTop = HomeTop + Inset, panelBottom = HomeTop + Win.ActualHeight - Inset;
            var now = DateTime.Now;
            // İmleç ve pencere sınırları fiziksel pikselde, adalar DIP'te: ölçekli ekranda (%125, %150) karşılaştırmadan
            // önce aynı birime çevir (yoksa "üzerinde pencere var mı / fare yakında mı" kararları kayıyordu)
            double s = Ui.Scale, cx = c.X / s, cy = c.Y / s;

            // Panelin görünür alanı (biraz pay ile) bir uygulama penceresiyle kesişiyor mu?
            bool covered = false;
            double aT = atTop ? 0 : panelTop - 4, aB = atTop ? panelBottom + 4 : SystemParameters.PrimaryScreenHeight;
            foreach (var w in wins)
                if (w.Left / s < r + 4 && l - 4 < w.Right / s && w.Top / s < aB && aT < w.Bottom / s) { covered = true; break; }

            bool inX = cx >= l - XMargin && cx <= r + XMargin;
            bool inside = inX && (atTop ? cy <= panelBottom + 6 : cy >= panelTop - 6);
            int sh = N.GetSystemMetrics(1);   // ekran kenarı fiziksel pikselde
            bool atEdge = inX && (atTop ? c.Y <= 1 : c.Y >= sh - 2);
            if (atEdge) { if (edgeSince == null) edgeSince = now; } else edgeSince = null;
            Covered = covered; Inside = inside;

            // Gerçek tam ekranda (oyun, video) da kenarda biraz daha uzun bekleyince açılır
            double dwell = fullscreen ? FullDwell : EdgeDwell;
            bool want;
            if (!Enabled) want = false;
            else if (Hold != null && Hold()) { want = true; lastInside = now; }
            else if (Pinned && !fullscreen) { want = true; lastInside = now; }
            else if (!covered && !fullscreen) want = true;
            else if (Shown && (inside || popupOver)) { lastInside = now; want = true; }
            else if (edgeSince != null && (now - edgeSince.Value).TotalSeconds >= dwell) { lastInside = now; want = true; }
            else if (Shown && (now - lastInside).TotalSeconds < HideDelay) want = true;
            else want = false;
            Shown = want;

            double target = want ? HomeTop : HiddenTop;
            if (Math.Abs(Win.Top - y) > 1.5) y = Win.Top;
            if (Math.Abs(target - y) >= 0.5)
            {
                y += (target - y) * 0.35;
                if (Math.Abs(target - y) < 0.8) y = target;
                Win.Top = Math.Round(y);
                Animating = true;
            }
            else Animating = false;
        }

        public bool Animating;

        // Dışarıdan zorla göster (ör. Başlat açılırken dock)
        public void ShowNow() { Shown = true; lastInside = DateTime.Now; }
    }
}
