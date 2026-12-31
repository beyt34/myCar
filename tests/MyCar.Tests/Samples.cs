using MyCar.Api.Data;

namespace MyCar.Tests;

/// <summary>Uydurma dolumlar. Testlerdeki beklenen değerler docs/notes.md içindeki kurallardan elle hesaplanır.</summary>
public static class Samples
{
    private static int _id;

    public static Fillup Fill(string date, int km, decimal liters, decimal total, bool full = true, string? station = null, bool missed = false) => new()
    {
        Id = Interlocked.Increment(ref _id),
        Date = DateTime.Parse(date),
        Odometer = km,
        FuelType = "Benzin",
        Liters = liters,
        TotalCost = total,
        UnitPrice = Math.Round(total / liters, 3),
        IsFullTank = full,
        MissedPrevious = missed,
        Station = station,
    };

    /// <summary>Hepsi tam depo. Nisanın iki dolumundan önce martta bir dolum var.</summary>
    public static List<Fillup> First4() =>
    [
        Fill("2021-03-27", 4120, 39.370m, 296.06m),
        Fill("2021-04-09", 4655, 42.160m, 320.84m),
        Fill("2021-04-24", 5030, 28.525m, 216.22m),
        Fill("2021-05-06", 5585, 41.905m, 324.34m),
    ];

    /// <summary>Kısmi dolumlu iki aralık. Son kayıttan sonra depo henüz tam dolmadı.</summary>
    public static List<Fillup> PartialFillups() =>
    [
        Fill("2022-05-28", 71200, 37.285m, 919.46m),
        Fill("2022-06-03", 71380, 12.600m, 315.00m, full: false),
        Fill("2022-06-09", 71775, 33.145m, 831.94m),
        Fill("2022-06-16", 72065, 21.380m, 543.05m, full: false),
        Fill("2022-06-19", 72160, 8.250m, 210.00m, full: false),
        Fill("2022-06-28", 72500, 24.905m, 640.06m),
        Fill("2022-07-12", 72715, 14.260m, 370.00m, full: false),
    ];

    /// <summary>Uzun dönem: ilk dört kayıt, kısmi son kayıt ve aradakilerin yerine geçen tek dolum. Toplam 2890,615 L ve 45.739,60 TL.</summary>
    public static List<Fillup> LongPeriod() =>
    [
        .. First4(),
        // Sıra bilerek bozuk: rapor kayıtları kendisi sıralar.
        Fill("2022-11-19", 40990, 14.230m, 310.00m, full: false),
        Fill("2022-10-30", 40560, 2724.425m, 44272.14m),
    ];
}
