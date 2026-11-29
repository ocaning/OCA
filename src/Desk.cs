// OCA: sanal masaüstü kimlikleri (Windows kayıt defterinden). Widget'lar açıldıkları masaüstünde kalır:
// kabuk pencereleri (araç pencereleri) Windows'un sanal masaüstü yönetimine girmediği için hepsi her masaüstünde
// görünürdü; bu yüzden geçerli masaüstü izlenir ve başka masaüstünün widget'ları gizlenir.
using System;
using System.Collections.Generic;
using System.Text;
using Microsoft.Win32;

namespace OCA
{
    public static class VDesk
    {
        static void Read(out byte[] ids, out byte[] cur)
        {
            ids = null; cur = null;
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\VirtualDesktops"))
                    if (k != null) { ids = k.GetValue("VirtualDesktopIDs") as byte[]; cur = k.GetValue("CurrentVirtualDesktop") as byte[]; }
                if (cur == null)
                {
                    int sid = System.Diagnostics.Process.GetCurrentProcess().SessionId;
                    using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\SessionInfo\" + sid + @"\VirtualDesktops"))
                        if (k != null) cur = k.GetValue("CurrentVirtualDesktop") as byte[];
                }
            }
            catch { }
        }

        static string Hex(byte[] b, int off)
        {
            var sb = new StringBuilder(32);
            for (int i = 0; i < 16; i++) sb.Append(b[off + i].ToString("x2"));
            return sb.ToString();
        }

        // Geçerli masaüstünün kimliği ("" = sanal masaüstü bilgisi yok)
        public static string Current
        {
            get
            {
                byte[] ids, cur; Read(out ids, out cur);
                if (cur != null && cur.Length == 16) return Hex(cur, 0);
                var all = All();
                return all.Count > 0 ? all[0] : "";
            }
        }

        // Tüm masaüstleri, sırasıyla (1, 2, …)
        public static List<string> All()
        {
            byte[] ids, cur; Read(out ids, out cur);
            var list = new List<string>();
            if (ids != null) for (int i = 0; i + 16 <= ids.Length; i += 16) list.Add(Hex(ids, i));
            return list;
        }
    }
}
