@docs/YOL-HARITASI.md

# Tertemiz: bilgisayarı temiz tutan Windows programı

Hile kalıntılarını, kaldırılmış programların artıklarını, gereksiz dosyaları ve bilgisayarı yoran şeyleri bulur, silmeyi önerir. **Kullanıcı "Sil" demeden hiçbir şey silinmez.**

C# + .NET 10 + WPF, çalışma anında üçüncü taraf paketi yok. Kod adları İngilizce; yorumlar, test adları ve arayüz Türkçe ("sen" dili). Çözülmüş hatalar ve ölçümler: `docs/GECMIS.md` (otomatik yüklenmez, ilgili yere dokunmadan önce bak). İş listesi: `docs/YAPILACAKLAR.md`.

## Değişmez ürün kuralları
- **Onaysız silme yok.** Hatırlatma da yalnızca tarar ve haber verir.
- **İnternete hiç çıkmaz.** `PrivacyTests` ağ kütüphanesini engeller. Güncelleme denetimi, istatistik, çökme raporu eklenmez.
- **İz gizleme ya da ceza atlatma aracı değildir.** Prefetch, olay günlüğü, USN, Amcache, ShimCache, BAM, UserAssist temizlenmez; donanım kimliği değiştirilmez; oyun koruma yazılımlarına (Vanguard, EAC, BattlEye, FACEIT) ve FiveM'in kimlik klasörlerine dokunulmaz. Adlar `AntiCheat` ve `SharedFolders`'ta, son kapı `PathGuard`'da.
- **Genel "kayıt defteri temizleyici" yok.** Yalnızca hedefi kesin yok olan başlangıç, kaldırma, görev ve hizmet kayıtları.
- **"Yok" yalnızca Windows "bulunamadı" derse denir.** Erişim engeli "bilinmiyor" demektir; bilinmeyene kurulu gözüyle bakılır, dokunulmaz.
- **Dürüst sayı.** "Boşalan yer" yalnızca kalıcı silinen bayttır; karantina ve Geri Dönüşüm Kutusu ayrı yazılır. Birden çok adı olan dosya (hard link) bir kez sayılır.
- Emin olunmayan öğe işaretsiz gelir; her öğede neden önerildiği, gerekiyorsa uyarısı yazar.

| Ne siliniyor | Yöntem |
|---|---|
| Önbellek ve geçici dosya | Kalıcı silinir, gerekince yeniden oluşur |
| Hile ve program kalıntısı, kısayol, kayıt, hizmet, görev | Karantina; 30 gün (Ayarlar'dan değişir) geri yüklenebilir |
| Büyük dosya, kopya, eski indirme (kişisel olabilir) | Geri Dönüşüm Kutusu; sığmayan için ayrı uyarı |

## Doğrulama kapısı
| Ne zaman | Komut (Git Bash, proje kökünde) | Neyi yakalar |
|---|---|---|
| Her commit'ten önce | `bash araclar/denetle.sh` | Derleme (uyarı da hata sayılır), 1.176 test (dört ekran parçası aynı anda), yazım biçimi. "Hepsi temiz" demeli, yaklaşık 15 sn |
| Tek konu | `denetle.sh`'deki `dotnet test` satırı + `--filter "FullyQualifiedName~SafeDeleterTests"` | Hızlı döngü |
| Ekran değişince | `export TERTEMIZ_GORUNTU="$(cygpath -w "$PWD/goruntuler")"` ile testler | Her ekranın PNG'si (koyu, açık, dar, büyük yazı). **Açıp bakılır** |
| Teslimden önce | `cmd //c '.\derle.cmd' < /dev/null` | Testler + kökte yeni `Tertemiz.exe` |
| Ardından | `tests/Tertemiz.SmokeTest/bin/Debug/net10.0-windows/Tertemiz.SmokeTest.exe`, bir de `--normal-kullanici` ile | Gerçek exe görünmez masaüstünde açılır, taranır, on sayfa gezilir (yer haritası sayfası açılır ama disk ölçülmez), hatırlatma denenir. Hiçbir şey silmez |

- `Tertemiz.exe` açıkken derleme ve deneme çalışmaz: önce süreç var mı bak. **Sahibin açtığı programı kapatma, söyle.**
- **Gerçek bilgisayarda silme denenmez.** Silme testleri yalnızca `Sandbox`'ın kurduğu geçici klasörde. Gerçek bilgisayarda yalnızca tarama.
- `%LOCALAPPDATA%\Tertemiz` sahibin gerçek verisidir (`ayarlar.json`, `gecmis.json`, `Karantina`, `hata.log`): okunabilir, değiştirilmez.
- Gerçek sayılar birden değişirse önce `gecmis.json`'a bak: sahip programı kullanmış olabilir.

## Ortam
- .NET SDK taşınabilir kurulu: `%LOCALAPPDATA%\Microsoft\dotnet\dotnet.exe` (PATH'te yok). Betikler kendisi bulur.
- **UAC çalışıyor (25.12.2026'dan beri):** Claude oturumu yönetici değildir, yönetici isteyen 4 test atlanır. Yönetici yolu yalnızca yönetici olarak açılan terminalden denenir.
- Yönetici oturumunda erişim engelini delen yedekleme yetkisi de açık olabilir; test projesi onu kendisi kapatır (`Support/PlainRights.cs`).
- **Windows bildirimleri kapalı** (`ToastEnabled=0`): sahibin tercihi, değiştirilmez.
- `derle.cmd` yalnızca ASCII ve CRLF; Türkçe metin ve mantık `araclar/derle.ps1`'de (UTF-8 BOM). `derle.cmd -TekBasina`: .NET kurulu olmayan bilgisayar için 59 MB'lık tek dosya.

## Yapı
```
src/Tertemiz.Core      arayüzsüz iş mantığı
  Inventory/           kurulu program, oyun, hizmet, görev listesi (taramanın ilk adımı)
  Scanning/            tarayıcılar: Cheats, Leftovers, Broken, Junk, Personal; ScanEngine, FindingMerger
  Files/               büyük dosya ve kopya arama, PersonalFile kuralları
  Safety/              PathGuard, RegistryGuard, SafeDeleter, SafeMover, FolderCrawler
  Cleaning/            CleanupPlan, CleanupEngine, QuarantineStore, HistoryStore
  Programs/            kurulu programlar, kaldırma, kaldırınca geride kalanlar
  Space/               yer haritası, büyüme ve doluluk kaydı, Windows artıkları, hazırda bekletme
  Security/ Startup/   Koruma ve Açılış sayfalarının denetimleri
  Settings/ Platform/  ayarlar ve hatırlatma görevi; Windows çağrıları (Win32.cs)
src/Tertemiz.App       WPF: Pages (sayfa modeli + görünüm), Shell (pencere, silme akışı), Controls, Theme, Services
tests/Tertemiz.Tests   xUnit; Screens/ gerçek pencereyi ekran dışında çizer
tests/Tertemiz.SmokeTest  derlenmiş exe'yi görünmez masaüstünde kullanır
```

## Mimari
- **Tarama:** `ScanEngine` önce envanteri çıkarır, sonra tarayıcıları aynı anda (4) çalıştırır. Bir tarayıcı hata verirse adı ekranda yazar, ötekiler sürer. Envanter hata verirse tarama durur: neyin kurulu olduğu bilinmeden kalıntı önerilmez.
- **Yeni tarayıcı:** `IScanner` + `Finding`. `Key` taramalar arasında değişmemeli ("Bir daha önerme" onu saklar), `About`, `Reason`, `Effect` ve `Risk` zorunlu. Üç metin tam cümledir, teknik sözcük içermez, kanıtlanamayan şey söylemez; `ExplanationTests` denetler. Geri alınabilirliği satır `Method`'dan yazar.
- **Silme:** `CleanupPlan` → `CleanupEngine` → `SafeDeleter`/`SafeMover`/`QuarantineStore`/`RecycleBin`. `PathGuard` ve `RegistryGuard` **silme anında, açılan dosyanın gerçek yoluyla** yeniden sorulur. Tarayıcıdaki hata burada durdurulur; yeni yasak yer buraya eklenir ve `PathGuardTests`'e yazılır.
- `SafeDeleter` dosyayı tek başına açabilirse siler (kullanımdaki dosya atlanır), bağlantıların (junction) içine girmez. Aynı diskte başka yere çıkan yol kabul edilmez; yalnızca başka diske taşınmış klasör kabul edilir.
- **Karantina ve yetki:** yönetici olarak açıkken kayıt `%ProgramData%\Tertemiz\Karantina`'ya (yalnızca yönetici yazar), değilse `%LOCALAPPDATA%\Tertemiz\Karantina`'ya. Kullanıcı karantinasını her program değiştirebilir, bu yüzden **yönetici olarak açıkken oradan sisteme (HKLM, hizmet, görev) kayıt yazılmaz.**
- **Hatırlatma:** Görev Zamanlayıcı'daki `\Tertemiz hatırlatma` 19:00'da `Tertemiz.exe --hatirlat` başlatır; sürekli çalışan süreç yok. Düşük öncelik ve iki çekirdekle tarar, oyun ya da film bitene ve biri bilgisayarın başına gelene kadar bekler, köşede kendi küçük penceresini gösterir. Ne zaman kapanılacağına `Session` karar verir (`OnExplicitShutdown`).
- **Arayüz:** `ShellViewModel` on sayfa modelini tutar, `App.xaml` modeli görünüme eşler. "Hile kalıntıları" (`CheatsPageModel`) Temizlik sayfasının görünümünü kullanır, yalnızca hile tarayıcısını çalıştırır ve ilk açılışta kendisi arar. Renk yalnızca `Theme/Dark.xaml` ve `Light.xaml`'deki adlarla (`DynamicResource`); `ThemeTests` kontrastı 4,5:1 (şekil 3:1) altında bırakmaz.
- **Yer haritası:** `SpacePageModel` yalnızca gösterir, dosya silmez. Yönetici haritası ayrı dosyada (`harita-C-yonetici.json`) durur: ikisi karşılaştırılırsa sahte büyüme çıkar. Doluluk, program her açıldığında `MaintainAsync` ile `doluluk.json`'a yazılır.
- **Uzun dosya işi:** ilerleme ve "Durdur" `SearchStatus`'ta, görünümü `SearchingView`.

## Kırılma noktaları
Başka projelerde de geçerli olanlar: `~/.claude/skills/DERSLER.md` → "Windows masaüstü programı".

**WPF ve ekran okuyucu**
- `ToggleButton`/`CheckBox`'a `Command` bağlama, `IsChecked`'i iki yönlü bağla: ekran okuyucu komutu çalıştırmadan işaretler.
- Listede düz `ItemsControl` yok, `ui:Repeater`; şablondaki yazı `ui:SpokenText`. Yoksa ekran okuyucu kodun iç adlarını okur ya da yazıyı hiç görmez. Listede `LabeledBy` boş ad verir, `AutomationProperties.Name` bağla.
- Her sayfanın her halinde bir tane 1. düzey başlık olur (`ScreenReaderTests` denetler).
- Kaynak anahtarları bütün türlerde ortaktır: sayfadaki `x:Key="Good"` şablonu aynı adlı rengi gölgeler ve program çöker.
- WPF aynı istisna **nesnesini** yalnızca bir kez yakalar; hatalı `Task`/`Lazy` saklanıp yeniden atılmaz.
- Test penceresi −20000'de açılır, odak almaz. Testte `Shutdown` ya da `BringToFront` çağrılmaz.

**Windows**
- `File.Exists` erişim engelinde de `false` döner → `LocalFile` kullan. `IgnoreInaccessible = true` okunamayan klasörü boş gösterir.
- .NET'in dosya tarihi özellikleri bozuk NTFS tarihinde istisna atar → bozuk tarih "yeni" sayılır.
- Öğe listelerken `try/catch` öğe başına konur: okunamayan tek görev bütün listeyi düşürmüştü.
- `PROCESS_MODE_BACKGROUND_BEGIN` kullanma: belleği 32 MB'a kısar, tarama iki üç kat fazla işlemci harcar.
- Görev Zamanlayıcı'nın süre sınırı ve önceliği, görevin açtığı pencereye de uygulanır (`PT0S`, öncelik 5).
- UAC ayarı kayıt defterinde açık görünse de yeniden başlatmadan çalışmaz; gerçek durum programın kendi yetkisinden okunur (`ProtectionState.ElevatesSilently`).
- UAC çalışırken yönetici olarak açık programın kurduğu görev kullanıcıya değil Administrators'a ait olur, normal açılan Tertemiz onu değiştiremez → hatırlatma, kullanıcıya izin vererek kurulur (`ReminderTask.OwnAccess`). Testte bu yetkiyi `Support/ElevatedUser.cs` taklit eder.

**Yer ve disk okuma**
- NTFS listesinde `AllocationSize` sıkıştırılmış (WOF) ve bulut dosyasında 0'dır. Hard link'in listedeki boyutu eski kalabilir: adların en büyüğü alınır.
- WMI yalnızca `WindowsManagement.Query` ile okunur; null "bilinmiyor" demektir, 64 bit sayılar metin gelir. Yönetici olmadan disk arıza tahmini ve geri yükleme noktası boyutu okunamaz.
- Test, saate bağlı olmaz. Zararlıya benzeyen test verisi (ör. `hosts`) Defender'ın geçmişine girer.

**Kalıntı kararı:** yanlış ya da eksik öneri bildirilince önce `Scorecard/UsedPc.cs`'e örnek olarak eklenir. Kurulum klasörünün derinindeki exe adları yalnızca birebir eşleşir (`AddProgramFile`), benzerlikte kullanılırsa "node" gibi yardımcılar kalıntıyı gizler. Oyun motorlarının ortak klasörü (Godot, RenPy, LOVE) bütün olarak değil, içindeki oyunlar tek tek önerilir.

**Hile adları:** yeni kelime eklemeden önce `CheatNamesTests`'teki "hile sanılmamalı" listesine bak (oyun korumaları, bağlantı araçları, "hack" geçen masum adlar). Yeni masum ad çıkarsa önce oraya kırmızı test.

## Testler: 1.176 (28.12.2026)
| Klasör | Sayı | Neyi doğrular |
|---|---|---|
| Safety | 186 | Yasak yerler, silme, taşıma, bağlantılar, hard link, yarış durumları |
| Scanning | 229 | Tarayıcılar, hile adları (114), eşikler, önerilerin anlaşılır açıklanması |
| Scorecard | 2 | Başarı karnesi: `UsedPc` sahte bilgisayarında her kalıntı bulunur, masum hiçbir şey önerilmez; hepsi silinse de masumlar kalır |
| Screens | 253 | On sayfa × görünümler, silme akışı, ekran okuyucu, hatırlatma penceresi, baştan sona yolculuk |
| Cleaning, Files | 127 | Plan, karantina ve geri yükleme, geçmiş; büyük dosya, kopya, dokunulmayacak dosyalar |
| Programs, Space | 116 | Program listesi, kaldırma, geride kalanlar; yer haritası, büyüme, doluluk, Windows artıkları |
| Platform, Security, Startup, Settings | 175 | Windows okuyucuları, disk sağlığı, koruma kuralları, açılış önerileri, ayarlar |
| Launch, Inventory, Text, Privacy | 88 | Açılış ve tek pencere, hatırlatma, envanter, metin biçimi, ağ yasağı |

## Bilinen sınırlar (bilerek bırakıldı)
1. 🟡 Yönetici olarak açıkken `hata.log`, `ayarlar.json`, `gecmis.json` kullanıcının yazabildiği klasöre yazılır.
2. 🟡 Geri Dönüşüm Kutusu'na taşıma yolla yapılır; denetimle taşıma arasında çok kısa bir aralık vardır. En kötü sonuç: yanlış dosya kutuya gider, geri alınabilir.
3. 🟡 Hatırlatma penceresi Windows'un "Rahatsız etme" kipini bilmez; tam ekran program açıkken çıkmaz.
4. 🟡 Sıkıştırılmış dosya görünen boyutuyla sayılır, diskteki yeri daha az olabilir.
5. 🟡 Yalnızca bulutta duran (indirilmemiş) dosya silinmez, atlanır.
6. 🟡 Yönetici olmadan görülemeyen alt klasör sayılmaz ve silinemez.
7. 🟡 `%ProgramData%\Tertemiz` klasörü boş kalabilir.
8. 🟡 Exe imzasız: başka bilgisayarda SmartScreen "tanınmayan uygulama" diyebilir, Akıllı Uygulama Denetimi açıksa hiç açılmayabilir (burada kapalı).
9. 🟡 Yönetici olmayan bir Windows hesabında "Yönetici olarak yeniden başlat" başka hesabın şifresini ister; o zaman o hesabın dosyaları taranır.
