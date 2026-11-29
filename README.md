<p align="center">
  <img src="assets/oca.png" width="96" alt="OCA logo">
</p>

<h1 align="center">OCA</h1>

<p align="center">
  An island-style desktop shell for Windows 11: a floating top bar, a dock, its own Start menu, desktop widgets and desktop groups.<br>
  <a href="#türkçe">Türkçe açıklama aşağıda ↓</a>
</p>

<p align="center">
  <a href="https://github.com/ocaning/OCA/releases/latest"><b>⬇ Download OCA-Setup.exe</b></a>
</p>

![OCA desktop](docs/screenshots/desktop-en.png)
![OCA Start menu](docs/screenshots/start-en.png)

## Features

- **Top bar islands**: virtual desktops and search on the left, clock + open windows + now playing in the centre, system icons on the right. Islands slide away when a window covers them and come back at the screen edge, or can be kept on top.
- **Search in place**: click *Search* and type right in the top bar; apps, settings and recent files appear underneath.
- **Dock**: your pinned apps, with colour, transparency and size settings. When kept on top, it shrinks by 25% over windows.
- **Start menu**: pinned apps, all apps, recent files and your own tabs for apps and files.
- **Desktop widgets**: calendar with day notes, real weather forecast (Open-Meteo, search any city), notes, any website and a YouTube player (search, playlists, save a video to the widget). Widgets snap to each other, can be resized, coloured and made transparent, and stay on the virtual desktop where you opened them.
- **Desktop groups**: tidy desktop files into coloured groups.
- **Window animations** that minimise to and restore from the top bar, without flicker.
- **Turkish and English**: follows your Windows display language automatically.
- **Updates**: checks GitHub Releases and can update itself (About → *Install updates automatically*).

## Install

1. Download **OCA-Setup.exe** from [Releases](https://github.com/ocaning/OCA/releases/latest).
2. Run it and click **Install**. No administrator rights are needed; *Start with Windows* is ticked by default.

OCA is installed to `%LOCALAPPDATA%\Programs\OCA`, settings are kept in `%LOCALAPPDATA%\OCA`.
Right-click the dock and choose **About** for the version, the GitHub page, *Start with Windows*, updates and uninstall.

**Uninstall:** About → *Uninstall…*, or *Settings → Apps → Installed apps → OCA*. The Windows taskbar and settings are restored.

### Requirements

- Windows 11 (Windows 10 mostly works)
- .NET Framework 4.8 (already part of Windows 10/11, nothing to install)
- For website/YouTube widgets: your default Chromium-based browser (Edge, Chrome, Brave…) or Microsoft Edge

## Notes

- While OCA runs, the Windows taskbar is kept hidden and invisible; quitting OCA restores it.
- OCA turns off Windows' own minimise/maximise animations for the session (not saved) and plays its own.
- Network use: weather from [Open-Meteo](https://open-meteo.com), update checks to the GitHub API, and the sites you open in widgets. Nothing else is sent anywhere.
- Website/YouTube widgets use a separate browser profile in `%LOCALAPPDATA%\OCA\web`, so you sign in to YouTube once and it stays signed in.

## Build from source

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1
```

Uses the C# compiler that ships with Windows (.NET Framework 4.8), no downloads. Output: `dist\OCA.exe` and the single-file installer `dist\OCA-Setup.exe`.
Screenshots are rendered with sample data: `dist\OCA.exe --shot docs\screenshots en`.

## License

[MIT](LICENSE) © 2026 ocaning

---

## Türkçe

**OCA**, Windows 11 için ada tarzı bir masaüstü kabuğudur: yüzen bir üst bar, dock, kendi Başlat menüsü, masaüstü widget'ları ve masaüstü grupları.

![OCA masaüstü](docs/screenshots/desktop-tr.png)
![OCA Başlat menüsü](docs/screenshots/start-tr.png)

### Özellikler

- **Üst bar adaları:** solda sanal masaüstleri ve arama, ortada saat, açık pencereler ve çalan müzik, sağda sistem simgeleri. Bir pencere üstlerini kapatınca kenara çekilir, fareyi ekran kenarına götürünce gelir ya da "hep önde" kalabilir.
- **Yerinde arama:** *Ara*'ya tıklayıp doğrudan üst barda yazın; uygulamalar, ayarlar ve son dosyalar hemen altında çıkar.
- **Dock:** sabitlediğiniz uygulamalar; renk, saydamlık ve boyut ayarı. "Hep önde" iken pencere varsa %25 küçülür.
- **Başlat menüsü:** sabitlenmiş uygulamalar, tüm uygulamalar, son dosyalar ve uygulama/dosya ekleyebileceğiniz kendi sekmeleriniz.
- **Masaüstü widget'ları:** gün notlu takvim, gerçek hava durumu (Open-Meteo, istediğiniz şehir), not, herhangi bir web sitesi ve YouTube oynatıcısı (arama, çalma listeleri, videoyu widget'a kaydetme). Widget'lar birbirine mıknatısla hizalanır, boyutlanır, renklendirilir, saydamlaştırılır ve açıldıkları sanal masaüstünde kalır.
- **Masaüstü grupları:** masaüstü dosyalarını renkli gruplarda toplayın.
- **Pencere animasyonları:** üst bara küçülme ve oradan açılma, titremesiz.
- **Türkçe ve İngilizce:** Windows'un görüntü diline göre otomatik.
- **Güncellemeler:** GitHub Releases'ı denetler ve kendini güncelleyebilir (Hakkında → *Güncellemeleri otomatik yükle*).

### Kurulum

1. [Releases](https://github.com/ocaning/OCA/releases/latest) sayfasından **OCA-Setup.exe**'yi indirin.
2. Çalıştırıp **Kur**'a tıklayın. Yönetici izni gerekmez; *Windows açılınca başlat* işaretli gelir.

Program `%LOCALAPPDATA%\Programs\OCA`, ayarlar `%LOCALAPPDATA%\OCA` klasörüne kurulur.
Dock'a sağ tıklayıp **Hakkında**'yı seçin: sürüm, GitHub sayfası, *Windows açılınca başlat*, güncellemeler ve kaldırma oradadır.

**Kaldırma:** Hakkında → *Kaldır…* ya da *Ayarlar → Uygulamalar → Yüklü uygulamalar → OCA*. Windows görev çubuğu ve ayarları eski hâline döner.

### Gereksinimler

- Windows 11 (Windows 10'da da büyük ölçüde çalışır)
- .NET Framework 4.8 (Windows 10/11'de zaten var, ek kurulum gerekmez)
- Web sitesi/YouTube widget'ları için Chromium tabanlı varsayılan tarayıcı (Edge, Chrome, Brave…) ya da Microsoft Edge

### Notlar

- OCA çalışırken Windows görev çubuğu gizli ve görünmez tutulur; OCA'dan çıkınca geri gelir.
- OCA, Windows'un kendi küçültme/büyütme animasyonlarını oturum boyunca kapatır (kaydedilmez) ve kendi animasyonunu oynatır.
- İnternet kullanımı: hava durumu için [Open-Meteo](https://open-meteo.com), güncelleme denetimi için GitHub API ve widget'larda açtığınız siteler. Başka hiçbir yere veri gönderilmez.
- Web sitesi/YouTube widget'ları `%LOCALAPPDATA%\OCA\web` içinde ayrı bir tarayıcı profili kullanır; YouTube'a bir kez giriş yapmanız yeterli.

### Kaynaktan derleme

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1
```

Windows'la gelen C# derleyicisini kullanır (.NET Framework 4.8), indirme gerektirmez. Çıktı: `dist\OCA.exe` ve tek dosyalık kurulum `dist\OCA-Setup.exe`.

### Lisans

[MIT](LICENSE) © 2026 ocaning
