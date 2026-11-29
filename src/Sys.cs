// OCA: Windows görev çubuğunu gizleme, Windows tuşu
using System;
using System.Runtime.InteropServices;
using System.Windows.Threading;

namespace OCA
{
    public static class Taskbar
    {
        static DateTime peekUntil = DateTime.MinValue;

        // Windows'un kendi görev çubuğu (bizim gizli tepsi penceremiz değil)
        static IntPtr Tray() { return TrayHost.ExplorerTray(); }

        // Düzenli çağrılır. Görev çubuğu artık GİZLENMEZ: gizlenmiş görev çubuğunu Windows her büyütme / küçültme /
        // tam ekran geçişinde kendisi yeniden gösterip çalışma alanını yeniden hesaplıyordu ("anlık uyanma" ve pencerenin
        // kısa süreli boyut değişimi buydu). Bunun yerine Windows'un kendi otomatik gizleme konumunda, boş pencere
        // bölgesiyle (hiçbir pikseli çizilmez, tıklanmaz) sürekli "görünür" bırakılır; böylece Windows'un onu yeniden
        // göstermesi için hiçbir sebep kalmaz.
        static int enforceCount;
        public static void Enforce()
        {
            if (DateTime.Now < unblankUntil) return;
            IntPtr t = Tray();
            Settle(t);
            IntPtr s = IntPtr.Zero;
            while ((s = N.FindWindowEx(IntPtr.Zero, s, "Shell_SecondaryTrayWnd", null)) != IntPtr.Zero) Settle(s);
            if (++enforceCount % 10 == 0) EnsureAutoHide();
        }

        static void Settle(IntPtr h)
        {
            if (h == IntPtr.Zero) return;
            Blank(h);
            RECT r;
            // Önceki sürüm gizlemişse bir kez normal (otomatik gizli) durumuna döndür; bölge boş olduğu için görünmez
            if (!N.IsWindowVisible(h) && GetWindowRgnBox(h, out r) == 1) N.ShowWindow(h, 8);   // SW_SHOWNA
        }

        // Görev çubuğunu tamamen görünmez yap: boş pencere bölgesi. Windows onu kısa süre gösterse bile
        // hiçbir pikseli çizilmez ve tıklanamaz (anlık belirip kaybolma tamamen biter). Kabuktan çıkınca kaldırılır.
        [DllImport("user32.dll")] static extern int SetWindowRgn(IntPtr h, IntPtr rgn, bool redraw);
        [DllImport("user32.dll")] static extern int GetWindowRgnBox(IntPtr h, out RECT r);
        [DllImport("gdi32.dll")] static extern IntPtr CreateRectRgn(int l, int t, int r, int b);
        static DateTime unblankUntil = DateTime.MinValue;
        static bool blankLogged;

        static void Blank(IntPtr h)
        {
            if (h == IntPtr.Zero) return;
            RECT r;
            if (GetWindowRgnBox(h, out r) == 1) return;   // NULLREGION: zaten boş
            SetWindowRgn(h, CreateRectRgn(0, 0, 0, 0), false);
            if (!blankLogged) { blankLogged = true; App.Log("Windows gorev cubugu tamamen gorunmez yapildi"); }
        }

        // Windows görev çubuğunu panel/pencere olaylarında kendisi yeniden gösteriyor. Saniyelik kontrolü beklemeden,
        // görünür olduğu anda (EVENT_OBJECT_SHOW) gizle: anlık gelip gitme ve pencerelerin kısa süreli boyut değişimi bitsin.
        delegate void WinEventProc(IntPtr hook, uint ev, IntPtr hwnd, int idObject, int idChild, uint thread, uint time);
        [DllImport("user32.dll")] static extern IntPtr SetWinEventHook(uint min, uint max, IntPtr mod, WinEventProc proc, uint pid, uint tid, uint flags);
        [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr h, int cmd);
        static WinEventProc showProc;
        static int flashes;

        public static void Watch()
        {
            if (showProc != null) return;
            showProc = OnShow;
            fgProc = OnForeground;
            SetWinEventHook(0x8002, 0x8002, IntPtr.Zero, showProc, 0, 0, 0x0002);   // EVENT_OBJECT_SHOW, süreç dışı, kendi sürecimiz hariç
            SetWinEventHook(0x0003, 0x0003, IntPtr.Zero, fgProc, 0, 0, 0x0002);     // EVENT_SYSTEM_FOREGROUND
        }

        // Gezgin yeniden başlarsa yeni görev çubuğu penceresine bölgeyi hemen uygula (gizleme yok)
        static void OnShow(IntPtr hook, uint ev, IntPtr hwnd, int idObject, int idChild, uint thread, uint time)
        {
            if (idObject != 0 || hwnd == IntPtr.Zero || DateTime.Now < unblankUntil) return;
            string cls = N.ClassOf(hwnd);
            if (cls == "tooltips_class32" || cls == "Xaml_WindowedPopupClass") { HidePopup(hwnd); return; }
            if (cls != "Shell_TrayWnd" && cls != "Shell_SecondaryTrayWnd") return;
            Blank(hwnd);
            if (cls == "Shell_TrayWnd") { TrayHost.KeepOnTop(); TrayHost.Suspect("gorundu"); }   // gösterilirken önümüze geçmiş olabilir
            flashes++;
            if (flashes <= 3) App.Log("Gorev cubugu gosterildi (gorunmez bolgeli)");
        }

        // Görünmez görev çubuğunun kendi araç ipuçları / açılır pencereleri ("Başlat" etiketi gibi): sahibi Windows görev
        // çubuğuysa çizilmesin. Pencere küçültülünce Windows odağı görev çubuğuna verip Başlat düğmesinin ipucunu sol altta
        // bir an gösteriyordu.
        static readonly System.Collections.Generic.HashSet<IntPtr> hiddenPopups = new System.Collections.Generic.HashSet<IntPtr>();
        static void HidePopup(IntPtr h)
        {
            IntPtr owner = N.GetAncestor(h, 3);   // GA_ROOTOWNER
            if (owner == IntPtr.Zero || owner == h || owner == TrayHost.Own) return;
            string oc = N.ClassOf(owner);
            if (oc != "Shell_TrayWnd" && oc != "Shell_SecondaryTrayWnd") return;
            SetWindowRgn(h, CreateRectRgn(0, 0, 0, 0), true);
            if (hiddenPopups.Add(h) && hiddenPopups.Count <= 3) App.Log("Gorev cubugu ipucu gizlendi: " + N.ClassOf(h));
        }

        static void ShowPopups()
        {
            foreach (var h in hiddenPopups) if (N.IsWindow(h)) SetWindowRgn(h, IntPtr.Zero, false);
            hiddenPopups.Clear();
        }

        // Görev çubuğu (görünmezken) odağı aldıysa odağı en üstteki uygulama penceresine, yoksa masaüstüne ver.
        // Gizli simgeler paneli açıkken (Win+B ile bilerek odaklanılır) dokunulmaz.
        static WinEventProc fgProc;
        static int fgMoves;
        static void OnForeground(IntPtr hook, uint ev, IntPtr hwnd, int idObject, int idChild, uint thread, uint time)
        {
            if (hwnd == IntPtr.Zero || DateTime.Now < unblankUntil || hwnd == TrayHost.Own) return;
            string cls = N.ClassOf(hwnd);
            if (cls != "Shell_TrayWnd" && cls != "Shell_SecondaryTrayWnd") return;
            // Odak alan pencere z sırasında en üste çıkar: bizim tepsi penceremizi hemen yeniden öne al
            if (cls == "Shell_TrayWnd") { TrayHost.KeepOnTop(); TrayHost.Suspect("odak"); }
            App.OnUi(delegate
            {
                if (DateTime.Now < unblankUntil || N.GetForegroundWindow() != hwnd) return;
                IntPtr target = IntPtr.Zero;
                foreach (var w in Wins.List()) if (!w.Minimized) { target = w.Hwnd; break; }
                if (target == IntPtr.Zero) target = N.FindWindowEx(IntPtr.Zero, IntPtr.Zero, "Progman", null);
                if (target == IntPtr.Zero) return;
                N.ForceForeground(target);
                if (++fgMoves <= 3) App.Log("Gorev cubugu odak aldi: odak " + N.ClassOf(target) + " penceresine verildi");
            });
        }

        public static void Restore()
        {
            ShowPopups();
            IntPtr t = Tray();
            if (t != IntPtr.Zero) { SetWindowRgn(t, IntPtr.Zero, true); N.ShowWindow(t, 8); }
            IntPtr s = IntPtr.Zero;
            while ((s = N.FindWindowEx(IntPtr.Zero, s, "Shell_SecondaryTrayWnd", null)) != IntPtr.Zero) { SetWindowRgn(s, IntPtr.Zero, true); N.ShowWindow(s, 8); }
        }

        // OCA'dan çıkınca: görev çubuğunun otomatik gizlemesini kapat (Windows'un varsayılan, sabit görev çubuğu)
        public static void SetAutoHide(bool on)
        {
            var abd = new APPBARDATA();
            abd.cbSize = Marshal.SizeOf(typeof(APPBARDATA));
            abd.hWnd = Tray();
            abd.lParam = new IntPtr(on ? 1 : 0);
            N.SHAppBarMessage(0xA, ref abd);   // ABM_SETSTATE
            App.Log("Gorev cubugu otomatik gizleme: " + (on ? "acik" : "kapali"));
        }

        // Görev çubuğu kendini gizlesin ki pencereler tüm ekranı kullansın
        public static void EnsureAutoHide()
        {
            var abd = new APPBARDATA();
            abd.cbSize = Marshal.SizeOf(typeof(APPBARDATA));
            abd.hWnd = Tray();
            long state = N.SHAppBarMessage(0x4, ref abd).ToInt64();
            if ((state & 1) == 0)
            {
                abd.lParam = new IntPtr(1);
                N.SHAppBarMessage(0xA, ref abd);
            }
        }

        // Gizli simgeler: Windows'un kendi taşma panelini kısa süre göster
        public static void PeekTray()
        {
            peekUntil = DateTime.Now.AddSeconds(6);
            unblankUntil = peekUntil;
            ShowPopups();   // gizli simgeler panelindeki ipuçları görünsün
            IntPtr t = Tray();
            if (t != IntPtr.Zero) { SetWindowRgn(t, IntPtr.Zero, true); N.ShowWindow(t, 8); }
            N.Keys(N.VK_LWIN, 0x42);                       // Win+B: bildirim alanına odaklan
            var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(350) };
            timer.Tick += delegate { timer.Stop(); N.Keys(N.VK_RETURN); };
            timer.Start();
        }
    }

    // Tek başına basılan Windows tuşu bizim Başlat menüsünü açar; Win+E gibi kısayollar etkilenmez
    public static class KeyHook
    {
        static IntPtr hook;
        static N.HookProc proc;
        static bool winDown, combo;
        public static Action OnWin;

        public static void Start()
        {
            proc = Callback;
            hook = N.SetWindowsHookEx(13, proc, N.GetModuleHandle(null), 0);
            if (hook == IntPtr.Zero) App.Log("Klavye kancasi kurulamadi");
        }

        public static void Stop()
        {
            if (hook != IntPtr.Zero) N.UnhookWindowsHookEx(hook);
            hook = IntPtr.Zero;
        }

        static IntPtr Callback(int code, IntPtr w, IntPtr l)
        {
            if (code >= 0)
            {
                var k = (KBDLLHOOKSTRUCT)Marshal.PtrToStructure(l, typeof(KBDLLHOOKSTRUCT));
                bool injected = (k.flags & 0x10) != 0;
                int msg = w.ToInt32();
                bool down = msg == 0x100 || msg == 0x104;
                bool up = msg == 0x101 || msg == 0x105;
                bool isWin = k.vkCode == 0x5B || k.vkCode == 0x5C;
                if (!injected)
                {
                    if (isWin && down)
                    {
                        if (!winDown) { winDown = true; combo = false; }
                    }
                    else if (isWin && up)
                    {
                        bool alone = winDown && !combo;
                        winDown = false;
                        if (alone && OnWin != null)
                        {
                            // Windows'un kendi Başlat'ı açılmasın: araya etkisiz bir tuş sok, Win'i sonra bırak
                            N.keybd_event(0xE8, 0, 0, UIntPtr.Zero);
                            N.keybd_event(0xE8, 0, 2, UIntPtr.Zero);
                            N.keybd_event((byte)k.vkCode, 0, 1 | 2, UIntPtr.Zero);
                            App.OnUi(OnWin);
                            return new IntPtr(1);
                        }
                    }
                    else if (winDown && down)
                    {
                        combo = true;
                        // Win+A (hızlı ayarlar) / Win+N (bildirimler): paneli sağ üste taşı
                        if (k.vkCode == 0x41 || k.vkCode == 0x4E) App.OnUi(Flyouts.Track);
                    }
                }
            }
            return N.CallNextHookEx(hook, code, w, l);
        }
    }
}
