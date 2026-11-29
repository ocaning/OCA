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
  &nbsp;·&nbsp; <a href="#install">Install</a>
  &nbsp;·&nbsp; <a href="#using-oca">Using OCA</a>
  &nbsp;·&nbsp; <a href="#uninstall">Uninstall</a>
</p>

![OCA desktop](docs/screenshots/desktop-en.png)
![OCA Start menu](docs/screenshots/start-en.png)

## What is OCA?

OCA replaces the look and feel of the Windows desktop without changing Windows itself. It runs as a normal app in your user account (no administrator rights, no system files touched) and draws its own interface on top of the desktop:

- The **Windows taskbar is hidden** while OCA runs. Its jobs move to three floating "islands" at the top of the screen and a **dock** at the bottom.
- Pressing the **Windows key** opens OCA's own **Start menu** instead of the Windows one.
- The desktop gets **widgets** (calendar, weather, notes, a website, a YouTube player) and **desktop groups** for tidying files.
- When you quit OCA (dock menu → *Quit OCA*), Windows goes back to how it was: the taskbar returns with auto-hide turned off, and the settings OCA changed for the session are restored.

Your apps, files and Windows settings stay untouched; OCA only changes how you reach them.

## Install

1. Download **OCA-Setup.exe** from [Releases](https://github.com/ocaning/OCA/releases/latest).
2. Run it and click **Install**. No administrator rights are needed. *Start with Windows* is ticked by default; untick it if you want to start OCA yourself.
3. OCA starts right away. The Windows taskbar disappears and the OCA islands and dock appear.

What the installer does:

| | Location |
|---|---|
| Program | `%LOCALAPPDATA%\Programs\OCA` (`OCA.exe`, `Uninstall.exe`) |
| Your settings and widget data | `%LOCALAPPDATA%\OCA` |
| Start menu shortcut | *OCA* |
| Start with Windows | a sign-in task in Task Scheduler named *OCA (your user name)*, so OCA starts right after sign-in (optional, no admin needed) |
| Installed apps entry | *Settings → Apps → Installed apps → OCA* |

**Requirements:** Windows 11 (Windows 10 mostly works) and .NET Framework 4.8, which is already part of Windows 10/11. Website and YouTube widgets use your default Chromium-based browser (Edge, Chrome, Brave…) or Microsoft Edge. Nothing else needs to be installed.

## Using OCA

### Top bar

The top of the screen has three islands. They move out of the way when a window covers them and slide back when you move the mouse to the top edge.

- **Left island:** your virtual desktops (click a number to switch, **+** to add one) and **Search**. Click *Search* and type right there: apps, settings and recent files appear underneath. Use **↑ / ↓** to choose, **Enter** to open and **Esc** to close.
- **Centre island:** clock and date, your open windows (click to switch, click again to minimise), and what is playing now, with play/pause and next. Click the song or video title to bring a playing YouTube widget to the front. Right-click the island to keep it on top.
- **Right island:** hidden tray icons (**^**), network, volume, quick settings and notifications. The Windows panels open under the island.

### Dock

The dock at the bottom holds your pinned apps. A dot shows that an app is running. Click to open or switch, and click the active app again to minimise it.

- Right-click an app to pin it, unpin it, open a new window or close its windows.
- Right-click an empty part of the dock for the main menu. It has new widgets, *New desktop group*, *Dock appearance*, *Text size*, *Task Manager*, *Windows Settings*, **About**, *Restart OCA* and *Quit OCA*.
- **Dock appearance:** colour, transparency, size and *Keep the dock on top*. When kept on top, the dock shrinks by 25% over windows and grows back as the mouse comes near.

### Start menu

Press the **Windows key** or click the OCA button at the left of the dock.

- Pinned apps, *All apps* and *Recent files*. Start typing to search.
- **+** adds your own tab. Right-click an app or a file and choose *Add to tab*, or drag files into a tab.
- The power button has lock, sign out, sleep, restart and shut down.

### Widgets

Add a widget from the dock menu (right-click the dock). Every widget can be:

- **moved** by dragging an empty area. It snaps to screen edges, a grid and other widgets.
- **resized** from the right or bottom edge or the corner.
- **coloured and made transparent** with right-click → *Colour and transparency*. When very transparent, the text turns white with a shadow so it stays readable.
- kept on its own virtual desktop. A widget stays on the desktop where you created it; use right-click → *Move to another desktop* to move it.
- deleted with right-click → *Remove widget*.

| Widget | How to use |
|---|---|
| **Calendar** | Browse months with ‹ › or the mouse wheel; *Today* jumps back. Double-click a day to write a note for it; days with notes get a dot. |
| **Weather** | Real forecast from Open-Meteo. Click ⚙ and type a city (e.g. "lon" → London). The choice is remembered. Make it wider for a 5-day forecast. |
| **Note** | Click the text to edit it in place. Click outside or press Ctrl+Enter to save, Esc to cancel. |
| **Website** | Shows any web page inside the widget (✎ changes the address, ↻ reloads). Sites open in their mobile layout, which reads better in a small card; the phone/monitor button switches that widget between mobile and desktop view. |
| **YouTube** | Use the search bar on the card to search, or paste a link. Search results and playlists show as a list, and a playing video fills the widget. 📌 saves the open video or playlist to this widget, ⌂ goes back to the saved link and ← goes back to the list. Videos never start by themselves when OCA starts. Click the widget, or the song title in the top bar, to bring it to the front; click anywhere else to send it back. |

### Desktop groups

Dock menu → *New desktop group*. Drag files from the desktop into a group. Click a group to open it, click a file or folder in it to open that item (one click), and click anywhere outside to close the group. Groups can be renamed, coloured, made transparent and resized, and they snap into place. Right-click a group to open its folder or to ungroup it (the files go back to the desktop).

### Text size

Dock menu → **Text size** makes OCA's text bigger or smaller (80–150%) without changing Windows' own scale setting. It applies to desktop groups, the top bar, the Start menu and menus right away.

### About, start with Windows and updates

Right-click the dock → **About**:

- version, a short description and a link to this page
- **Start with Windows**, on or off
- **Install updates automatically**: OCA checks GitHub Releases once a day, downloads the new `OCA-Setup.exe` and updates itself, then restarts.
- **Check for updates** to check now
- **Uninstall…**

### Language

OCA follows your Windows display language: Turkish if Windows is in Turkish, English otherwise. Dates, month and day names follow your region settings.

## Uninstall

Choose **one** of these:

1. **From OCA:** right-click the dock → **About** → **Uninstall…** → **Uninstall**.
2. **From Windows Settings:** *Settings → Apps → Installed apps*, find **OCA**, click **⋯ → Uninstall**.
3. **Manually:** run `%LOCALAPPDATA%\Programs\OCA\Uninstall.exe` (press Win+R, paste the path, Enter).

The uninstaller:

1. closes OCA properly; the Windows taskbar comes back right away with auto-hide turned off, and the settings OCA changed are restored
2. moves the files and folders in your desktop groups back to the desktop (if a name is already taken, the moved item gets " (2)"; a file that is open in another app stays in its group folder under `%USERPROFILE%\Masaüstü Grupları`)
3. removes the program folder, the Start menu shortcut, the Start-with-Windows task and the *Installed apps* entry
4. keeps your settings and widget data in `%LOCALAPPDATA%\OCA`, unless you tick **Also delete my settings and widget data**

Silent uninstall (for scripts): `"%LOCALAPPDATA%\Programs\OCA\Uninstall.exe" /uninstall /silent`

**If something is left behind**, you can remove it by hand:

- folders `%LOCALAPPDATA%\Programs\OCA` and `%LOCALAPPDATA%\OCA`
- the task *OCA (your user name)* in Task Scheduler (Win+R → `taskschd.msc`), or for version 1.0.0, `OCA.lnk` in the Startup folder (Win+R → `shell:startup`)
- registry key `HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Uninstall\OCA`

**If the Windows taskbar does not come back** (for example, OCA was ended from Task Manager instead of quitting normally), restart Explorer. Open Task Manager (Ctrl+Shift+Esc), right-click **Windows Explorer**, choose **Restart**, or sign out and sign in again.

## Notes and privacy

- OCA turns off Windows' own minimise/maximise animations for the session (not saved to disk) and plays its own animations toward the top bar.
- Network use: the weather from [Open-Meteo](https://open-meteo.com), update checks to the GitHub API, and the sites you open in widgets. Nothing else is sent anywhere.
- Website and YouTube widgets use a separate browser profile in `%LOCALAPPDATA%\OCA\web`, so you sign in to YouTube once and stay signed in.
- Command line: `OCA-Setup.exe /silent` installs without a window and `/update` updates silently.

## Build from source

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1
```

This uses the C# compiler that ships with Windows (.NET Framework 4.8), so nothing is downloaded. The output is `dist\OCA.exe` and the single-file installer `dist\OCA-Setup.exe`. Screenshots are drawn with sample data: `dist\OCA.exe --shot docs\screenshots en`.

## License

[MIT](LICENSE) © 2026 ocaning

---

## Türkçe

<p>
  <a href="https://github.com/ocaning/OCA/releases/latest"><b>⬇ OCA-Setup.exe'yi indir</b></a>
  &nbsp;·&nbsp; <a href="#kurulum">Kurulum</a>
  &nbsp;·&nbsp; <a href="#kullanım">Kullanım</a>
  &nbsp;·&nbsp; <a href="#kaldırma">Kaldırma</a>
</p>

![OCA masaüstü](docs/screenshots/desktop-tr.png)
![OCA Başlat menüsü](docs/screenshots/start-tr.png)

### OCA nedir?

OCA, Windows'un kendisini değiştirmeden masaüstünün görünüşünü ve kullanımını yeniler. Kullanıcı hesabınızda normal bir uygulama olarak çalışır; yönetici izni istemez, sistem dosyalarına dokunmaz. Kendi arayüzünü masaüstünün üstüne çizer:

- OCA çalışırken **Windows görev çubuğu gizlenir**. Görevleri ekranın üstündeki üç yüzen "ada"ya ve alttaki **dock**'a geçer.
- **Windows tuşu**, Windows'un değil OCA'nın kendi **Başlat menüsünü** açar.
- Masaüstüne **widget'lar** (takvim, hava durumu, not, web sitesi, YouTube oynatıcısı) ve dosyaları toplamak için **masaüstü grupları** gelir.
- OCA'dan çıktığınızda (dock menüsü → *OCA'dan çık*) Windows eski hâline döner: görev çubuğu otomatik gizleme kapalı olarak geri gelir, oturum için değiştirilen ayarlar eski değerine döner.

Uygulamalarınız, dosyalarınız ve Windows ayarlarınız olduğu gibi kalır; OCA yalnızca onlara nasıl ulaştığınızı değiştirir.

### Kurulum

1. [Releases](https://github.com/ocaning/OCA/releases/latest) sayfasından **OCA-Setup.exe**'yi indirin.
2. Çalıştırıp **Kur**'a tıklayın. Yönetici izni gerekmez. *Windows açılınca başlat* işaretli gelir; OCA'yı kendiniz başlatmak isterseniz işareti kaldırın.
3. OCA hemen açılır: Windows görev çubuğu kaybolur, OCA'nın adaları ve dock'u görünür.

Kurulumun yaptıkları:

| | Yer |
|---|---|
| Program | `%LOCALAPPDATA%\Programs\OCA` (`OCA.exe`, `Uninstall.exe`) |
| Ayarlarınız ve widget verileriniz | `%LOCALAPPDATA%\OCA` |
| Başlat menüsü kısayolu | *OCA* |
| Windows açılınca başlat | Görev Zamanlayıcı'da *OCA (kullanıcı adınız)* adlı oturum açılış görevi; OCA oturum açılır açılmaz başlar (isteğe bağlı, yönetici izni gerekmez) |
| Yüklü uygulamalar kaydı | *Ayarlar → Uygulamalar → Yüklü uygulamalar → OCA* |

**Gereksinimler:** Windows 11 (Windows 10'da da büyük ölçüde çalışır) ve .NET Framework 4.8. .NET Framework 4.8 Windows 10/11'de zaten vardır. Web sitesi ve YouTube widget'ları Chromium tabanlı varsayılan tarayıcınızı (Edge, Chrome, Brave…) ya da Microsoft Edge'i kullanır. Başka bir şey kurmanız gerekmez.

### Kullanım

#### Üst bar

Ekranın üstünde üç ada vardır. Bir pencere üstlerini kapatınca kenara çekilirler, fareyi üst kenara götürünce geri gelirler.

- **Sol ada:** sanal masaüstleriniz (numaraya tıklayıp geçin, **+** ile yenisini ekleyin) ve **Ara**. *Ara*'ya tıklayıp doğrudan orada yazın; uygulamalar, ayarlar ve son dosyalar hemen altında çıkar. **↑ / ↓** ile seçin, **Enter** ile açın, **Esc** ile kapatın.
- **Orta ada:** saat ve tarih, açık pencereleriniz (tıklayınca geçer, yeniden tıklayınca küçülür) ve çalan müzik/video (oynat/duraklat, sonraki). Şarkı ya da video başlığına tıklayınca çalan YouTube widget'ı öne gelir. Adaya sağ tıklayıp hep önde kalmasını seçebilirsiniz.
- **Sağ ada:** gizli tepsi simgeleri (**^**), ağ, ses, hızlı ayarlar ve bildirimler. Windows panelleri adanın altından açılır.

#### Dock

Alttaki dock'ta sabitlediğiniz uygulamalar durur; çalışan uygulamanın altında nokta görünür. Tıklayınca açılır ya da öne gelir; etkin uygulamaya yeniden tıklamak onu küçültür.

- Bir uygulamaya sağ tıklayın: sabitle / kaldır, yeni pencere, pencereleri kapat.
- Dock'un boş yerine sağ tıklayınca ana menü açılır. İçinde yeni widget'lar, *Yeni masaüstü grubu*, *Dock görünümü*, *Metin boyutu*, *Görev Yöneticisi*, *Windows Ayarları*, **Hakkında**, *Kabuğu yeniden başlat* ve *OCA'dan çık* var.
- **Dock görünümü:** renk, saydamlık, boyut ve *Dock hep önde kalsın*. Hep önde açıkken, dock'un üzerinde pencere varsa dock %25 küçülür; fare yaklaşınca büyür.

#### Başlat menüsü

**Windows tuşuna** basın ya da dock'un solundaki OCA düğmesine tıklayın.

- Sabitlenmiş uygulamalar, *Tüm uygulamalar* ve *Son dosyalar* burada. Yazmaya başlayınca arama yapılır.
- **+** ile kendi sekmenizi açın. Bir uygulamaya ya da dosyaya sağ tıklayıp *sekmesine ekle*'yi seçin ya da dosyaları sekmeye sürükleyin.
- Güç düğmesinde kilitle, oturumu kapat, uyku, yeniden başlat ve kapat var.

#### Widget'lar

Widget'ı dock menüsünden ekleyin (dock'a sağ tık). Her widget:

- boş bir yerinden sürüklenerek **taşınır**. Ekran kenarlarına, bir ızgaraya ve diğer widget'lara mıknatısla hizalanır.
- sağ ya da alt kenarından veya köşesinden **boyutlandırılır**.
- sağ tık → *Renk ve saydamlık* ile **renklendirilir ve saydamlaştırılır**. Çok saydamken yazılar okunur kalsın diye gölgeli beyaza döner.
- oluşturulduğu **sanal masaüstünde kalır**. Sağ tık → *Başka masaüstüne taşı* ile başka bir masaüstüne alınabilir.
- sağ tık → *Widget'ı kaldır* ile silinir.

| Widget | Nasıl kullanılır |
|---|---|
| **Takvim** | Ayları ‹ › ya da fare tekerleğiyle gezin; *Bugün* geri getirir. Bir güne çift tıklayıp o güne not yazın; notlu günlerde nokta görünür. |
| **Hava durumu** | Open-Meteo'dan gerçek tahmin. ⚙'e tıklayıp şehir yazın (ör. "ank" → Ankara); seçim hatırlanır. Genişletince 5 günlük tahmin görünür. |
| **Not** | Yazıya tıklayıp yerinde düzenleyin. Dışarı tıklamak ya da Ctrl+Enter kaydeder, Esc vazgeçer. |
| **Web sitesi** | Herhangi bir web sayfasını widget içinde gösterir (✎ adres, ↻ yenile). Siteler küçük kartta daha okunaklı olsun diye mobil görünümde açılır; telefon/ekran düğmesi o widget'ı mobil ve masaüstü görünümü arasında değiştirir. |
| **YouTube** | Karttaki arama çubuğuyla arayın ya da bir bağlantı yapıştırın. Arama sonuçları ve çalma listeleri liste olarak, oynayan video ise yalnızca video olarak görünür. 📌 açık videoyu/listeyi bu widget'a kaydeder, ⌂ kayıtlı bağlantıya döner, ← listeye döner. OCA açılırken videolar kendiliğinden başlamaz. Widget'a ya da üst bardaki şarkı adına tıklayınca öne gelir; başka yere tıklayınca geri gider. |

#### Masaüstü grupları

Dock menüsü → *Yeni masaüstü grubu*. Masaüstündeki dosyaları gruba sürükleyin. Grubu açmak için üzerine tıklayın; içindeki dosya ya da klasör tek tıkla açılır; dışarıda herhangi bir yere tıklayınca grup kapanır. Gruplar yeniden adlandırılabilir, renklendirilebilir, saydamlaştırılabilir, boyutlandırılabilir ve yerlerine hizalanır. Gruba sağ tıklayıp klasörünü açabilir ya da grubu dağıtabilirsiniz; dağıtınca dosyalar masaüstüne döner.

#### Metin boyutu

Dock menüsü → **Metin boyutu**, OCA'nın yazılarını Windows'un ölçek ayarına dokunmadan büyütür ya da küçültür (%80–150). Masaüstü gruplarına, üst bara, Başlat'a ve menülere hemen uygulanır.

#### Hakkında, Windows açılışında başlatma ve güncellemeler

Dock'a sağ tık → **Hakkında**:

- sürüm, kısa açıklama ve bu sayfanın bağlantısı
- **Windows açılınca başlat**: açık ya da kapalı
- **Güncellemeleri otomatik yükle**: OCA günde bir kez GitHub Releases'ı denetler, yeni `OCA-Setup.exe`'yi indirip kendini günceller ve yeniden başlar.
- **Güncellemeleri denetle**: hemen denetler
- **Kaldır…**

#### Dil

OCA, Windows'un görüntü dilini izler: Windows Türkçe ise Türkçe, değilse İngilizce. Tarih, ay ve gün adları bölge ayarınıza göredir.

### Kaldırma

Şu yollardan **birini** seçin:

1. **OCA'dan:** dock'a sağ tık → **Hakkında** → **Kaldır…** → **Kaldır**.
2. **Windows Ayarlar'dan:** *Ayarlar → Uygulamalar → Yüklü uygulamalar*'da **OCA**'yı bulun, **⋯ → Kaldır**'a tıklayın.
3. **Elle:** `%LOCALAPPDATA%\Programs\OCA\Uninstall.exe` dosyasını çalıştırın (Win+R'ye basın, yolu yapıştırın, Enter).

Kaldırıcı:

1. OCA'yı düzgünce kapatır; Windows görev çubuğu otomatik gizleme kapalı olarak hemen geri gelir, OCA'nın değiştirdiği ayarlar eski hâline döner
2. masaüstü gruplarınızdaki dosya ve klasörleri masaüstüne geri taşır (aynı adda bir şey varsa taşınana " (2)" eklenir; başka bir uygulamada açık olan dosya `%USERPROFILE%\Masaüstü Grupları` altındaki grup klasöründe kalır)
3. program klasörünü, Başlat menüsü kısayolunu, Windows açılışında başlatma görevini ve *Yüklü uygulamalar* kaydını siler
4. `%LOCALAPPDATA%\OCA` içindeki ayarlarınızı ve widget verilerinizi korur; **Ayarlarımı ve widget verilerimi de sil**'i işaretlerseniz onlar da silinir

Sessiz kaldırma (betikler için): `"%LOCALAPPDATA%\Programs\OCA\Uninstall.exe" /uninstall /silent`

**Geride bir şey kalırsa** elle silebilirsiniz:

- `%LOCALAPPDATA%\Programs\OCA` ve `%LOCALAPPDATA%\OCA` klasörleri
- Görev Zamanlayıcı'daki *OCA (kullanıcı adınız)* görevi (Win+R → `taskschd.msc`); 1.0.0 sürümünde ise Başlangıç klasöründeki `OCA.lnk` (Win+R → `shell:startup`)
- kayıt defteri anahtarı `HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Uninstall\OCA`

**Windows görev çubuğu geri gelmezse** Gezgin'i yeniden başlatın. Bu, örneğin OCA'dan normal çıkmak yerine Görev Yöneticisi'nden sonlandırıldığında olabilir. Görev Yöneticisi'ni açın (Ctrl+Shift+Esc), **Windows Gezgini**'ne sağ tıklayıp **Yeniden başlat**'ı seçin. Bu da olmazsa oturumu kapatıp yeniden açın.

### Notlar ve gizlilik

- OCA, Windows'un kendi küçültme/büyütme animasyonlarını oturum boyunca kapatır (diske kaydedilmez) ve üst bara doğru kendi animasyonunu oynatır.
- İnternet kullanımı: hava durumu için [Open-Meteo](https://open-meteo.com), güncelleme denetimi için GitHub API ve widget'larda açtığınız siteler. Başka hiçbir yere veri gönderilmez.
- Web sitesi ve YouTube widget'ları `%LOCALAPPDATA%\OCA\web` içinde ayrı bir tarayıcı profili kullanır; YouTube'a bir kez giriş yapmanız yeterli, oturum açık kalır.
- Komut satırı: `OCA-Setup.exe /silent` penceresiz kurar, `/update` sessizce günceller.

### Kaynaktan derleme

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1
```

Windows'la gelen C# derleyicisini (.NET Framework 4.8) kullanır, hiçbir şey indirmez. Çıktı: `dist\OCA.exe` ve tek dosyalık kurulum `dist\OCA-Setup.exe`.

### Lisans

[MIT](LICENSE) © 2026 ocaning
