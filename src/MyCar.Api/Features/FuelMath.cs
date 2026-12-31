using MyCar.Api.Data;

namespace MyCar.Api.Features;

/// <summary>Tam depodan tam depoya aralık. Aradaki kısmi dolumların litresi dahildir.</summary>
/// <param name="Fillups">Aralıkta harcanan yakıtın alındığı dolumlar: başlangıç ve aradaki kısmi dolumlar.</param>
public record TankInterval(IReadOnlyList<Fillup> Fillups, Fillup End, int Km, decimal Liters)
{
    public decimal Consumption => Liters / Km * 100;
}

/// <summary>Ardışık iki dolum arası. Aynı km'deki dolumlar tek dolum sayılır.</summary>
/// <param name="Cost">Yolda harcanan yakıtın tutarı: başlangıç km'sindeki dolumlar.</param>
/// <param name="Missed">Arada girilmemiş dolum var; yolda harcanan yakıtın tutarı bilinmez.</param>
public record Leg(Fillup Start, Fillup End, decimal Cost, bool Missed)
{
    public int Km => End.Odometer - Start.Odometer;
    public int Days => (End.Date.Date - Start.Date.Date).Days;
}

public record MonthSummary(
    int Year, int Month, int Count, decimal TotalCost, decimal Liters, int Km, decimal? Consumption, decimal? AveragePrice);

/// <param name="PriceDifference">Aynı ayda diğer istasyonlarda ödenen litre fiyatına göre fark; -0,01 yüzde bir ucuz demektir.</param>
/// <param name="ComparedMonths">Farkın kaç aya dayandığı.</param>
public record StationSummary(
    string? Station, int Count, decimal TotalCost, decimal Liters, decimal AveragePrice, decimal? Consumption,
    decimal? PriceDifference, int ComparedMonths);

/// <param name="Range">Tam depoyla gidilebilecek km. Depo kapasitesi girilmemişse null.</param>
/// <param name="MonthlyCost">Dönemin günlük km'si ve tüketimi, son litre fiyatıyla 30 gün.</param>
public record Routine(decimal KmBetweenFillups, decimal DaysBetweenFillups, decimal? Range, decimal? MonthlyCost);

public record NextFillup(DateTime Date, int Odometer);

public record PricePoint(DateTime Date, decimal UnitPrice);

/// <param name="CostDays">Günlük maliyetin dayandığı gün sayısı. Arada girilmemiş dolum olan yolun günleri sayılmaz.</param>
public record Report(
    int Count, int FullCount, DateTime? FirstDate, DateTime? LastDate,
    decimal TotalCost, decimal Liters, int Km, int Days,
    decimal? AveragePrice, decimal? MinPrice, decimal? MaxPrice, decimal? LastPrice,
    decimal? Consumption, decimal? MinConsumption, decimal? MaxConsumption,
    decimal? CostPerKm, decimal? CostPerDay, int CostDays, decimal? KmPerDay, decimal? CostPerKmAtLastPrice, Routine? Routine,
    int ServiceCount, decimal ServiceCost, decimal? CostPerKmWithService,
    IReadOnlyList<MonthSummary> Months, IReadOnlyList<StationSummary> Stations, IReadOnlyList<PricePoint> Prices);

/// <summary>Bütün hesaplar burada. Kuralların dayanağı: docs/notes.md.</summary>
public static class FuelMath
{
    public static List<Fillup> Sort(IEnumerable<Fillup> fillups) =>
        [.. fillups.OrderBy(f => f.Odometer).ThenBy(f => f.Date).ThenBy(f => f.Id)];

    public static List<TankInterval> Intervals(IReadOnlyList<Fillup> sorted)
    {
        var result = new List<TankInterval>();
        var open = new List<Fillup>();
        var liters = 0m;
        // Aynı km'deki dolumlardan biri işaretliyse aralık o km'nin ilk dolumunda kapanır.
        var missed = sorted.Where(f => f.MissedPrevious).Select(f => f.Odometer).ToHashSet();
        foreach (var f in sorted)
        {
            if (missed.Remove(f.Odometer))
            {
                // Girilmemiş dolumun litresi bilinmez; açık aralık ölçülemez.
                open = [];
                liters = 0;
            }

            if (open.Count == 0)
            {
                if (f.IsFullTank) open.Add(f);
                continue;
            }

            var km = f.Odometer - open[0].Odometer;
            if (km == 0)
            {
                // Aynı km'deki ek dolum, oraya kadar harcanan yakıtın yerine konur; litresi biten aralığa yazılır.
                if (result.Count > 0 && result[^1].End == open[0]) result[^1] = result[^1] with { Liters = result[^1].Liters + f.Liters };
                open.Add(f);
                continue;
            }

            liters += f.Liters;
            if (!f.IsFullTank)
            {
                open.Add(f);
                continue;
            }

            result.Add(new TankInterval(open, f, km, liters));
            open = [f];
            liters = 0;
        }
        return result;
    }

    public static List<Leg> Legs(IReadOnlyList<Fillup> sorted)
    {
        var stops = sorted.GroupBy(f => f.Odometer).Select(g => g.ToList()).ToList();
        return [.. stops.Zip(stops.Skip(1), (a, b) => new Leg(a[0], b[0], a.Sum(f => f.TotalCost), b.Any(f => f.MissedPrevious)))];
    }

    public static decimal? Average(IReadOnlyCollection<TankInterval> intervals) =>
        intervals.Count == 0 ? null : intervals.Sum(i => i.Liters) / intervals.Sum(i => i.Km) * 100;

    /// <summary>Son dolumdan geriye 90 günde günlük ortalama km.</summary>
    public static decimal? RecentPace(IReadOnlyList<Fillup> sorted)
    {
        if (sorted.Count < 2) return null;
        var since = sorted[^1].Date.AddDays(-90);
        var legs = Legs(sorted).Where(l => l.End.Date > since).ToList();
        decimal km = legs.Sum(l => l.Km), days = legs.Sum(l => l.Days);
        return km <= 0 || days <= 0 ? null : km / days;
    }

    /// <summary>
    /// Son dolumda alınan litre bitince yeniden dolum beklenir. Tüketim ve günlük km son 90 günden alınır.
    /// </summary>
    public static NextFillup? Next(IReadOnlyList<Fillup> sorted)
    {
        if (RecentPace(sorted) is not { } pace) return null;
        var last = sorted[^1];
        var intervals = Intervals(sorted);
        var recent = intervals.Where(i => i.End.Date > last.Date.AddDays(-90)).ToList();
        if (Average(recent.Count > 0 ? recent : intervals) is not { } consumption) return null;

        var distance = sorted.Where(f => f.Odometer == last.Odometer).Sum(f => f.Liters) / consumption * 100;
        var wait = distance / pace;
        // Araç neredeyse hiç kullanılmıyorsa tarih anlamsızdır.
        return wait > 365 ? null : new NextFillup(last.Date.Date.AddDays((double)Math.Round(wait)), last.Odometer + (int)Math.Round(distance));
    }

    public static Report BuildReport(
        IEnumerable<Fillup> all, DateOnly? from = null, DateOnly? to = null, decimal? tankCapacity = null, IEnumerable<Service>? services = null)
    {
        bool InPeriod(IOdometerRecord r)
        {
            var day = DateOnly.FromDateTime(r.Date);
            return (from is null || day >= from) && (to is null || day <= to);
        }

        var sorted = Sort(all);
        var period = sorted.Where(InPeriod).ToList();
        // Dönemin yolu ve tüketimi, dönem içinde biten aralıklardır.
        var legs = Legs(sorted).Where(l => InPeriod(l.End)).ToList();
        var intervals = Intervals(sorted).Where(i => InPeriod(i.End)).ToList();

        var totalCost = period.Sum(f => f.TotalCost);
        var liters = period.Sum(f => f.Liters);
        var km = legs.Sum(l => l.Km);
        // Arada girilmemiş dolum varsa o yolda harcanan yakıtın tutarı bilinmez; maliyet ve rutin kalan yoldan hesaplanır.
        var known = legs.Where(l => !l.Missed).ToList();
        var knownKm = known.Sum(l => l.Km);
        var knownCost = known.Sum(l => l.Cost);
        var days = legs.Count == 0 ? 0 : (legs.Max(l => l.End.Date).Date - legs.Min(l => l.Start.Date).Date).Days + 1;
        var knownDays = known.Count == 0 ? 0 : days - legs.Sum(l => l.Days) + known.Sum(l => l.Days);
        var kmPerDay = days == 0 ? (decimal?)null : (decimal)km / days;
        var consumption = Average(intervals);
        var lastPrice = period.LastOrDefault()?.UnitPrice;
        var costPerKm = knownKm == 0 ? (decimal?)null : knownCost / knownKm;
        var serviced = (services ?? []).Where(InPeriod).ToList();
        var serviceCost = serviced.Sum(s => s.TotalCost);
        var costPerKmAtLastPrice = consumption * lastPrice / 100;

        return new Report(
            period.Count,
            period.Count(f => f.IsFullTank),
            period.Count == 0 ? null : period.Min(f => f.Date),
            period.Count == 0 ? null : period.Max(f => f.Date),
            totalCost, liters, km, days,
            liters == 0 ? null : totalCost / liters,
            period.Count == 0 ? null : period.Min(f => f.UnitPrice),
            period.Count == 0 ? null : period.Max(f => f.UnitPrice),
            lastPrice,
            consumption,
            intervals.Count == 0 ? null : intervals.Min(i => i.Consumption),
            intervals.Count == 0 ? null : intervals.Max(i => i.Consumption),
            costPerKm,
            knownDays == 0 ? null : knownCost / knownDays,
            knownDays,
            kmPerDay,
            costPerKmAtLastPrice,
            known.Count == 0 ? null : new Routine(
                (decimal)knownKm / known.Count, (decimal)known.Sum(l => l.Days) / known.Count,
                tankCapacity / consumption * 100, kmPerDay * 30 * costPerKmAtLastPrice),
            serviced.Count, serviceCost, km == 0 ? null : costPerKm + serviceCost / km,
            Months(period, legs, intervals),
            Stations(period, intervals),
            [.. period.OrderBy(f => f.Date).Select(f => new PricePoint(f.Date, f.UnitPrice))]);
    }

    private static DateTime MonthOf(DateTime d) => new(d.Year, d.Month, 1);

    private static List<MonthSummary> Months(List<Fillup> period, List<Leg> legs, List<TankInterval> intervals)
    {
        var result = new List<MonthSummary>();
        if (period.Count == 0) return result;

        var fillupsByMonth = period.ToLookup(f => MonthOf(f.Date));
        var legsByMonth = legs.ToLookup(l => MonthOf(l.End.Date));
        var intervalsByMonth = intervals.ToLookup(i => MonthOf(i.End.Date));

        // Dolum yapılmayan ay da sıfırla yer alır; grafikte zaman ekseni bozulmaz.
        var last = MonthOf(period.Max(f => f.Date));
        for (var m = MonthOf(period.Min(f => f.Date)); m <= last; m = m.AddMonths(1))
        {
            var fillups = fillupsByMonth[m].ToList();
            var cost = fillups.Sum(f => f.TotalCost);
            var liters = fillups.Sum(f => f.Liters);
            result.Add(new MonthSummary(
                m.Year, m.Month, fillups.Count, cost, liters,
                legsByMonth[m].Sum(l => l.Km),
                Average([.. intervalsByMonth[m]]),
                liters == 0 ? null : cost / liters));
        }
        return result;
    }

    private static List<StationSummary> Stations(List<Fillup> period, List<TankInterval> intervals)
    {
        // Aralıkta birden çok istasyonun yakıtı olabilir. Her dolumla gidilen yol, aralığın tüketiminden bulunur;
        // istasyonun tüketimi toplam litre / toplam yoldur.
        var shares = intervals.SelectMany(i => i.Fillups.Select(f => (f.Station, f.Liters, i.Consumption))).ToLookup(x => x.Station, Validation.Names);
        return [.. period
            .GroupBy(f => f.Station, Validation.Names)
            .Select(g =>
            {
                var (difference, months) = ComparePrice(g.Key, period);
                return new StationSummary(
                    g.Last().Station, g.Count(), g.Sum(f => f.TotalCost), g.Sum(f => f.Liters),
                    g.Sum(f => f.TotalCost) / g.Sum(f => f.Liters),
                    shares.Contains(g.Key) ? shares[g.Key].Sum(x => x.Liters) / shares[g.Key].Sum(x => x.Liters / x.Consumption) : null,
                    difference, months);
            })
            .OrderByDescending(s => s.Count).ThenBy(s => s.Station)];
    }

    /// <summary>
    /// Yakıt fiyatı zamanla değiştiği için bütün dönemin ortalamaları karşılaştırılmaz. İstasyondan alınan litrelere
    /// aynı ay ve yakıt türünde diğer istasyonlarda ne ödeneceğine bakılır.
    /// </summary>
    private static (decimal? Difference, int Months) ComparePrice(string? station, List<Fillup> period)
    {
        if (station is null) return (null, 0);
        decimal paid = 0, elsewhere = 0;
        var months = new HashSet<DateTime>();
        foreach (var group in period.Where(f => f.Station is not null).GroupBy(f => (Month: MonthOf(f.Date), f.FuelType)))
        {
            var here = group.Where(f => Validation.Names.Equals(f.Station, station)).ToList();
            var others = group.Where(f => !Validation.Names.Equals(f.Station, station)).ToList();
            if (here.Count == 0 || others.Count == 0) continue;
            paid += here.Sum(f => f.TotalCost);
            elsewhere += here.Sum(f => f.Liters) * others.Sum(f => f.TotalCost) / others.Sum(f => f.Liters);
            months.Add(group.Key.Month);
        }
        return months.Count == 0 ? (null, 0) : (paid / elsewhere - 1, months.Count);
    }
}
