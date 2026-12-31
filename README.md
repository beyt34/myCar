# myCar

Araçların yakıt dolumlarını, bakımlarını ve bakım hatırlatmalarını bu bilgisayarda tutan web uygulaması. .NET 10 API, SQLite ve React.

Adres: **http://arac.localhost**. Uygulama IIS'te çalışır, bilgisayarla birlikte açılır ve yalnız bu bilgisayardan erişilebilir.

## Publish

```powershell
./publish.ps1
```

Testleri çalıştırır, uygulamayı derler ve siteyi yeni sürüme geçirir. Yönetici onayı istemez. Her sürüm `C:\Publish\myCar\versions` altında kendi klasöründedir, son beşi saklanır. Yeni sürüm açılmazsa site önceki sürüme döner. Eski bir sürüme elle dönmek için: `./publish.ps1 -Version <klasör adı>`.

İlk kurulum: önce `./iis-setup.ps1` (bir kez yönetici onayı ister), sonra `./publish.ps1`. Siteyi kaldırmak için `./iis-setup.ps1 -Remove`; kayıtlar yerinde kalır.

Gerekenler: IIS ve Microsoft HttpPlatformHandler modülü, .NET 10 SDK, Node 24, PowerShell 7.4.

## Veri

- Kayıtlar `C:\Publish\myCar\db\mycar.db` dosyasındadır; repoda durmaz. Publish bu klasöre dokunmaz. `C:\Publish\myCar` silinirse kayıtlar da gider; yedekler ayrı klasördedir.
- **Otomatik yedek:** Yedekler OneDrive'ın eşitlediği `Belgeler\DbBackup\myCar` klasörüne yazılır. Uygulama her gün saat 20.00'de `mycar-backup-<tarih>.db` dosyasını, `publish.ps1` her sürüm değişikliğinden önce `mycar-backup-<tarih>-<saat>.db` dosyasını yazar. Bilgisayar 20.00'de kapalıysa günlük yedek açılınca alınır. 30 günden eski yedekler silinir. Son yedeğin zamanı Veri sayfasında görünür.
- **Elle yedek:** Veri sayfasında "Yedeği indir".
- **Yedekten dönme:** Uygulamayı yönetici PowerShell'inde `C:\Windows\System32\inetsrv\appcmd stop apppool myCar` ile durdur. `C:\Publish\myCar\db` klasöründeki `mycar.db`, `mycar.db-wal` ve `mycar.db-shm` dosyalarını başka yere taşı. Yedek dosyasını `mycar.db` adıyla aynı klasöre koy ve aynı komutu `start` ile çalıştır.
- **CSV:** Yalnız dolumları içerir; bakım kayıtları ve hatırlatmalar yedektedir. Dışa aktarılan dosya aynı biçimde geri aktarılabilir. Aynı gün, km ve litreyle kayıtlı dolum ikinci kez eklenmez. Aynı gün ve km'de litresi farklı satır hata verir; kayıtlı dolum uygulamada düzenlenir.

## Geliştirme

Deneme sürümü http://localhost:5249 adresinde açılır ve gerçek kayıtlara dokunmaz; verisi repodaki `db/dev` klasöründedir ve git'e girmez. Gerçek kayıtların kopyasıyla denemek için deneme sürümü kapalıyken:

```powershell
New-Item db/dev -ItemType Directory -Force; Remove-Item db/dev/mycar.db*; Invoke-WebRequest http://arac.localhost/api/backup -OutFile db/dev/mycar.db
```

| İş | Komut |
|---|---|
| API | `dotnet run --project src/MyCar.Api` |
| Arayüz, anlık yenileme | `npm run dev` (`web` klasöründe, API açıkken) |
| Testler | `dotnet test myCar.slnx` |
| Şema değişikliği | `dotnet ef migrations add <Ad> --project src/MyCar.Api -o Data/Migrations` |

Hesap kuralları ve kararlar: [docs/notes.md](docs/notes.md). Kod karşılığı: `src/MyCar.Api/Features/FuelMath.cs` (yakıt, rapor) ve `ServiceMath.cs` (hatırlatma).
