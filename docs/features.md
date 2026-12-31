# Drivvo özellikleri ve yol haritası taslağı

Kaynak: web.drivvo.com ekranları, 29.12.2026, ücretsiz hesap.

**Karar (29.12.2026):** Önce yakıt, sonra bakım. Yakıtta önerilen üç ekleme 30.12.2026'da yapıldı. Bakımın önerilen ilk kapsamı onaylandı ve 30.12.2026'da yapıldı. 3. bölüm henüz öneri; konuşulacak.

## 1. Yakıt

| Özellik | Drivvo | Bizde | Öneri |
|---|---|---|---|
| Tarih, saat, km, fiyat / toplam / litre, tam depo, istasyon, not | Var | Var | |
| Özet, aylık gider, tüketim ve fiyat grafikleri, dönem filtresi | Var | Var | |
| CSV dışa aktarma, liste görünümü | Ücretli | Var | |
| "Önceki yakıt alımını kaçırdım" işareti | Var | Var | |
| Yakıt alma rutini: iki dolum arası km, sıklık, tahmini menzil, aylık tahmin | Var | Var | |
| Sonraki dolum tahmini (km ve tarih) | Var | Var | |
| İstasyonun ortalamaya göre ucuz ya da pahalı olması | Var | Var, aynı aylar karşılaştırılır (aşağıdaki not) | |
| Geçmişte arama | Var | Yok | İstasyon ve not dolunca işe yarar; sonra. |
| Fiş ve dosya ekleme | Ücretli | Yok | Mobille birlikte konuşulur. |
| İndirim, ödeme yöntemi, neden, sürücü | Var | Yok | Gerek yok. |
| İkinci yakıt, iki depo, gaz yakıt | Var | Yok | LPG'li araç olursa. |

Drivvo'nun rutin hesapları (bizim kurallarımız [notes.md](notes.md) içinde):
- İki dolum arası: toplam km / (dolum sayısı - 1). Sıklık: ilk ve son dolum arasındaki gün / (dolum sayısı - 1).
- Tahmini menzil: depo kapasitesi / ortalama tüketim × 100. Örnek: 50 L / 8 × 100 = 625 km.
- Aylık tahmin: Yakıt sekmesindeki günlük maliyet (bütün dolumlar) × 30. Bu, bütün dönemin ortalamasıdır; son ayların fiyatını yansıtmaz.

İstasyon karşılaştırması: Drivvo bütün dönemin ortalama fiyatlarını yan yana koyuyor. Litre fiyatı yıllar içinde çok değiştiği için, dolumların hangi yıla denk geldiği istasyon farkı gibi görünebilir. Bizde karşılaştırma aynı aylardaki fiyatlarla yapılır.

## 2. Bakım

**Bakım kaydı (Drivvo):** tarih, saat, km, başlık, bir ya da birden çok bakım kalemi, her kalemin tutarı ve toplam, indirim, taksit, servis yeri, sürücü, ödeme yöntemi, dosya (ücretli), not.

**Kalemler:** 38 kalemlik liste ve "yeni ekle". Sık kullanılanlar: yağ değişimi, yağ / hava / kabin / yakıt filtresi, fren balatası, fren yağı, akü, lastik değişimi, yeni lastik, rot, balans, silecek, klima, muayene, işçilik.

**Hatırlatma (Drivvo):** bir bakım ya da gider türü için, tek seferlik ya da tekrarlı; km, süre ya da ikisi birden. 500 km ve 30 gün kala gösterilir (ayarlanabilir). Hazır öneriler: yağ değişimi, periyodik bakım, lastik rotasyonu, sigorta, vergi, ruhsat.

**İlk kapsam (30.12.2026'da yapıldı):**
1. Bakım kaydı: tarih, km, birden çok kalem ve tutarı, servis yeri, not. Kısa hazır liste ve kendi kalemini ekleme.
2. Yakıt ve bakım kayıtları ayrı sayfalarda. İlk sürümdeki ortak geçmiş listesi 30.12.2026'da kaldırıldı.
3. Tekrarlı hatırlatma: "15.000 km ya da 12 ay, hangisi önce gelirse". Son kayda göre kendiliğinden ilerler, Yakıt sayfasının üstünde görünür.
4. Raporda yakıt ve bakım payı, bakım dahil km başına maliyet.

Dışarıda kalanlar: indirim, taksit, sürücü, ödeme yöntemi. Bildirim, uygulama kapalıyken gelemeyeceği için mobil sürümün işidir.

## 3. Sonra ya da gerek yok

| Özellik | Drivvo | Öneri |
|---|---|---|
| Gider: vergi, otopark, geçiş ücreti, yıkama, ceza, finansman | Var | Bakımdan sonra. Bakımla aynı yapıyı kullanır. |
| Km okuma (dolum olmadan km girme) | Var | Hatırlatmalar için gerekirse. |
| Araçta şasi no, alış ve satış fiyatı | Var | İsteğe bağlı. |
| Gelir | Var | Gerek yok. |
| Rota ve yolculuk kaydı | Var | Gerek yok. |
| Kontrol listesi | Yalnız filo planı | Gerek yok. |
| Kullanıcı, sürücü, yetki profilleri | Var, davet ücretli | Gerek yok. |
| Birim, dil, para birimi ayarları | Var | Gerek yok. |
