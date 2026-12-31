using System.Globalization;

namespace MyCar.Api.Data;

/// <summary>Yedek klasörü. Günde bir yedek alınır, son 30 günün yedekleri saklanır.</summary>
public sealed class Backups(string folder, TimeProvider clock, ILogger<Backups> logger)
{
    private const string Prefix = "mycar-backup-";
    private const string DayFormat = "yyyy-MM-dd";
    private const int KeepDays = 30;
    private const int DailyHour = 20;

    /// <summary>Son 20.00'den bu yana günlük yedek alınmadıysa true. O saatte bilgisayar kapalıysa açılınca da true olur.</summary>
    public bool IsDue
    {
        get
        {
            var now = clock.GetLocalNow().DateTime;
            var last = now.Date.AddHours(DailyHour);
            if (last > now) last = last.AddDays(-1);
            // Adında saat de olan yedekler publish ve şema değişikliği öncesine aittir, günlük yedeğin yerini tutmaz.
            return !Directory.Exists(folder)
                || !Directory.GetFiles(folder, $"{Prefix}????-??-??.db").Any(f => File.GetLastWriteTime(f) >= last);
        }
    }

    public DateTime? Latest => Directory.Exists(folder) ? Files().Select(f => (DateTime?)File.GetLastWriteTime(f)).Max() : null;

    /// <summary>Günün yedeğini alır ve eskileri siler. Hata siteyi durdurmaz, günlüğe yazılır.</summary>
    public void SaveToday(AppDb db)
    {
        try
        {
            Save(db, DayFormat);
            // Yeni yedek alınamadıysa buraya gelinmez ve eskiler silinmez.
            DeleteOld();
        }
        catch (Exception e)
        {
            logger.LogError(e, "Yedek alınamadı: {Folder}", folder);
        }
    }

    public void SaveBeforeMigration(AppDb db) => Save(db, $"{DayFormat}-HHmm");

    private void Save(AppDb db, string nameFormat)
    {
        // OneDrive yarım dosyayı yüklemesin diye kopya önce geçici klasörde tamamlanır.
        var copy = Path.Combine(Path.GetTempPath(), $"{Prefix}{Guid.NewGuid():N}.db");
        try
        {
            db.BackupTo(copy);
            Directory.CreateDirectory(folder);
            File.Copy(copy, FileFor(nameFormat), overwrite: true);
        }
        finally
        {
            File.Delete(copy);
        }
    }

    private void DeleteOld()
    {
        var oldest = DateOnly.FromDateTime(clock.GetLocalNow().DateTime).AddDays(1 - KeepDays);
        foreach (var file in Files())
        {
            var name = Path.GetFileName(file.AsSpan())[Prefix.Length..];
            if (name.Length >= DayFormat.Length
                && DateOnly.TryParseExact(name[..DayFormat.Length], DayFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var day)
                && day < oldest)
                File.Delete(file);
        }
    }

    private string[] Files() => Directory.GetFiles(folder, $"{Prefix}*.db");

    private string FileFor(string nameFormat) =>
        Path.Combine(folder, $"{Prefix}{clock.GetLocalNow().ToString(nameFormat, CultureInfo.InvariantCulture)}.db");
}

/// <summary>Günün yedeğini 20.00'den sonraki beş dakika içinde alır. Bilgisayar o saatte kapalı ya da uykudaysa açılınca alınır.</summary>
public sealed class DailyBackup(Backups backups, IServiceScopeFactory scopes, TimeProvider clock) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(5), clock);
        do
        {
            if (!backups.IsDue) continue;
            using var scope = scopes.CreateScope();
            backups.SaveToday(scope.ServiceProvider.GetRequiredService<AppDb>());
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
