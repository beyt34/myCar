using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using MyCar.Api.Data;

namespace MyCar.Tests;

public sealed class BackupsTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("mycar-test-").FullName;
    private readonly Clock _clock = new() { Now = new(2027, 1, 15, 9, 0, 0, TimeSpan.Zero) };
    private readonly Backups _backups;

    public BackupsTests() => _backups = new Backups(BackupFolder, _clock, NullLogger<Backups>.Instance);

    private string BackupFolder => Path.Combine(_folder, "backups");

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now { get; set; }
        public override DateTimeOffset GetUtcNow() => Now;
        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
    }

    private AppDb NewDb()
    {
        var db = new AppDb(new DbContextOptionsBuilder<AppDb>().UseSqlite($"Data Source={Path.Combine(_folder, "mycar.db")};Pooling=False").Options);
        db.Database.Migrate();
        return db;
    }

    private void Touch(string name) => File.WriteAllText(Path.Combine(BackupFolder, name), "");

    private string[] Names() => [.. Directory.GetFiles(BackupFolder).Select(f => Path.GetFileName(f)).Order()];

    [Fact]
    public void Backups_of_last_30_days_are_kept()
    {
        Directory.CreateDirectory(BackupFolder);
        string[] old = ["mycar-backup-2026-12-15-2102.db", "mycar-backup-2026-12-16.db"];
        string[] kept = ["mycar-backup-2026-12-17-0900.db", "mycar-backup-2026-12-17.db", "mycar-backup-2027-01-14.db"];
        string[] others = ["mycar-backup-elle.db", "notlar.txt", "other-2026-01-01.db"];
        foreach (var name in (string[])[.. old, .. kept, .. others]) Touch(name);

        using var db = NewDb();
        _backups.SaveToday(db);

        Assert.Equal([.. ((string[])[.. kept, .. others, "mycar-backup-2027-01-15.db"]).Order()], Names());
    }

    [Fact]
    public void Old_backups_stay_when_new_one_fails()
    {
        Directory.CreateDirectory(BackupFolder);
        Touch("mycar-backup-2026-12-01.db");
        // Aynı adlı klasör yedeğin yazılmasını engeller.
        Directory.CreateDirectory(Path.Combine(BackupFolder, "mycar-backup-2027-01-15.db"));

        using var db = NewDb();
        _backups.SaveToday(db);

        Assert.Equal(["mycar-backup-2026-12-01.db"], Names());
    }

    [Theory]
    [InlineData("2027-01-14 20:01", "2027-01-15 19:59", false)]
    [InlineData("2027-01-14 20:01", "2027-01-15 20:00", true)]
    [InlineData("2027-01-15 20:00", "2027-01-15 23:59", false)]
    [InlineData("2027-01-15 20:00", "2027-01-16 09:00", false)]
    // Bilgisayar 20.00'de kapalıydı: sabah açılınca alınır, akşam yenilenir.
    [InlineData("2027-01-13 20:00", "2027-01-15 09:00", true)]
    [InlineData("2027-01-15 09:00", "2027-01-15 19:59", false)]
    [InlineData("2027-01-15 09:00", "2027-01-15 20:00", true)]
    public void Backup_is_due_every_day_at_20(string taken, string now, bool due)
    {
        Directory.CreateDirectory(BackupFolder);
        var time = DateTime.Parse(taken, CultureInfo.InvariantCulture);
        var name = $"mycar-backup-{time:yyyy-MM-dd}.db";
        Touch(name);
        File.SetLastWriteTime(Path.Combine(BackupFolder, name), time);
        _clock.Now = new(DateTime.Parse(now, CultureInfo.InvariantCulture), TimeSpan.Zero);

        Assert.Equal(due, _backups.IsDue);
    }

    [Fact]
    public void Backup_before_publish_does_not_replace_daily_backup()
    {
        Assert.True(_backups.IsDue);
        Directory.CreateDirectory(BackupFolder);
        Touch("mycar-backup-2027-01-15-0855.db");
        File.SetLastWriteTime(Path.Combine(BackupFolder, "mycar-backup-2027-01-15-0855.db"), new(2027, 1, 15, 8, 55, 0));
        Assert.True(_backups.IsDue);
    }

    [Fact]
    public async Task Due_backup_is_taken_when_app_starts()
    {
        using (NewDb()) { }
        using var services = new ServiceCollection().AddScoped(_ => NewDb()).BuildServiceProvider();
        using var daily = new DailyBackup(_backups, services.GetRequiredService<IServiceScopeFactory>(), TimeProvider.System);

        await daily.StartAsync(CancellationToken.None);
        for (var i = 0; i < 100 && !File.Exists(Path.Combine(BackupFolder, "mycar-backup-2027-01-15.db")); i++) await Task.Delay(50);
        await daily.StopAsync(CancellationToken.None);

        Assert.Equal(["mycar-backup-2027-01-15.db"], Names());
    }
}
