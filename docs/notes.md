# myCar: proje notu

Son güncelleme: 31.12.2026

## Amaç
Drivvo'nun ücretli hale gelen özelliklerine bağlı kalmadan yakıt ve bakım kayıtlarını yerelde tutmak. Önce web uygulaması yapılır, mobil sonra konuşulur.

## Durum
**Şu an (31.12.2026):** Web sürümü tamam ve IIS'te, http://arac.localhost adresinde çalışıyor. Sırada mobil uygulama konusu var.

- 29.12.2026: İlk web sürümü. Drivvo'daki geçmiş CSV ile aktarıldı; sonraki dolumlar doğrudan uygulamaya giriliyor.
- 30.12.2026: Yakıt eklemeleri: arada girilmemiş dolum işareti, yakıt alma rutini ve sonraki dolum tahmini, istasyon fiyat karşılaştırması.
- 30.12.2026: Bakım: bakım kaydı, tekrarlı hatırlatma, raporda bakım payı.
- Publish, yedek ve geliştirme adımları: [README.md](../README.md).
- 92 otomatik test geçiyor. Ekranlar masaüstü ve telefon genişliğinde, açık ve koyu temada denendi. Yedekten dönüş denendi.
- Drivvo'daki özellikler ve sıradaki öneriler: [features.md](features.md). Diğer giderler de konuşulacak.

## Kararlar (29.12.2026)
- İlk sürüm yalnız yakıt kaydı içerir. Bakım, diğer giderler ve hatırlatmalar sonraya kalır; rota, kontrol listesi, gelir ve sürücü kapsam dışıdır.
- Teknoloji: .NET 10 API, SQLite, React. Mobil uygulama ileride aynı API'yi kullanır.
- Kayıtlar ve raporlar üstte seçili araca göre gelir. Birden çok araç desteklenir.
- Km başına ve günlük maliyet tek değerdir: son dolum hariç (o yakıt henüz harcanmadı). Aynı km'deki dolumlar tek dolum sayılır.
- Kısmi dolumda litre bir sonraki tam doluma eklenir. Aynı km'deki ek dolumun litresi, o km'de biten aralığa yazılır.
- İstasyonun tüketimi: istasyondan alınan litre / o litreyle gidilen yol.
- Aylık özette km, önceki dolumdan ayın son dolumuna kadardır. Aylık tüketim, o ay içinde biten tam depo aralıklarının litresi / km'sidir; önceki ayın ya da bu ayın son dolumu kısmiyse satırdaki km'den farklı bir mesafeye dayanır. Drivvo burada ayın ilk ve son dolumu arasını gösteriyor; ayda iki dolum varsa önceki dolumdan ilk doluma kadarki yol görünmüyor.
- İçe aktarma kendi CSV biçimimizi okur; Drivvo'nun kendi dosya biçimi için ayrı destek yok. Drivvo'nun geçmiş listesinde saat, istasyon ve not görünmediği için oradan hazırlanan dosyada bu sütunlar olmaz; litre fiyatı tutar / litre ile hesaplanır. Dolumun tam mı kısmi mi olduğu da listede yazmaz; Drivvo'nun gösterdiği tüketim değerinin değiştiği yerlerden çıkarılır.
- Depo kapasitesi kesin sınır değildir; dolum litresi kapasiteyi biraz aşabilir. Bu yüzden menzil hesabında kullanılır; dolum formunda litre kapasiteyi aşarsa yalnız uyarı çıkar, kayıt engellenmez.
- Yeni dolumda "Depo tam doldu" kapalı başlar. Unutulan işaret yalnız aralığı uzatır, yanlış işaret tüketimi bozar.

## Kararlar (30.12.2026)
- "Arada girmediğim dolum var" işaretli kayıtla önceki kayıt arasındaki yol; tüketime, km başına ve günlük maliyete, iki dolum arası ortalamasına girmez. Toplam mesafeye girer.
- Sonraki dolum: son dolumda alınan litrenin yeteceği yol. Tüketim ve günlük km son 90 günden alınır. Kural, geçmiş dolumlar üzerinde denenen dört kuralın en az yanılanıdır.
- Yakıt alma rutini seçili döneme göre hesaplanır. Aylık gider tahmini, dönemin günlük km'si ve tüketimiyle son litre fiyatından bulunur. Drivvo bütün dönemin ortalama giderini kullandığı için fiyat arttıkça düşük kalıyor.
- İstasyon fiyat farkı, aynı ayda ve aynı yakıt türünde diğer istasyonlarda ödenen litre fiyatına göredir. İstasyonu yazılmamış dolumlar karşılaştırmaya girmez.

### Ad ve görünüm (30.12.2026)
- Uygulamanın adı ekranda, projelerde (`MyCar.Api`, `MyCar.Tests`), veritabanında (`mycar.db`) ve yedeklerde (`mycar-backup-...`) myCar'dır. Önceki adları "Yakıt Defteri" ve "Araç Defteri" idi. Adres `arac.localhost` olarak kaldı.
- Kodda, script'lerde, klasör, dosya ve sayfa adreslerinde adlar İngilizcedir (`db`, `versions`, `/services`). Ekran metinleri, script iletileri, yorumlar, belgeler ve CSV sütun başlıkları Türkçedir.
- Üst çubukta sarı yalnız iki şeyi gösterir: açık sayfa (düz çizgi) ve ekleme düğmesi. Çubuk boyunca giden kesikli şerit kaldırıldı, düğmeyle karışıyordu.
- Açılış sayfası Yakıt'tır ve yalnız dolumları gösterir; bakım kayıtları Bakım sayfasındadır, ikisinin toplamı Raporlar'dadır. Önceden bu sayfa "Geçmiş" adıyla ikisini birlikte listeliyordu. Zamanı gelen ve yaklaşan bakım hatırlatmaları Yakıt sayfasının üstünde görünür.
- Üst çubukta seçili aracın adı büyük harfle ve kalın görünür. Tek araç varsa ad düz yazıdır, birden çok araç varsa seçim kutusudur. Seçim çerçevesizdir ve ekleme düğmesinin yanında durur. Masaüstünde düğme ve seçim 36 piksel, çubuk 56 piksel. Telefonda düğme altta, büyük boyda kalır.

### Publish (30.12.2026)
- Proje klasörü ve IIS sitesi `myCar` adını taşır. "Drivvo" başka bir ürünün adı olduğu için kullanılmadı.
- Publish çıktısı `C:\Publish\myCar` klasöründedir, repoya girmez. Kayıtlar da oradadır (`C:\Publish\myCar\db`). 31.12.2026'da repodan taşındı: repo silinip yeniden klonlanırsa ya da `git clean` çalıştırılırsa kayıtlar gitmesin diye.
- Yedekler OneDrive'ın eşitlediği `Belgeler\DbBackup\myCar` klasöründedir (31.12.2026). Her gün saat 20.00'de ve her publish'ten önce bir yedek alınır; 30 günden eskiler silinir. Uygulama kişisel bir bilgisayarda çalıştığı için gece yarısı yerine 20.00 seçildi; bilgisayar o saatte kapalıysa günlük yedek açılınca alınır. Kayıt değiştikçe yedek alma denendi, gerek görülmediği için kaldırıldı.
- Site IIS'in kendi kullanıcısıyla (`IIS APPPOOL\myCar`) çalışır. Bu kullanıcının Belgeler içinde yalnız `DbBackup\myCar` klasörüne yazma izni vardır; izni `publish.ps1` verir.
- Uygulama IIS'te `myCar` adlı site ve uygulama havuzuyla çalışır. Adres `http://arac.localhost`.
- Uygulamayı IIS'e Microsoft HttpPlatformHandler bağlar; .NET Hosting Bundle kurulmadı.
- IIS açılınca uygulama ilk isteği beklemeden başlar (`preloadEnabled`). Kurulumda, istek gönderilmeden başladığı görüldü.
- Gerçek kayıtları yalnız publish edilen sürüm açar. Deneme sürümü 5249 portunda ve repodaki `db/dev` klasörüyle çalışır; bu klasör `.gitignore` içindedir.
- Eski 5248 adresi ve `calistir.ps1` kaldırıldı; ikinci bir uygulamanın yanlış veriyi açmaması için.
- Bir değişiklik deneme sürümünde görüldükten sonra `publish.ps1` ile publish edilir.

### GitHub (31.12.2026)
- Kod GitHub'da `beyt34/myCar` reposundadır, ana branch `main`. Kayıtlar, yedekler ve aktarım dosyaları repoya girmez.
- Repo public'tir. Kişisel bilgi (gerçek kayıtlar, araçlar, plaka, e-posta, başka projeler) koda, testlere, belgelere ve commit'lere yazılmaz.
- Testlerdeki araç ve dolumlar uydurmadır (`Samples.cs`). Beklenen değerler kodun çıktısından alınmaz, bu belgedeki kurallardan ayrıca hesaplanır.

### Bakım (30.12.2026)
- Kapsam: bakım kaydı, tekrarlı hatırlatma, raporda bakım payı. İndirim, taksit, sürücü, ödeme yöntemi, bildirim ve bakım CSV aktarımı yok. Vergi, otopark gibi diğer giderler sonraya kalır.
- Bakım kaydı bir ya da birden çok kalemden oluşur; tutar kaleme yazılır, boş tutar 0 sayılır. Kayıtta saat tutulmaz.
- Yakıt ve bakım kayıtlarının km sırası birlikte denetlenir: tarihi sonra olan kaydın km'si önceki kayıttan küçük olamaz.
- Hatırlatma, kalem adıyla bakım kaydına bağlanır (büyük-küçük harf fark etmez). Son yapılış, o kalemin bakım kayıtları ile elle girilen başlangıcın geç olanıdır; tarih ve km aynı yapılıştan alınır. Araç başına bir kaleme bir hatırlatma kurulur.
- Elle girilen başlangıcın tarihi de varsa km'si komşu kayıtlarla karşılaştırılır. Son kayıttan sonra yapılan işin km'si bu yüzden son km'den büyük olabilir.
- Km ve ay birlikte girilirse önce gelen geçerlidir. Km sınırının tahmini tarihi son 90 günün hızıyla bulunur.
- "Yaklaşıyor" uyarısı aralığın son onda birinde, en çok 500 km ve 30 gün kala çıkar. Km sınırının tahmini tarihi geçtiyse de çıkar.
- Bakım dahil km başına maliyet: yakıtın km başına maliyeti + dönemin bakım tutarı / dönemin mesafesi.

## Drivvo hesap kuralları
Kurallar Drivvo'nun ekranlarındaki değerlerden çıkarıldı ve aktarılan geçmişle doğrulandı. Örnekler uydurmadır:

| Dolum | Km | Litre | Tutar |
|---|---|---|---|
| 27.03.2021 | 4120 | 39,370 | 296,06 |
| 09.04.2021 | 4655 | 42,160 | 320,84 |
| 24.04.2021 | 5030 | 28,525 | 216,22 |
| 06.05.2021 | 5585 | 41,905 | 324,34 |

| Değer | Kural | Örnek |
|---|---|---|
| Kayıttaki tüketim | Tam dolumdan sonraki tam doluma kadar alınan litre / aradaki km. Aralığın başlangıcına ve aradaki kısmi dolumlara aynı değer yazılır. | 42,160 / 535 km = 7,880 |
| Aylık ortalama tüketim | Ayın litreleri / önceki dolumdan ayın son dolumuna km | Nisan: 70,685 / 910 km = 7,768 |
| Genel ortalama tüketim | İlk dolum hariç litre / toplam km. Açık kalan son aralığı da sayar. | 112,590 / 1465 km = 7,685 |
| Ortalama fiyat | Toplam TL / toplam litre | 1157,46 / 151,960 = 7,617 |
| Günlük değerler | İlk ve son gün dahil gün sayısına bölünür | 41 gün |
| Yakıt sekmesi günlük ve km maliyeti | Bütün dolumlar | 28,23 ve 0,79 |
| Genel sekmesi günlük ve km maliyeti | Son dolum hariç | 20,32 ve 0,57 |

Farkımız: genel ortalamada yalnız tam depodan tam depoya aralıklar sayılır. Son dolum kısmi ise Drivvo'nun değeri bizimkinden biraz farklı görünür.
