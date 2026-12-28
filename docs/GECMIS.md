# Tertemiz: Geçmiş

Otomatik yüklenmez. Çözülmüş önemli hatalar ve ölçümler. İlgili koda dokunmadan önce bak; geçerli kurallar [CLAUDE.md](../CLAUDE.md)'de.

## Çözülmüş hatalar

#### 1. Kurulu programa "artık yok" denmesi ✅ (2026-12-24)
- **Belirti:** Yönetici olmadan taranınca, çalışan bir programın hizmeti "bozuk kayıt" diye önerildi.
- **Kök neden:** `File.Exists`, Windows erişimi engellediğinde de `false` döner. Klasör listelemede `IgnoreInaccessible = true` okunamayan klasörü boş gösterir.
- **Çözüm:** `LocalFile.Check` üç durum verir: var, yok, bilinmiyor. Yalnızca "yok" önerilir. İçi okunamayan klasör hiç önerilmez, bir bölümü okunamayan uyarıyla ve işaretsiz gelir.
- **Doğrulama:** 8 yeni test; gerçek tarama yönetici olarak ve olmadan aynı sonucu verdi.
- **Ders:** Her program en az bir kez yönetici olmadan da denenir. UAC kapalı bilgisayarda bu kendiliğinden hiç olmaz.

#### 2. Hatırlatma hiç görünmüyordu ✅ (2026-12-24)
- **Belirti:** Gerçek masaüstünde 45 saniyede bildirim çıkmadı, program da hata vermedi.
- **Kök neden:** Windows bildirimleri bu bilgisayarda tamamen kapalı. Simge balonu bu durumda sessizce yutulur, programa haber verilmez.
- **Çözüm:** `ReminderWindow`: köşede açılan, odak almayan kendi penceresi. WinForms bağımlılığı kalktı.
- **Doğrulama:** `ReminderWindowTests` (11), üç görünümün ekran görüntüsü.
- **Ders:** Windows'a "göster" demek, kullanıcının gördüğü anlamına gelmez; gerçek masaüstünde bir kez bakılır.

#### 3. Boyut olduğundan beş kat büyük görünüyordu ✅ (2026-12-24)
- **Belirti:** uv önbelleği 56,3 GB göründü, diskteki yeri 10,4 GB'tı.
- **Kök neden:** Aynı dosyanın birden çok adı (hard link) her ad için yeniden sayıldı.
- **Çözüm:** Klasör ölçümü dosya kimliğini listeyle birlikte okur ve her dosyayı bir kez sayar. Silerken yalnızca son ad gidince yer açılmış sayılır.
- **Doğrulama:** Ayrı bir araçla aynı sayı bulundu. 1,28 milyon adda süre 1,3 sn (kimliksiz okuma 1,1–1,3 sn); her dosyayı açmak 13–15 sn sürüyordu.
- **Ders:** Öne çıkan her sayı, kodla ilgisi olmayan ikinci bir yolla ölçülür.

#### 4. Aynı dosyanın iki adı aynı anda silinince boşalan yer eksikti ✅ (2026-12-24)
- **Kök neden:** Windows "başkası açık mı" denetimini dosyaya değil ada göre yapar; paralel iki silme de öteki adı görüp "yer açılmadı" dedi.
- **Çözüm:** Birden çok adı olan dosyalar tek kilit altında denetlenip silinir (`SafeDeleter.SharedFiles`).
- **Doğrulama:** Önce 100 denemenin 7'si yanlıştı, sonra 1.000 denemenin 1.000'i doğru.

#### 5. Karantina, yönetici yetkisini kötüye kullandırabilirdi ✅ (2026-12-24)
- **Kök neden:** Kullanıcı karantinasını bilgisayardaki her program değiştirebilir. Yönetici olarak açık Tertemiz oradaki sahte bir kaydı "geri yükleyip" sisteme yazabilirdi. Aynı şekilde önbellek yerine konan bir bağlantı, kurulu bir programı sildirebilirdi.
- **Çözüm:** Yönetici karantinası ayrı ve yalnızca yöneticinin yazabildiği klasörde. Kullanıcı karantinasından sisteme kayıt yazılmaz. Silme anında dosyanın gerçek yeri yeniden denetlenir.
- **Doğrulama:** `QuarantineStoreTests`, `PathGuardTests`, `SafeDeleterTests`.

#### 6. Okunamayan tek görev bütün listeyi düşürüyordu ✅ (2026-12-24)
- **Belirti:** Arada bir kırmızı olan bir test.
- **Kök neden:** Zamanlanmış görevler okunurken silinen ya da yasak olan bir görev, tek `try/catch` yüzünden hepsini iptal ediyordu.
- **Çözüm:** Her görev kendi `try/catch`'inde okunur.
- **Ders:** Arada bir kırmızı olan test, üründeki gerçek bir hata olabilir.

#### 7. Oyun koruması klasörleri kalıntı sayılabiliyordu ✅ (2026-12-24)
- **Kök neden:** "Oyun korumasına dokunma" kuralı hizmet ve görevlerde vardı, klasörlerde yalnızca bilinen birkaç yol için. Belge yazılırken fark edildi.
- **Çözüm:** `SharedFolders` artık `AntiCheat` adlarını ve FiveM'in kimlik klasörlerini dışarıda tutar; aynı klasörler `PathGuard`'da.
- **Ders:** Belgeye yazılan her "asla" için kodda ve testte karşılığı aranır.

#### 8. UAC açık görünüyordu ama çalışmıyordu ✅ (2026-12-24)
- **Belirti:** Sahip UAC'yi açınca Koruma sayfası "Açık" ve "önce sana soruyor" dedi; oysa açılan her program hâlâ sormadan yönetici yetkisi alıyordu.
- **Kök neden:** Sayfa yalnızca kayıt defterindeki ayarı okuyordu. Ayar, bilgisayar yeniden başlayana kadar işlemez.
- **Çözüm:** Programın kendi yetkisine de bakılır (`TokenElevationType`): yönetici ama UAC'nin böldüğü türden değilse onay hiç sorulmamıştır. Sayfa "Açık ama şu an çalışmıyor" der ve yeniden başlatmayı önerir.
- **Doğrulama:** Durum iki ayrı yolla ölçüldü (yetki türü ve `RtlQueryElevationFlags`); 3 yeni test, gerçek bilgisayarda doğru metin.
- **Ders:** Ayarın "açık" yazması çalıştığını göstermez; mümkünse etkisine bakılır.

#### 9. Yönetici olarak kurulan hatırlatma normal açılınca değiştirilemiyordu ✅ (2026-12-24)
- **Belirti:** Ölçerken bulundu, kullanıcının başına gelmedi. UAC çalışırken yönetici olarak açık Tertemiz'in kurduğu hatırlatmayı normal açılan Tertemiz ne kapatabiliyor ne de sıklığını değiştirebiliyordu.
- **Kök neden:** O durumda kurulan görev Administrators'a ait olur, kullanıcıya yalnızca okuma izni kalır.
- **Çözüm:** Görev, kullanıcıya da tam izin veren bir izin listesiyle kurulur (`ReminderTask.OwnAccess`). Görev yine yönetici yetkisi olmadan çalışır; kullanıcının kendi kurduğu bir görevden fazlasına izin vermez.
- **Doğrulama:** UAC'den geçmiş programı taklit eden test (`Support/ElevatedUser.cs`) önce kırmızı, sonra yeşil.
- **Ders:** UAC kapalıyken yazılan program, UAC açılınca ilk kez iki farklı yetkiyle çalışır; birinin yazdığını ötekinin değiştirebildiği denenir.

#### 10. Başarı karnesinin bulduğu üç kusur ✅ (2026-12-28)
- **Belirti:** İlk ölçüm: 69 kalıntının 67'si bulundu, 117 masum öğenin 1'i önerildi. İkinci tur örneklerle 1 masum daha çıktı (1/133).
- **Kusur 1:** Kurulu ama uzun süredir oynanmamış No Man's Sky'ın kayıtları (`HelloGames\NMS`) işaretli önerildi. Kurulum klasörünün yalnızca en üst katına bakılıyordu, `NMS.exe` bir alttaydı; `save.hg` de oyun kaydı sayılmıyordu. Şimdi üç alt kata kadar bakılır, adı "save" ile başlayan kayıtlar tanınır.
- **Kusur 2:** `Movavi Video Suite` hiç önerilmedi. Windows'un "Videos" klasörü kurulu program adı sayılıyor, bitişik yazılan "movavivideosuite" onu içeriyordu. Windows'un kendi klasörleri artık ad listesine girmez.
- **Kusur 3:** Kurulu Godot oyununun kayıtları işaretli önerildi, çünkü bütün Godot oyunları tek klasörü paylaşır. Godot, RenPy ve LÖVE klasörlerinde oyunlara tek tek bakılır; kaldırılmış oyununki de uyarıyla ve işaretsiz gelir.
- Öteki iki uyuşmazlık karnenin yanlış beklentisiydi (HWID Spoofer, Program Files'taki kayıtsız program); beklenti düzeltildi.
- **Doğrulama:** 83/83 kalıntı, 0/133 masum; 12 yeni test. Gerçek bilgisayarda yalnızca okuyarak eski ve yeni kod karşılaştırıldı: ikisi de 0 kalıntı buldu. Envanter tek ölçümde 66 ms'den 149 ms'ye çıktı.
- **Ders:** Karne, düzeltilen örneklerle değil, düzeltme yapılırken bakılmamış yeni örneklerle sınanır.

## Ölçümler (2026-12-24, Ryzen 7 7800X3D, 15 GB bellek)
| Ne | Sonuç |
|---|---|
| Açılış | 0,37–0,48 sn. Bilgisayardaki ilk açılış bir kez 5,7 sn sürdü; nedeni kanıtlanmadı |
| Tam tarama | 1,6–1,9 sn (dosya bilgileri bellekteyken) |
| Bellek | Açılışta yaklaşık 150 MB, taramadan sonra 250–310 MB |
| Arka plan taraması | 7,3 sn, 13,8 sn işlemci süresi (iki çekirdek, boşta önceliği) |
| Windows'un "arka plan kipi" ile | 6,8–8,1 sn ama 31–51 sn işlemci süresi; bu yüzden kullanılmıyor |
| Derlenmiş boyut | 1,2 MB; .NET'i içinde taşıyan sürüm 59 MB |

## Yer haritası gerçek disklerde (28.12.2026)
- Yönetici olmadan: C: (SSD) 16,6 sn, 1.986.929 dosya, 161 klasör okunamadı, 43,1 GB dosyalarda görünmüyor. D: (sabit disk) 216 sn, 671.493 dosya, 1 GB görünmüyor.
- Hazırda bekletme bu bilgisayarda kapalı ama `hiberfil.sys` (6,5 milyar bayt) nisandan beri duruyor. `powercfg /a` da "kapalı" diyor; ekran bunu "dosyası kalmış" diye gösterir, silmeyi denemek sahibin onayında.
