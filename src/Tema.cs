// OCA: açılışta Mavi-mor pencere temasının yerinde olup olmadığını denetler.
// Windows oturum açarken eski görsel stile dönerse temayı yeniden uygular.
// Kullanıcı Ayarlar'dan bilerek başka bir tema seçtiyse (geçerli tema Mavi-mor değilse) hiçbir şey yapmaz.
using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;

namespace OCA
{
    public static class ThemeGuard
    {
        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        static extern int GetCurrentThemeName(StringBuilder file, int fileLen, StringBuilder color, int colorLen, StringBuilder size, int sizeLen);

        public static void Check()
        {
            try
            {
                var f = new StringBuilder(520); var c = new StringBuilder(260); var s = new StringBuilder(260);
                if (GetCurrentThemeName(f, f.Capacity, c, c.Capacity, s, s.Capacity) != 0) return;
                string style = f.ToString();
                if (Path.GetFileName(style).StartsWith("MaviMor", StringComparison.OrdinalIgnoreCase)) return;

                string current = "";
                using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes"))
                    if (k != null) current = (k.GetValue("CurrentTheme") as string) ?? "";
                if (Path.GetFileName(current).IndexOf("MaviMor", StringComparison.OrdinalIgnoreCase) < 0) return;

                string theme = Lights.ThemeFile;   // düğmeler solda mı sağda mı
                string tool = Path.Combine(App.DataDir, @"tema-araci\TemaUygula.exe");
                if (!File.Exists(theme) || !File.Exists(tool)) { App.Log("Tema denetimi: dosya eksik"); return; }

                App.Log("Tema denetimi: stil geri donmus (" + style + "), yeniden uygulaniyor");
                var psi = new ProcessStartInfo(tool, "uygula \"" + theme + "\"") { UseShellExecute = false, CreateNoWindow = true };
                Process.Start(psi);
            }
            catch (Exception e) { App.Log("Tema denetimi: " + e.Message); }
        }
    }
}
