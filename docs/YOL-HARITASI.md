# Tertemiz: Yol Haritası ve Kararlar

Projenin hafızası. Her önemli karar tarihiyle ve gerekçesiyle buraya yazılır. İşler: [YAPILACAKLAR.md](YAPILACAKLAR.md).

## Alınan kararlar

**Ürün**
- **Fikir (2026-12-24, sahibin isteği):** Hile kalıntısını, eski kalıntıları, gereksiz dosyaları ve bilgisayarı yoran şeyleri bulup silmeyi öneren, "sil" denince silen program.
- **Ad: Tertemiz (2026-12-24; 2026-12-28'de sahip "kalsın" dedi):** Kesinleşti.
- **Temizler ve korur, iz gizlemez (2026-12-24):** Oyun cezasından kaçmaya yarayan hiçbir şey eklenmez: Windows'un kullanım kayıtları silinmez, donanım kimliği değiştirilmez, oyun koruma yazılımlarına dokunulmaz. Gerekçe: Bunlar bilgisayarı hızlandırmaz, sahibin hesaplarını riske atar.
- **Kayıt defteri temizleyici yok (2026-12-24):** Kazancı ölçülemeyecek kadar küçük, bozma riski büyük. Yalnızca gösterdiği dosya kesin olarak yok olan kayıtlar önerilir.
- **İnternete hiç çıkmaz (2026-12-24):** Program dosya adlarını ve kurulu programları görüyor; hiçbiri dışarı gitmez. Bedeli: Kendiliğinden güncelleme ve çevrim içi hile listesi yok, yeni hile adları yeni sürümle gelir.
- **Hedef: kusursuza yakın temizleyici (2026-12-25, sahibin kararı):** Yeni özellikten önce doğruluk ölçülür ve iyileştirilir. Bellek temizleyici, kayıt defteri temizleyici ve "FPS artırıcı" yine eklenmez: ölçülebilir faydaları yok.
- **Her öneri kendini açıklar (2026-12-25, sahibin isteği):** Satırda nedir, neden önerildi ve silersen ne olur yazar; geri alınıp alınamayacağı da söylenir. Teknik sözcük geçmez. Bedeli: satırlar uzadı, listede daha çok kaydırılır.
- **Hile kalıntılarının ayrı sekmesi var (2026-12-27, sahibin isteği):** Sekmeye ilk tıklamada yalnızca hileler aranır, sonuç "Yeniden tara" denene kadar kalır. Temizlik sayfası da hileleri bulmaya devam eder. Bedeli: aynı öğe iki sayfada görünebilir.
- **Yer haritası yalnızca gösterir (2026-12-28):** Disk klasör klasör gezilir ama buradan dosya silinmez; silme, güvenlik denetimi olan sayfalarda kalır. Eski Windows ve geri yükleme noktaları Windows'un kendi ayarından yönetilir. Tek istisna hazırda bekletme: onay sorulur, Windows'un kendi komutuyla kapatılır ve geri açılabilir. Bedeli: Haritada görüleni silmek için "Klasörde göster" ile elle gitmek gerekir.
- **Yönetici ve normal haritalar ayrı saklanır (2026-12-28):** Yönetici daha çok klasör görür; karşılaştırılsalardı hiç büyümemiş klasör "büyüdü" görünürdü.
- **Başarı karnesi her denetimde çalışır (2026-12-28):** Sahte bir oyuncu bilgisayarına bilerek kalıntı ve masum dosya konur; bir kalıntı kaçarsa ya da masum bir şey önerilirse denetim kırmızı olur. Bedeli: örnekleri biz seçtik, yani sonuç gerçek bilgisayardaki başarı oranı değildir. Sahibin bildirdiği her yanlış öneri buraya eklenir.
- **İyileştirme listesinin hepsi yapılacak (2026-12-28, sahibin kararı):** Sıra YAPILACAKLAR.md'de.

**Silme**
- **Üç yöntem (2026-12-24):** Yeniden oluşan dosyalar kalıcı silinir (yer hemen açılsın). Kalıntılar 30 gün karantinada bekler (yanlışsa geri gelsin). Kişisel olabilecek dosyalar Geri Dönüşüm Kutusu'na gider.
- **Az ve doğru öneri (2026-12-24):** Emin olunmayan öğe işaretsiz gelir. Kalıntılar 30 gün dokunulmamışsa önerilir, 90 günü geçip şüphe yoksa işaretli gelir. Yazılım önbellekleri (npm, uv, Hugging Face) işaretsiz gelir: silmek zararsız ama yeniden indirmek uzun sürer.
- **Dürüst sayı (2026-12-24):** Karantinaya alınan dosya "boşalan yer" sayılmaz.

**Teknik**
- **C# + .NET 10 + WPF (2026-12-24):** 1,2 MB'lık tek dosya, açılışı yaklaşık yarım saniye, belleği 150–310 MB. Electron elendi: yanında bütün bir tarayıcı taşır, bilgisayarı yormaması gereken bir program için yanlış seçim.
- **Üçüncü taraf paketi yok (2026-12-24):** Silme yetkisi olan bir programda başkasının kodu risk.
- **Hatırlatma kapalı gelir, sürekli çalışan parça yok (2026-12-24; 2026-12-28'de sahip "kalsın" dedi):** Açılırsa haftada ya da ayda bir 19:00'da Windows başlatır, iş bitince kapanır.
- **Hatırlatma kendi penceresiyle gelir (2026-12-24):** Sahibin bilgisayarında Windows bildirimleri kapalı; Windows bildirimi hiç görünmüyordu. Köşedeki küçük pencere yazılan yeri elinden almaz, oyun ya da film başlarsa çekilir. Bedeli: Windows'un "Rahatsız etme" kipini bilmez.
- **GitHub'da herkese açık (2026-12-28, sahibin isteği; aynı gün önce özel depo olarak açılmıştı):** `enesgok1/tertemiz`. Gerekçe: arkadaşı programı indirebilsin. Tek başına çalışan exe, Releases sayfasında (v1.0.0). Bedeli: kod, belgeler ve commit'lerdeki e-posta herkese görünür; belgelere kişisel bilgi yazılmaz. Her gönderim yine sahibin onayıyla.

## Aşamalar
1. [x] Güvenli silme: son kapı, karantina, geçmiş (2026-12-24)
2. [x] Bulma: hile, kalıntı, bozuk kayıt, gereksiz dosya, büyük dosya, kopya, açılış, koruma (2026-12-24)
3. [x] Ekranlar: on sayfa, koyu ve açık tema, büyük yazı, ekran okuyucu (2026-12-24; yer haritası 2026-12-28)
4. [x] Hatırlatma: gerçek masaüstünde görüldü (2026-12-24); 19:00 görevini Windows'un kendisinin başlatması henüz denenmedi
5. [ ] Günlük kullanım: yanlış öneri ve eksikler toplanır
6. [ ] Kusursuza yakın temizleyici: seçilen özellikler ve iyileştirmeler

## Sıradaki adım
Koruma sayfasında tek dokunuşla düzeltme: sayfa yalnızca sorunu söylemesin, güvenle düzeltilebileni onay alıp düzeltsin. Bu arada sahip programı kullanır, yanlış ya da eksik bulduğunu söyler. Beklenen işler [YAPILACAKLAR.md](YAPILACAKLAR.md)'nin başında.
