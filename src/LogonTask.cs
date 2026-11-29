// OCA: oturum açılınca hemen başlatma (Görev Zamanlayıcı). Hem OCA.exe hem kurulum programı kullanır.
// Başlangıç klasöründeki kısayollar Windows'ta oturum açıldıktan bir süre sonra, diğer başlangıç uygulamalarıyla sırayla
// çalışır; "oturum açılınca" tetikleyicili görev ise hemen başlar. Yönetici izni gerekmez: görev yalnızca bu kullanıcı için.
using System;
using System.Diagnostics;
using System.IO;
using System.Security;
using System.Security.Principal;
using System.Text;

namespace OCA
{
    public static class LogonTask
    {
        // Bilgisayardaki her kullanıcının kendi görevi olsun
        static string Name { get { return "OCA (" + Environment.UserName + ")"; } }

        public static bool Exists() { return Run("/query /tn \"" + Name + "\"") == 0; }

        public static bool Create(string exe)
        {
            string sid = WindowsIdentity.GetCurrent().User.Value;
            string xml =
                "<?xml version=\"1.0\" encoding=\"UTF-16\"?>\r\n" +
                "<Task version=\"1.2\" xmlns=\"http://schemas.microsoft.com/windows/2004/02/mit/task\">\r\n" +
                "  <RegistrationInfo><Author>OCA</Author><Description>Starts the OCA desktop shell right after sign-in.</Description></RegistrationInfo>\r\n" +
                "  <Triggers><LogonTrigger><Enabled>true</Enabled><UserId>" + sid + "</UserId></LogonTrigger></Triggers>\r\n" +
                "  <Principals><Principal id=\"Author\"><UserId>" + sid + "</UserId><LogonType>InteractiveToken</LogonType><RunLevel>LeastPrivilege</RunLevel></Principal></Principals>\r\n" +
                "  <Settings>\r\n" +
                "    <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>\r\n" +
                "    <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>\r\n" +   // dizüstünde pilde de başlasın
                "    <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>\r\n" +
                "    <AllowHardTerminate>false</AllowHardTerminate>\r\n" +
                "    <StartWhenAvailable>false</StartWhenAvailable>\r\n" +
                "    <RunOnlyIfNetworkAvailable>false</RunOnlyIfNetworkAvailable>\r\n" +
                "    <IdleSettings><StopOnIdleEnd>false</StopOnIdleEnd><RestartOnIdle>false</RestartOnIdle></IdleSettings>\r\n" +
                "    <AllowStartOnDemand>true</AllowStartOnDemand>\r\n" +
                "    <Enabled>true</Enabled>\r\n" +
                "    <Hidden>false</Hidden>\r\n" +
                "    <RunOnlyIfIdle>false</RunOnlyIfIdle>\r\n" +
                "    <ExecutionTimeLimit>PT0S</ExecutionTimeLimit>\r\n" +           // süre sınırı yok (varsayılan 3 gün sonra kapatırdı)
                "    <Priority>4</Priority>\r\n" +                                  // normal öncelik (varsayılan 7 = düşük)
                "  </Settings>\r\n" +
                "  <Actions Context=\"Author\"><Exec><Command>" + SecurityElement.Escape(exe) + "</Command>" +
                "<WorkingDirectory>" + SecurityElement.Escape(Path.GetDirectoryName(exe)) + "</WorkingDirectory></Exec></Actions>\r\n" +
                "</Task>\r\n";
            string f = Path.Combine(Path.GetTempPath(), "oca-task-" + Guid.NewGuid().ToString("N").Substring(0, 8) + ".xml");
            try
            {
                File.WriteAllText(f, xml, Encoding.Unicode);
                return Run("/create /tn \"" + Name + "\" /xml \"" + f + "\" /f") == 0;
            }
            catch { return false; }
            finally { try { File.Delete(f); } catch { } }
        }

        public static void Delete() { if (Exists()) Run("/delete /tn \"" + Name + "\" /f"); }

        static int Run(string args)
        {
            try
            {
                var psi = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "schtasks.exe"), args)
                {
                    UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true
                };
                using (var p = Process.Start(psi))
                {
                    p.StandardOutput.ReadToEnd();
                    p.StandardError.ReadToEnd();
                    if (!p.WaitForExit(15000)) { try { p.Kill(); } catch { } return -1; }
                    return p.ExitCode;
                }
            }
            catch { return -1; }
        }
    }
}
