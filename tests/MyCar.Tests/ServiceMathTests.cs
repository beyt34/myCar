using MyCar.Api.Data;
using MyCar.Api.Features;
using static MyCar.Tests.Samples;

namespace MyCar.Tests;

public class ServiceMathTests
{
    private static readonly DateTime Today = new(2026, 12, 30, 14, 0, 0);

    private static Service Serve(string date, int km, params (string Name, decimal Cost)[] items) => new()
    {
        Date = DateTime.Parse(date), Odometer = km, Items = [.. items.Select(i => new ServiceItem { Name = i.Name, Cost = i.Cost })],
    };

    /// <summary>90 günde 2250 km: günde 25 km. Son km 130.000, 20.12.2026.</summary>
    private static List<Fillup> TwentyFiveKmPerDay() => [Fill("2026-09-21", 127750, 40, 2000), Fill("2026-12-20", 130000, 40, 2000)];

    private static ReminderStatus Status(Reminder reminder, List<Service>? services = null, List<Fillup>? fillups = null) =>
        Assert.Single(ServiceMath.Reminders([reminder], services ?? [], fillups ?? TwentyFiveKmPerDay(), Today));

    [Fact]
    public void Expected_date_is_earlier_of_distance_and_time()
    {
        List<Service> services = [Serve("2026-06-01", 116500, ("Yağ değişimi", 3000), ("Yağ filtresi", 500))];
        var byKm = Status(new() { ItemName = "Yağ değişimi", EveryKm = 15000, EveryMonths = 12 }, services);
        Assert.Equal(131500, byKm.DueOdometer);
        Assert.Equal(1500, byKm.RemainingKm);
        Assert.Equal(new DateTime(2027, 6, 1), byKm.DueDate);
        // 1500 km günde 25 km ile 60 gün.
        Assert.Equal(new DateTime(2027, 2, 18), byKm.ExpectedDate);
        Assert.Equal("ok", byKm.Status);

        var byDate = Status(new() { ItemName = "Yağ değişimi", EveryKm = 30000, EveryMonths = 12 }, services);
        Assert.Equal(new DateTime(2027, 6, 1), byDate.ExpectedDate);
    }

    [Fact]
    public void Latest_service_advances_reminder()
    {
        Reminder reminder = new() { ItemName = "yağ DEĞİŞİMİ", EveryKm = 10000, EveryMonths = 12, BaseDate = new(2025, 2, 3), BaseOdometer = 90000 };
        Assert.Equal("due", Status(reminder).Status);

        var after = Status(reminder, [Serve("2025-06-01", 99000, ("Yağ Değişimi", 1)), Serve("2026-10-01", 128000, ("Yağ Değişimi", 1)), Serve("2026-12-01", 128700, ("Akü", 1))]);
        Assert.Equal(128000, after.LastOdometer);
        Assert.Equal(new DateTime(2026, 10, 1), after.LastDate);
        Assert.Equal("ok", after.Status);

        // Elle girilen başlangıç, eklenen eski kayıttan geçse o geçerlidir.
        Assert.Equal(90000, Status(reminder, [Serve("2024-01-01", 70000, ("Yağ değişimi", 1))]).LastOdometer);
    }

    [Fact]
    public void Last_service_date_and_odometer_come_from_same_record()
    {
        // Yanlış girilmiş büyük km, daha geç tarihli bakım kaydına karışmaz.
        var after = Status(
            new() { ItemName = "Yağ değişimi", EveryKm = 10000, EveryMonths = 12, BaseDate = new(2026, 2, 6), BaseOdometer = 128000 },
            [Serve("2026-06-18", 118300, ("Yağ değişimi", 1))]);
        Assert.Equal((new DateTime(2026, 6, 18), 128300), (after.LastDate!.Value, after.DueOdometer!.Value));

        // Kayıttan sonra yapılıp elle girilen iş, tarihi ve km'siyle birlikte geçerlidir.
        var manual = Status(
            new() { ItemName = "Yağ değişimi", EveryKm = 10000, EveryMonths = 12, BaseDate = new(2026, 7, 19), BaseOdometer = 121700 },
            [Serve("2025-03-08", 93700, ("Yağ değişimi", 1))]);
        Assert.Equal((new DateTime(2026, 7, 19), 131700), (manual.LastDate!.Value, manual.DueOdometer!.Value));
    }

    [Fact]
    public void Remaining_distance_never_exceeds_interval_when_done_after_last_record()
    {
        var status = Status(new() { ItemName = "Yağ değişimi", EveryKm = 15000, BaseDate = new(2026, 12, 28), BaseOdometer = 130600 });
        Assert.Equal(145600, status.DueOdometer);
        Assert.Equal(15000, status.RemainingKm);
        // Günde 25 km ile 600 gün.
        Assert.Equal(new DateTime(2028, 8, 19), status.ExpectedDate);
    }

    [Theory]
    [InlineData(119500, "soon")] // 500 km ve daha az kaldı
    [InlineData(119501, "ok")]
    [InlineData(119001, "soon")]
    [InlineData(119000, "due")]
    public void Warns_when_odometer_limit_is_near(int baseKm, string expected) =>
        Assert.Equal(expected, Status(new() { ItemName = "Buji", EveryKm = 11000, BaseOdometer = baseKm }).Status);

    [Theory]
    [InlineData("2025-12-30", "due")]
    [InlineData("2025-12-31", "soon")]
    [InlineData("2026-01-29", "soon")]
    [InlineData("2026-01-30", "ok")]
    public void Warns_when_time_is_up(string baseDate, string expected) =>
        Assert.Equal(expected, Status(new() { ItemName = "Muayene", EveryMonths = 12, BaseDate = DateTime.Parse(baseDate) }).Status);

    [Fact]
    public void Short_interval_has_short_warning()
    {
        Assert.Equal("ok", Status(new() { ItemName = "Lastik basıncı", EveryMonths = 1, BaseDate = new(2026, 12, 20) }).Status);
        // Son kayıt bugün; tahmini tarih henüz geçmedi.
        List<Fillup> untilToday = [Fill("2026-10-01", 127750, 40, 2000), Fill("2026-12-30", 130000, 40, 2000)];
        Assert.Equal("ok", Status(new() { ItemName = "Zincir", EveryKm = 1000, BaseOdometer = 129101 }, fillups: untilToday).Status);
        Assert.Equal("soon", Status(new() { ItemName = "Zincir", EveryKm = 1000, BaseOdometer = 129100 }, fillups: untilToday).Status);
    }

    [Fact]
    public void Warns_when_estimated_date_passed_without_recent_records()
    {
        List<Fillup> old = [Fill("2026-06-01", 127750, 40, 2000), Fill("2026-08-30", 130000, 40, 2000)];
        var status = Status(new() { ItemName = "Buji", EveryKm = 20000, BaseOdometer = 112000 }, fillups: old);
        Assert.Equal(2000, status.RemainingKm);
        Assert.Equal("soon", status.Status);
    }

    [Fact]
    public void Reminder_without_last_service_or_odometer_does_not_fail()
    {
        Assert.Equal("unknown", Status(new() { ItemName = "Akü", EveryKm = 10000, EveryMonths = 12 }).Status);
        var noRecords = Status(new() { ItemName = "Akü", EveryKm = 10000, BaseOdometer = 5000 }, fillups: []);
        Assert.Equal("ok", noRecords.Status);
        Assert.Null(noRecords.ExpectedDate);
        Assert.Null(noRecords.RemainingKm);
    }

    [Fact]
    public void Due_reminders_are_listed_first()
    {
        var reminders = ServiceMath.Reminders(
        [
            new() { ItemName = "Bilinmiyor", EveryMonths = 12 },
            new() { ItemName = "Uzak", EveryMonths = 24, BaseDate = new(2026, 12, 1) },
            new() { ItemName = "Yakın", EveryMonths = 12, BaseDate = new(2026, 1, 10) },
            new() { ItemName = "Orta", EveryMonths = 12, BaseDate = new(2026, 12, 1) },
            new() { ItemName = "Geçmiş", EveryMonths = 12, BaseDate = new(2025, 1, 1) },
        ], [], TwentyFiveKmPerDay(), Today);
        Assert.Equal(["Geçmiş", "Yakın", "Orta", "Uzak", "Bilinmiyor"], reminders.Select(r => r.ItemName));
    }

    [Fact]
    public void Report_shows_service_cost_separately_and_in_total()
    {
        List<Service> services = [Serve("2021-04-15", 4800, ("Yağ değişimi", 850), ("İşçilik", 60)), Serve("2021-05-20", 5700, ("Akü", 5000))];
        var april = FuelMath.BuildReport(First4(), new DateOnly(2021, 4, 1), new DateOnly(2021, 4, 30), services: services);
        Assert.Equal(1, april.ServiceCount);
        Assert.Equal(910m, april.ServiceCost);
        // Nisanda 910 km yapıldı; bakım km başına 1 TL ekler.
        Assert.Equal(1m, Math.Round((april.CostPerKmWithService - april.CostPerKm)!.Value, 10));
        Assert.Equal(537.06m, april.TotalCost);

        var all = FuelMath.BuildReport(First4(), services: services);
        Assert.Equal(5910m, all.ServiceCost);

        var onlyService = FuelMath.BuildReport([], services: services);
        Assert.Equal(5910m, onlyService.ServiceCost);
        Assert.Null(onlyService.CostPerKmWithService);
    }
}
