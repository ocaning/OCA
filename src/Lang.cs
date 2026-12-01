// OCA: arayüz dili. Sistem dili Türkçe ise Türkçe, değilse İngilizce. Kaynaktaki Türkçe metinler anahtardır;
// Lang.S() karşılığını döndürür. Tarih/saat biçimleri de sistemin dil ve bölge ayarından gelir.
using System;
using System.Collections.Generic;
using System.Globalization;

namespace OCA
{
    public static class Lang
    {
        public static readonly bool Tr = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "tr";

        // Tarih, ay ve gün adları için kültür: Türkçe arayüzde tr-TR, değilse sistemin kendi bölge ayarı
        public static readonly CultureInfo Culture = Tr ? new CultureInfo("tr-TR") : CultureInfo.CurrentCulture;

        public static string S(string tr)
        {
            if (Tr || string.IsNullOrEmpty(tr)) return tr;
            string en;
            return Map.TryGetValue(tr, out en) ? en : tr;
        }

        public static string F(string trFormat, params object[] args) { return string.Format(S(trFormat), args); }

        // Pazartesi'den başlayan kısa gün adları
        public static string[] WeekDays()
        {
            if (Tr) return new[] { "Pt", "Sa", "Ça", "Pe", "Cu", "Ct", "Pz" };
            var d = Culture.DateTimeFormat.ShortestDayNames;
            return new[] { d[1], d[2], d[3], d[4], d[5], d[6], d[0] };
        }

        static readonly Dictionary<string, string> Map = new Dictionary<string, string>
        {
            // ---- genel ----
            { "Ara", "Search" }, { "Aç", "Open" }, { "Kapat", "Close" }, { "Düzenle", "Edit" }, { "Geri", "Back" },
            { "Diğer", "More" }, { "Tümü", "All" }, { "Tümünü göster", "Show all" }, { "Yükleniyor…", "Loading…" },
            { "Sonuç yok", "No results" }, { "Bugün", "Today" }, { "Bugün ", "Today " }, { "Dün", "Yesterday" },
            { " gün önce", " days ago" }, { " öğe", " items" }, { "Renk", "Colour" }, { "Saydamlık", "Transparency" },
            { "Renk ve saydamlık", "Colour and transparency" }, { "Yeniden adlandır", "Rename" }, { "Yeniden yükle", "Reload" },
            { "Hep önde kal", "Keep on top" }, { "Hep önde kalsın", "Keep on top" }, { "Masaüstü ", "Desktop " },

            // ---- renkler ----
            { "Varsayılan", "Default" }, { "Lavanta", "Lavender" }, { "Mavi", "Blue" }, { "Nane", "Mint" },
            { "Şeftali", "Peach" }, { "Pembe", "Pink" }, { "Limon", "Lemon" }, { "Gri", "Grey" },

            // ---- dock ----
            { "Dock'a sabitle", "Pin to dock" }, { "Dock'tan kaldır", "Remove from dock" }, { "Yeni pencere", "New window" },
            { "Pencereyi kapat", "Close window" }, { "Tüm pencereleri kapat", "Close all windows" },
            { "Yeni masaüstü grubu", "New desktop group" }, { "Hava durumu widget'ı", "Weather widget" },
            { "Takvim widget'ı", "Calendar widget" }, { "Not widget'ı", "Note widget" }, { "Web sitesi widget'ı", "Website widget" },
            { "YouTube widget'ı", "YouTube widget" }, { "Dock görünümü (saydamlık, hep önde)", "Dock appearance (transparency, on top)" },
            { "Görev Yöneticisi", "Task Manager" }, { "Windows Ayarları", "Windows Settings" }, { "Kabuğu yeniden başlat", "Restart OCA" },
            { "OCA'dan çık", "Quit OCA" }, { "Hakkında", "About" },
            { "Dock rengi", "Dock colour" }, { "Dock saydamlığı", "Dock transparency" }, { "Dock boyutu", "Dock size" },
            { "Dock hep önde kalsın", "Keep the dock on top" }, { "Saat adası hep önde kalsın", "Keep the clock island on top" },
            { "Hep önde açıkken, üzerinde pencere varsa dock %25 küçülür; fare yaklaşınca büyür.", "When kept on top, the dock shrinks by 25% over windows and grows back as the mouse comes near." },
            { "Tarih ve saat ayarları", "Date and time settings" },
            { "Ada görünümü (saydamlık, boyut, konum)", "Island appearance (transparency, size, position)" },
            { "Ada saydamlığı", "Island transparency" }, { "Orta ada simge boyutu", "Centre island icon size" },
            { "Sol ve sağ adayı tutup sürükleyerek kendi yarısında taşıyabilirsin; saat adası ortada kalır.", "Drag the left and right islands to move them within their half; the clock island stays in the middle." },
            { "Adaları varsayılan yerine al", "Move the islands back to their default places" },

            // ---- üst bar ----
            { "Yeni masaüstü", "New desktop" }, { "Açık pencere yok", "No open windows" }, { "Videoyu öne getir", "Bring the video to front" },
            { "Gizli simgeler", "Hidden icons" }, { "Gösterilecek simge yok", "No icons to show" }, { "Hızlı ayarlar", "Quick settings" },
            { "Bildirimler", "Notifications" }, { "Masaüstünü göster", "Show desktop" },

            // ---- üst bar araması ----
            { "Uygulama, ayar ya da dosya ara", "Search apps, settings or files" }, { "Uygulamalar", "Apps" }, { "Ayarlar", "Settings" },
            { "Son dosyalar", "Recent files" }, { "Dosyalarda ara: \"", "Search in files: \"" }, { "Web'de ara: \"", "Search the web: \"" },

            // ---- Başlat ----
            { "Başlat", "Start" }, { "Uygulama, ayar ya da belge ara", "Search apps, settings or documents" },
            { "Sabitlenmiş", "Pinned" }, { "Tüm uygulamalar", "All apps" }, { "Daha fazla", "More" }, { "Belgeler", "Documents" },
            { "Başlat'a sabitle", "Pin to Start" }, { "Başlat'tan kaldır", "Unpin from Start" }, { "Dosya konumunu aç", "Open file location" },
            { "Uygulama bulunamadı", "No apps found" }, { "Güç", "Power" }, { "Kilitle", "Lock" }, { "Oturumu kapat", "Sign out" },
            { "Uyku", "Sleep" }, { "Yeniden başlat", "Restart" },
            { "Tüm uygulamalar listesinde sağ tıklayıp \"Başlat'a sabitle\" diyebilirsin.", "Right-click an app in All apps and choose \"Pin to Start\"." },
            { "Yeni sekme", "New tab" }, { "Sekmeyi sil", "Delete tab" }, { "Sekmeden kaldır", "Remove from tab" }, { "Yeni sekmeye ekle", "Add to new tab" },
            { "Dosya ekle", "Add files" }, { "” sekmesine ekle", "” tab: add" }, { "” sekmesine dosya ekle", "” tab: add files" },
            { "Bu sekme boş. Bir uygulamaya ya da dosyaya sağ tıklayıp “", "This tab is empty. Right-click an app or a file and choose “Add to " },
            { " sekmesine ekle”yi seç, “Dosya ekle”yi kullan ya da dosyaları buraya sürükle.", "”, use “Add files”, or drag files here." },
            { "Dosya Gezgini", "File Explorer" }, { "Hesap Makinesi", "Calculator" }, { "Not Defteri", "Notepad" }, { "Fotoğraflar", "Photos" },
            { "Ekran Alıntısı Aracı", "Snipping Tool" },

            // ---- masaüstü grupları ----
            { "Yeni grup", "New group" }, { "Grup rengi", "Group colour" }, { "Grubu dağıt (masaüstüne çıkar)", "Ungroup (move to desktop)" },
            { "Masaüstüne çıkar", "Move to desktop" }, { "Klasörü Gezgin'de aç", "Open folder in Explorer" }, { "Gezgin'de aç", "Open in Explorer" },
            { "Geri Dönüşüm Kutusu'na gönder", "Move to Recycle Bin" }, { "Boş grup. Masaüstünden dosya sürükleyip bırak.", "Empty group. Drag files here from the desktop." },
            { "Dosyaları buraya sürükle", "Drag files here" }, { "Dosyaları buraya sürükle · dışarı sürükleyerek çıkar", "Drag files here · drag out to remove" },

            // ---- widget'lar (ortak) ----
            { "Widget'ı kaldır", "Remove widget" }, { "Başka masaüstüne taşı", "Move to another desktop" }, { "Başka sanal masaüstü yok", "No other virtual desktop" },
            { "Yeni hava durumu", "New weather" }, { "Yeni takvim", "New calendar" }, { "Yeni not", "New note" },
            { "Yeni YouTube widget'ı", "New YouTube widget" }, { "Yeni web sitesi widget'ı", "New website widget" },

            // ---- takvim ----
            { "Takvim uygulamasını aç", "Open Calendar app" }, { "Not eklemek için güne çift tıkla", "Double-click a day to add a note" },
            { "Enter: kaydet · Shift+Enter: alt satır · Esc: iptal", "Enter: save · Shift+Enter: new line · Esc: cancel" },

            // ---- not ----
            { "Not", "Note" }, { "Not yazmak için tıkla", "Click to write a note" },
            { "Dışarı tıkla ya da Ctrl+Enter: kaydet · Esc: vazgeç", "Click outside or Ctrl+Enter: save · Esc: cancel" },

            // ---- hava durumu ----
            { "Şehir değiştir", "Change city" }, { "Şehir seç", "Choose a city" }, { "Şehir ara", "Search city" },
            { "Hava durumu için bir şehir seç", "Choose a city for the weather" }, { "En az 2 harf yaz (örn. zon)", "Type at least 2 letters (e.g. lon)" },
            { "Aranıyor…", "Searching…" }, { "Bağlanılamadı", "Could not connect" }, { "Hissedilen ", "Feels like " },
            { "En yüksek ", "High " }, { "°  ·  En düşük ", "°  ·  Low " }, { "   Rüzgar ", "   Wind " }, { " Cumhuriyeti", " Republic" },
            { "Açık", "Clear" }, { "Az bulutlu", "Mostly clear" }, { "Parçalı bulutlu", "Partly cloudy" }, { "Bulutlu", "Cloudy" },
            { "Sisli", "Foggy" }, { "Çisenti", "Drizzle" }, { "Dondurucu çisenti", "Freezing drizzle" }, { "Yağmurlu", "Rain" },
            { "Dondurucu yağmur", "Freezing rain" }, { "Karlı", "Snow" }, { "Sağanak yağış", "Rain showers" }, { "Kar sağanağı", "Snow showers" },
            { "Gök gürültülü", "Thunderstorm" }, { "Dolu ve fırtına", "Thunderstorm with hail" },

            // ---- web / YouTube ----
            { "Web sitesi", "Website" }, { "Web sitesi adresi", "Website address" }, { "Adres eklemek için ✎", "Add an address with ✎" },
            { "Adresi değiştir", "Change address" }, { "Tarayıcıda aç", "Open in browser" }, { "Tarayıcı açılıyor…", "Opening browser…" },
            { "Tarayıcı penceresi kapandı. Yeniden açmak için ↻", "The browser window closed. Press ↻ to reopen." },
            { "Geçerli bir adres yaz", "Enter a valid address" }, { "Örn. haberler.com ya da https://…", "e.g. news.com or https://…" },
            { "YouTube açılıyor…", "Opening YouTube…" }, { "YouTube'da ara", "Search YouTube" }, { "YouTube'da ara ya da bağlantı yapıştır", "Search YouTube or paste a link" },
            { "Aramak istediğini yaz ya da bir YouTube bağlantısı yapıştır, Enter'a bas", "Type what to search or paste a YouTube link, then press Enter" },
            { "Bir şey yaz", "Type something" }, { "Bu bir YouTube bağlantısı değil", "This is not a YouTube link" },
            { "YouTube bağlantısını kaydet", "Save YouTube link" }, { "Bağlantı yapıştırıp kaydet", "Paste and save a link" },
            { "Video, shorts ya da oynatma listesi bağlantısını yapıştır. Bu widget hep onu açar.", "Paste a video, short or playlist link. This widget will always open it." },
            { "Açık olan videoyu / listeyi bu widget'a kaydet", "Save the open video / playlist to this widget" },
            { "Açık videoyu bu widget'a kaydet", "Save the open video to this widget" }, { "Kayıtlı bağlantıya dön", "Back to saved link" },
            { "Geri (listeye dön)", "Back (to the list)" }, { "Kaydedilecek bir video bulunamadı", "No video to save" },
            { "Video bu widget'a kaydedildi ✓", "Video saved to this widget ✓" }, { "Çalma listesi kaydedildi ✓", "Playlist saved ✓" },
            { "Arama kaydedildi ✓", "Search saved ✓" },

            // ---- ayarlar araması ----
            { "Ekran", "Display" }, { "Ses", "Sound" }, { "Bluetooth ve cihazlar", "Bluetooth & devices" }, { "Ağ ve İnternet", "Network & internet" },
            { "Güç ve pil", "Power & battery" }, { "Depolama", "Storage" }, { "Yüklü uygulamalar", "Installed apps" },
            { "Varsayılan uygulamalar", "Default apps" }, { "Başlangıç uygulamaları", "Startup apps" }, { "Kişiselleştirme", "Personalisation" },
            { "Arka plan", "Background" }, { "Renkler", "Colours" }, { "Temalar", "Themes" }, { "Tarih ve saat", "Date & time" },
            { "Dil ve bölge", "Language & region" }, { "Klavye", "Keyboard" }, { "Fare", "Mouse" }, { "Yazıcılar ve tarayıcılar", "Printers & scanners" },
            { "Gizlilik ve güvenlik", "Privacy & security" }, { "Windows Güvenliği", "Windows Security" }, { "Hesaplar", "Accounts" },
            { "Erişilebilirlik", "Accessibility" }, { "Oyun", "Gaming" }, { "Sistem hakkında", "About this PC" }, { "Denetim Masası", "Control Panel" },

            // ---- Hakkında / güncelleme ----
            { "OCA hakkında", "About OCA" }, { "Sürüm ", "Version " },
            { "Windows 11 için ada tarzı bir masaüstü kabuğu: üst bar, dock, Başlat, widget'lar ve masaüstü grupları.", "An island-style desktop shell for Windows 11: top bar, dock, Start, widgets and desktop groups." },
            { "GitHub sayfası", "GitHub page" }, { "Windows açılınca başlat", "Start with Windows" }, { "Güncellemeleri otomatik yükle", "Install updates automatically" },
            { "Güncellemeleri denetle", "Check for updates" }, { "Denetleniyor…", "Checking…" }, { "OCA güncel.", "OCA is up to date." },
            { "Güncelleme denetlenemedi.", "Could not check for updates." }, { "Yeni sürüm: ", "New version: " }, { "Şimdi güncelle", "Update now" },
            { "İndiriliyor…", "Downloading…" }, { "Güncelleme kuruluyor, OCA yeniden başlayacak…", "Installing the update, OCA will restart…" },
            { "İndirilemedi.", "Download failed." }, { "Kaldır…", "Uninstall…" }, { "Lisans: MIT", "License: MIT" },

            // ---- Metin boyutu ----
            { "Metin boyutu", "Text size" }, { "Varsayılana dön (%100)", "Reset to default (100%)" },
            { "Masaüstü grupları, üst bar, Başlat ve menüler. Windows'un ölçek ayarını değiştirmez.", "Desktop groups, top bar, Start and menus. Doesn't change the Windows scale setting." },

            // ---- Web sitesi widget'ı görünümü ----
            { "Mobil görünüm · masaüstü görünümüne geç", "Mobile view · switch to desktop view" },
            { "Masaüstü görünümü · mobil görünüme geç", "Desktop view · switch to mobile view" },
        };
    }
}
