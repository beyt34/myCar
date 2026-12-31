using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using MyCar.Api.Data;
using MyCar.Api.Features;

namespace MyCar.Tests;

public sealed class ApiTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"mycar-test-{Guid.NewGuid():N}");
    private string BackupFolder => Path.Combine(_folder, "backups");
    private readonly WebApplicationFactory<Program> _factory;
    private readonly HttpClient _http;

    public ApiTests()
    {
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b => b.UseSetting("DataFolder", _folder).UseSetting("BackupFolder", BackupFolder));
        _http = _factory.CreateClient();
    }

    public void Dispose()
    {
        _factory.Dispose();
        SqliteConnection.ClearAllPools();
        Directory.Delete(_folder, recursive: true);
    }

    private const string FirstFour = """
        Tarih;Km;Tutar;Litre
        27.03.2021;4120;296,06;39,370
        09.04.2021;4655;320,84;42,160
        24.04.2021;5030;216,22;28,525
        06.05.2021;5585;324,34;41,905
        """;

    /// <summary>Depo kapasitesi kesin sınır değildir: ilk dolumlardan biri 42 litreyi aşar ve yine kabul edilir.</summary>
    private async Task<int> AddVehicle()
    {
        var response = await _http.PostAsJsonAsync("/api/vehicles", new { name = "Deneme", make = "Örnek", year = 2020, tankCapacity = 42, fuelType = "Benzin" });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<Vehicle>())!.Id;
    }

    private static object Fill(string date, int km, decimal price = 50, decimal liters = 20, decimal? total = null, bool missed = false) => new
    {
        date, odometer = km, fuelType = "Benzin", unitPrice = price, totalCost = total ?? price * liters, liters, isFullTank = true, missedPrevious = missed, station = " Aytemiz ", note = "",
    };

    private async Task<ImportResult> Import(int id, string csv, bool commit)
    {
        var response = await _http.PostAsJsonAsync($"/api/vehicles/{id}/import", new { csv, commit });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<ImportResult>())!;
    }

    private static async Task<string> ErrorOf(HttpResponseMessage response, string field)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        return json.GetProperty("errors").GetProperty(field)[0].GetString()!;
    }

    [Fact]
    public async Task Fillup_is_created_updated_and_deleted()
    {
        var id = await AddVehicle();
        (await _http.PostAsJsonAsync($"/api/vehicles/{id}/fillups", Fill("2026-12-01T10:00", 1000))).EnsureSuccessStatusCode();
        (await _http.PostAsJsonAsync($"/api/vehicles/{id}/fillups", Fill("2026-12-10T10:00", 1250))).EnsureSuccessStatusCode();

        var history = (await _http.GetFromJsonAsync<History>($"/api/vehicles/{id}/fillups"))!;
        Assert.Equal([1250, 1000], history.Items.Select(i => i.Odometer));
        Assert.Equal(8m, history.Items[1].Consumption);
        Assert.Equal(250, history.Items[0].Distance);
        Assert.Equal("Aytemiz", history.Items[0].Station);
        Assert.Equal(1500, history.Next!.Odometer);

        var last = history.Items[0].Id;
        (await _http.PutAsJsonAsync($"/api/fillups/{last}", Fill("2026-12-10T10:00", 1500))).EnsureSuccessStatusCode();
        history = (await _http.GetFromJsonAsync<History>($"/api/vehicles/{id}/fillups"))!;
        Assert.Equal(4m, history.Items[1].Consumption);

        (await _http.PutAsJsonAsync($"/api/fillups/{last}", Fill("2026-12-10T10:00", 1500, missed: true))).EnsureSuccessStatusCode();
        history = (await _http.GetFromJsonAsync<History>($"/api/vehicles/{id}/fillups"))!;
        Assert.True(history.Items[0].MissedPrevious);
        Assert.Null(history.Items[1].Consumption);

        Assert.Equal(HttpStatusCode.NoContent, (await _http.DeleteAsync($"/api/fillups/{last}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _http.DeleteAsync($"/api/fillups/{last}")).StatusCode);
    }

    [Fact]
    public async Task Invalid_fillup_is_rejected_with_field_name()
    {
        var id = await AddVehicle();
        var url = $"/api/vehicles/{id}/fillups";
        (await _http.PostAsJsonAsync(url, Fill("2026-12-10T10:00", 1000))).EnsureSuccessStatusCode();

        Assert.Contains("10.12.2026 tarihli dolumda km 1.000", await ErrorOf(await _http.PostAsJsonAsync(url, Fill("2026-12-11T10:00", 900)), "odometer"));
        Assert.Contains("büyük olamaz", await ErrorOf(await _http.PostAsJsonAsync(url, Fill("2026-12-09T10:00", 1100)), "odometer"));
        Assert.Contains("ileri bir gün", await ErrorOf(await _http.PostAsJsonAsync(url, Fill("2999-01-01T10:00", 1100)), "date"));
        Assert.Contains("uyuşmuyor", await ErrorOf(await _http.PostAsJsonAsync(url, Fill("2026-12-11T10:00", 1100, total: 5000)), "totalCost"));
        Assert.Contains("Yıl", await ErrorOf(await _http.PostAsJsonAsync("/api/vehicles", new { name = "Deneme", fuelType = "Benzin", year = 2999 }), "year"));
        Assert.Single((await _http.GetFromJsonAsync<History>(url))!.Items);
    }

    [Fact]
    public async Task Import_previews_then_writes_then_skips_duplicates()
    {
        var id = await AddVehicle();

        var preview = await Import(id, FirstFour, commit: false);
        Assert.False(preview.Committed);
        Assert.Equal(4, preview.NewCount);
        Assert.Equal(1465, preview.After!.Km);
        Assert.Empty((await _http.GetFromJsonAsync<History>($"/api/vehicles/{id}/fillups"))!.Items);

        Assert.True((await Import(id, FirstFour, commit: true)).Committed);
        var again = await Import(id, FirstFour, commit: true);
        Assert.False(again.Committed);
        Assert.Equal(4, again.DuplicateCount);
        Assert.Equal(4, again.After!.Count);

        var report = (await _http.GetFromJsonAsync<Report>($"/api/vehicles/{id}/report?from=2021-04-01&to=2021-04-30"))!;
        Assert.Equal(537.06m, report.TotalCost);
        // 42 L depo ve 70,685 L / 910 km tüketim.
        Assert.Equal(541m, Math.Round(report.Routine!.Range!.Value));
    }

    [Fact]
    public async Task Nothing_is_imported_when_any_row_is_invalid()
    {
        var id = await AddVehicle();
        var result = await Import(id, FirstFour + "\n07.05.2021;5400;250;32", commit: true);
        Assert.False(result.Committed);
        Assert.Contains(result.Rows, r => r is { Line: 6, Status: "error" });
        Assert.Empty((await _http.GetFromJsonAsync<History>($"/api/vehicles/{id}/fillups"))!.Items);
    }

    [Fact]
    public async Task Fillup_with_changed_liters_is_not_imported_twice()
    {
        var id = await AddVehicle();
        await Import(id, FirstFour, commit: true);
        var result = await Import(id, FirstFour.Replace("42,160", "42,610"), commit: true);
        Assert.False(result.Committed);
        Assert.Equal(3, result.DuplicateCount);
        Assert.Contains("42,16 litrelik kayıt var", Assert.Single(result.Rows, r => r.Status == "error").Message);
    }

    [Fact]
    public async Task Extra_fillup_on_same_day_and_odometer_is_imported()
    {
        var id = await AddVehicle();
        await Import(id, FirstFour, commit: true);
        var result = await Import(id, FirstFour + "\n06.05.2021;5585;31;4", commit: true);
        Assert.True(result.Committed);
        Assert.Equal(1, result.NewCount);
        Assert.Equal(4, result.DuplicateCount);
    }

    [Fact]
    public async Task Fillup_can_share_day_with_record_of_unknown_time()
    {
        var id = await AddVehicle();
        await Import(id, FirstFour, commit: true);
        var url = $"/api/vehicles/{id}/fillups";
        (await _http.PostAsJsonAsync(url, Fill("2021-05-06T09:00", 5300))).EnsureSuccessStatusCode();
        Assert.Contains("küçük olamaz", await ErrorOf(await _http.PostAsJsonAsync(url, Fill("2021-05-06T10:00", 5200)), "odometer"));
    }

    [Fact]
    public async Task Exported_file_imports_unchanged_into_another_vehicle()
    {
        var first = await AddVehicle();
        await Import(first, FirstFour, commit: true);
        var csv = await _http.GetStringAsync($"/api/vehicles/{first}/export.csv");

        var result = await Import(await AddVehicle(), csv, commit: true);
        Assert.True(result.Committed);
        Assert.Equal(1157.46m, result.After!.TotalCost);
    }

    [Fact]
    public async Task Backup_is_a_readable_database()
    {
        var id = await AddVehicle();
        await Import(id, FirstFour, commit: true);
        var path = Path.Combine(_folder, "backup.db");
        await File.WriteAllBytesAsync(path, await _http.GetByteArrayAsync("/api/backup"));

        await using var db = new SqliteConnection($"Data Source={path};Pooling=False");
        await db.OpenAsync();
        var command = db.CreateCommand();
        command.CommandText = "select count(*) from Fillups";
        Assert.Equal(4L, await command.ExecuteScalarAsync());
    }

    [Fact]
    public async Task Backup_is_taken_before_schema_changes()
    {
        var folder = Directory.CreateDirectory(Path.Combine(_folder, "old")).FullName;
        var options = new DbContextOptionsBuilder<AppDb>().UseSqlite($"Data Source={Path.Combine(folder, "mycar.db")};Pooling=False").Options;
        await using (var old = new AppDb(options)) await old.GetService<IMigrator>().MigrateAsync("AddMissedPrevious");

        // Adında saat de olan yedek şema değişikliğinden öncekidir; günlük yedekte yalnız tarih vardır.
        string[] Backups() => Directory.GetFiles(BackupFolder, "mycar-backup-????-??-??-????.db");
        async Task Start()
        {
            await using var factory = _factory.WithWebHostBuilder(b => b.UseSetting("DataFolder", folder));
            (await factory.CreateClient().GetAsync("/api/vehicles")).EnsureSuccessStatusCode();
        }

        await Start();
        await using (var backup = new AppDb(new DbContextOptionsBuilder<AppDb>().UseSqlite($"Data Source={Assert.Single(Backups())};Pooling=False").Options))
            Assert.Contains(await backup.Database.GetPendingMigrationsAsync(), m => m.EndsWith("_AddServices"));

        File.Delete(Backups()[0]);
        await Start();
        Assert.Empty(Backups());
    }

    [Fact]
    public async Task Backup_of_the_day_is_taken_when_app_starts()
    {
        JsonElement date = default;
        for (var i = 0; i < 100 && date.ValueKind != JsonValueKind.String; i++)
        {
            await Task.Delay(50);
            date = (await _http.GetFromJsonAsync<JsonElement>("/api/backup/latest")).GetProperty("date");
        }
        Assert.Equal(DateTime.Now, date.GetDateTime(), TimeSpan.FromMinutes(1));
    }

    [Fact]
    public async Task App_works_even_if_backup_fails()
    {
        // Klasörün yerinde aynı adlı bir dosya varsa yedek yazılamaz.
        var blocked = Path.Combine(_folder, "blocked");
        await File.WriteAllTextAsync(blocked, "");
        await using var factory = _factory.WithWebHostBuilder(b => b.UseSetting("BackupFolder", blocked));
        var http = factory.CreateClient();
        (await http.PostAsJsonAsync("/api/vehicles", new { name = "Deneme", fuelType = "Benzin" })).EnsureSuccessStatusCode();
        Assert.Single((await http.GetFromJsonAsync<Vehicle[]>("/api/vehicles"))!);
        Assert.Equal(JsonValueKind.Null, (await http.GetFromJsonAsync<JsonElement>("/api/backup/latest")).GetProperty("date").ValueKind);
    }

    [Fact]
    public async Task Vehicle_with_fillups_cannot_be_deleted()
    {
        var id = await AddVehicle();
        await Import(id, FirstFour, commit: true);
        Assert.Equal(HttpStatusCode.Conflict, (await _http.DeleteAsync($"/api/vehicles/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await _http.DeleteAsync($"/api/vehicles/{await AddVehicle()}")).StatusCode);
    }

    private static object Service(string date, int km, params (string? Name, decimal Cost)[] items) => new
    {
        date, odometer = km, place = " Yetkili servis ", note = "", items = items.Select(i => new { name = i.Name, cost = i.Cost }),
    };

    private async Task<ServiceHistory> Services(int id) => (await _http.GetFromJsonAsync<ServiceHistory>($"/api/vehicles/{id}/services"))!;

    [Fact]
    public async Task Service_is_created_updated_and_deleted()
    {
        var id = await AddVehicle();
        await Import(id, FirstFour, commit: true);
        var url = $"/api/vehicles/{id}/services";
        (await _http.PostAsJsonAsync(url, Service("2021-05-12", 5700, ("  Yağ   değişimi ", 3000), ("Kaporta", 0)))).EnsureSuccessStatusCode();

        var history = await Services(id);
        var entry = Assert.Single(history.Items);
        Assert.Equal(["Yağ değişimi", "Kaporta"], entry.Items.Select(i => i.Name));
        Assert.Equal(3000m, entry.TotalCost);
        Assert.Equal("Yetkili servis", entry.Place);
        Assert.Equal(5700, history.Current!.Odometer);
        Assert.Contains("Kaporta", history.ItemNames);
        Assert.Single(history.ItemNames, "Yağ değişimi");

        (await _http.PutAsJsonAsync($"/api/services/{entry.Id}", Service("2021-05-12", 5700, ("Yağ değişimi", 3500.5m)))).EnsureSuccessStatusCode();
        entry = Assert.Single((await Services(id)).Items);
        Assert.Equal(3500.5m, Assert.Single(entry.Items).Cost);
        Assert.Equal(3500.5m, (await _http.GetFromJsonAsync<Report>($"/api/vehicles/{id}/report"))!.ServiceCost);

        Assert.Equal(HttpStatusCode.NoContent, (await _http.DeleteAsync($"/api/services/{entry.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _http.DeleteAsync($"/api/services/{entry.Id}")).StatusCode);
        history = await Services(id);
        Assert.Empty(history.Items);
        Assert.DoesNotContain("Kaporta", history.ItemNames);
    }

    [Fact]
    public async Task Invalid_service_is_rejected_with_field_name()
    {
        var id = await AddVehicle();
        await Import(id, FirstFour, commit: true);
        var url = $"/api/vehicles/{id}/services";
        Assert.Contains("24.04.2021 tarihli dolumda km 5.030", await ErrorOf(await _http.PostAsJsonAsync(url, Service("2021-04-28", 4900, ("Akü", 1))), "odometer"));
        Assert.Contains("En az bir", await ErrorOf(await _http.PostAsJsonAsync(url, Service("2021-04-28", 5100)), "items"));
        Assert.Contains("2. kalemin adını", await ErrorOf(await _http.PostAsJsonAsync(url, Service("2021-04-28", 5100, ("Akü", 1), (" ", 1))), "items"));
        Assert.Contains("eksi", await ErrorOf(await _http.PostAsJsonAsync(url, Service("2021-04-28", 5100, ("Akü", -1))), "items"));
        Assert.Contains("ileri bir gün", await ErrorOf(await _http.PostAsJsonAsync(url, Service("2999-07-01", 5100, ("Akü", 1))), "date"));

        // Dolumun km'si de bakım kaydıyla karşılaştırılır.
        (await _http.PostAsJsonAsync(url, Service("2021-05-20", 6100, ("Akü", 1)))).EnsureSuccessStatusCode();
        Assert.Contains("20.05.2021 tarihli bakımda km 6.100", await ErrorOf(await _http.PostAsJsonAsync($"/api/vehicles/{id}/fillups", Fill("2021-05-24T10:00", 6000)), "odometer"));
        var import = await Import(id, FirstFour + "\n24.05.2021;6000;240;30", commit: true);
        Assert.Contains("bakımda km 6.100", Assert.Single(import.Rows, r => r.Status == "error").Message);
    }

    [Fact]
    public async Task Reminder_advances_with_service_record()
    {
        var id = await AddVehicle();
        await Import(id, FirstFour, commit: true);
        var url = $"/api/vehicles/{id}/reminders";
        object Reminder(string name, int? km, int? months, string? date = null, int? baseKm = null) =>
            new { itemName = name, everyKm = km, everyMonths = months, baseDate = date, baseOdometer = baseKm };

        Assert.Contains("en az birini", await ErrorOf(await _http.PostAsJsonAsync(url, Reminder("Yağ değişimi", null, null)), "everyKm"));
        Assert.Contains("Son yapıldığı km", await ErrorOf(await _http.PostAsJsonAsync(url, Reminder("Yağ değişimi", 10000, null)), "baseOdometer"));
        Assert.Contains("Son yapıldığı tarih", await ErrorOf(await _http.PostAsJsonAsync(url, Reminder("Yağ değişimi", null, 12)), "baseDate"));
        Assert.Contains("5.585", await ErrorOf(await _http.PostAsJsonAsync(url, Reminder("Yağ değişimi", 10000, null, baseKm: 5586)), "baseOdometer"));
        Assert.Contains("240", await ErrorOf(await _http.PostAsJsonAsync(url, Reminder("Yağ değişimi", null, 999999, "2021-03-27")), "everyMonths"));

        // Tarihi verilen km komşu kayıtlarla karşılaştırılır; son kayıttan sonra yapılan işin km'si daha büyük olabilir.
        Assert.Contains("24.04.2021 tarihli dolumda km 5.030", await ErrorOf(await _http.PostAsJsonAsync(url, Reminder("Akü", 10000, null, "2021-04-15", 5200)), "baseOdometer"));
        (await _http.PostAsJsonAsync(url, Reminder("Akü", 10000, null, "2021-05-10", 5680))).EnsureSuccessStatusCode();
        var battery = Assert.Single((await Services(id)).Reminders);
        Assert.Equal((15680, 10000), (battery.DueOdometer, battery.RemainingKm));
        (await _http.DeleteAsync($"/api/reminders/{battery.Id}")).EnsureSuccessStatusCode();

        (await _http.PostAsJsonAsync(url, Reminder("Yağ değişimi", 5000, 12, "2021-03-27", 0))).EnsureSuccessStatusCode();
        Assert.Contains("zaten var", await ErrorOf(await _http.PostAsJsonAsync(url, Reminder("yağ değişimi", 5000, null, baseKm: 0)), "itemName"));
        var reminder = Assert.Single((await Services(id)).Reminders);
        Assert.Equal("due", reminder.Status);
        Assert.Equal(-585, reminder.RemainingKm);

        (await _http.PostAsJsonAsync($"/api/vehicles/{id}/services", Service("2021-05-12", 5700, ("Yağ Değişimi", 3000)))).EnsureSuccessStatusCode();
        reminder = Assert.Single((await Services(id)).Reminders);
        Assert.Equal(10700, reminder.DueOdometer);

        // Kaydı olan kalemde başlangıç istenmez; girilirse tarihi ve km'si birlikte istenir.
        var edit = $"/api/reminders/{reminder.Id}";
        Assert.Contains("km'yi de gir", await ErrorOf(await _http.PutAsJsonAsync(edit, Reminder("Yağ değişimi", 5000, 12, "2021-05-25")), "baseOdometer"));
        Assert.Contains("tarihi de gir", await ErrorOf(await _http.PutAsJsonAsync(edit, Reminder("Yağ değişimi", 5000, 12, baseKm: 5650)), "baseDate"));
        (await _http.PutAsJsonAsync($"/api/reminders/{reminder.Id}", Reminder("Yağ değişimi", 2000, null))).EnsureSuccessStatusCode();
        reminder = Assert.Single((await Services(id)).Reminders);
        Assert.Equal(7700, reminder.DueOdometer);
        Assert.Null(reminder.DueDate);
        Assert.Equal(HttpStatusCode.NoContent, (await _http.DeleteAsync($"/api/reminders/{reminder.Id}")).StatusCode);
    }

    [Fact]
    public async Task Vehicle_with_services_cannot_be_deleted_reminders_are_deleted_with_vehicle()
    {
        var withService = await AddVehicle();
        (await _http.PostAsJsonAsync($"/api/vehicles/{withService}/services", Service("2021-05-12", 5700, ("Akü", 1)))).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Conflict, (await _http.DeleteAsync($"/api/vehicles/{withService}")).StatusCode);

        var withReminder = await AddVehicle();
        (await _http.PostAsJsonAsync($"/api/vehicles/{withReminder}/reminders", new { itemName = "Muayene", everyMonths = 24, baseDate = "2026-01-01" })).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.NoContent, (await _http.DeleteAsync($"/api/vehicles/{withReminder}")).StatusCode);
    }
}
