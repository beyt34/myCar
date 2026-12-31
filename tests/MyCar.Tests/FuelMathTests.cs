using MyCar.Api.Features;
using static MyCar.Tests.Samples;

namespace MyCar.Tests;

public class FuelMathTests
{
    private static decimal R(decimal? value, int decimals = 3) => Math.Round(value!.Value, decimals, MidpointRounding.AwayFromZero);

    [Fact]
    public void Record_consumption_is_next_liters_over_distance()
    {
        var intervals = FuelMath.Intervals(FuelMath.Sort(First4()));
        // 42,160 L / 535 km, 28,525 L / 375 km, 41,905 L / 555 km.
        Assert.Equal([7.880m, 7.607m, 7.550m], intervals.Select(i => R(i.Consumption)));
        Assert.Equal([4120, 4655, 5030], intervals.Select(i => i.Fillups[0].Odometer));
    }

    [Fact]
    public void Intervals_include_liters_of_partial_fillups()
    {
        var fillups = PartialFillups();
        var intervals = FuelMath.Intervals(FuelMath.Sort(fillups));
        // (12,600 + 33,145) L / 575 km ve (21,380 + 8,250 + 24,905) L / 725 km.
        Assert.Equal([7.956m, 7.522m], intervals.Select(i => R(i.Consumption)));
        Assert.Equal([2, 3], intervals.Select(i => i.Fillups.Count));

        // 100,280 L / 1300 km.
        var june = FuelMath.BuildReport(fillups).Months.Single(m => m.Month == 6);
        Assert.Equal(7.714m, R(june.Consumption));
        Assert.Equal(2540.05m, june.TotalCost);
    }

    [Fact]
    public void Month_summary_starts_from_last_fillup_of_previous_month()
    {
        var april = FuelMath.BuildReport(First4()).Months.Single(m => m is { Year: 2021, Month: 4 });
        Assert.Equal(537.06m, april.TotalCost);
        // (42,160 + 28,525) L / 910 km.
        Assert.Equal(7.768m, R(april.Consumption));
        Assert.Equal(910, april.Km);
        Assert.Equal(2, april.Count);
    }

    [Fact]
    public void Overall_report_excludes_last_fillup_from_cost_per_km_and_day()
    {
        var r = FuelMath.BuildReport(LongPeriod());
        Assert.Equal(45739.60m, r.TotalCost);
        Assert.Equal(2890.615m, r.Liters);
        Assert.Equal(36870, r.Km);
        Assert.Equal(603, r.Days);
        Assert.Equal(15.823m, R(r.AveragePrice));
        Assert.Equal(7.520m, r.MinPrice);
        // Son dolumun 310 TL'si henüz harcanmadı: 45.429,60 TL / 36870 km ve / 603 gün.
        Assert.Equal(1.23m, R(r.CostPerKm, 2));
        Assert.Equal(75.34m, R(r.CostPerDay, 2));
        Assert.Equal(61.144m, R(r.KmPerDay));
    }

    [Fact]
    public void Partial_fillup_liters_are_added_to_next_full_tank()
    {
        var intervals = FuelMath.Intervals(FuelMath.Sort(
        [
            Fill("2026-01-01", 1000, 40, 2000), Fill("2026-01-05", 1300, 10, 500, full: false), Fill("2026-01-10", 1500, 30, 1500),
        ]));
        var interval = Assert.Single(intervals);
        Assert.Equal(500, interval.Km);
        Assert.Equal(8m, interval.Consumption);
    }

    [Fact]
    public void Partial_fillup_before_first_full_tank_is_excluded_from_consumption()
    {
        var r = FuelMath.BuildReport([Fill("2026-01-01", 1000, 10, 500, full: false), Fill("2026-01-02", 1100, 40, 2000), Fill("2026-01-09", 1600, 40, 2000)]);
        Assert.Equal(8m, r.Consumption);
        Assert.Equal(600, r.Km);
    }

    [Fact]
    public void Two_fillups_at_same_odometer_do_not_divide_by_zero()
    {
        var r = FuelMath.BuildReport([Fill("2026-01-01T10:00", 1000, 30, 1500), Fill("2026-01-01T10:05", 1000, 10, 500), Fill("2026-01-09", 1500, 30, 1500)]);
        Assert.Equal(6m, r.Consumption);
        Assert.Equal(500, r.Km);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Extra_fillup_at_same_odometer_counts_in_interval_that_ends_there(bool secondIsFull)
    {
        var intervals = FuelMath.Intervals(FuelMath.Sort(
        [
            Fill("2026-01-01", 500, 40, 2000), Fill("2026-01-10T10:00", 1000, 30, 1500),
            Fill("2026-01-10T10:05", 1000, 10, 500, full: secondIsFull), Fill("2026-01-20", 1500, 30, 1500),
        ]));
        Assert.Equal([8m, 6m], intervals.Select(i => i.Consumption));
        Assert.Equal([1, 2], intervals.Select(i => i.Fillups.Count));
    }

    [Fact]
    public void Period_report_counts_intervals_that_end_in_period()
    {
        var r = FuelMath.BuildReport(First4(), new DateOnly(2021, 4, 1), new DateOnly(2021, 4, 30));
        Assert.Equal(2, r.Count);
        Assert.Equal(537.06m, r.TotalCost);
        Assert.Equal(910, r.Km);
        Assert.Equal(7.768m, R(r.Consumption));
        // Yolda harcanan yakıt 27 Mart ve 9 Nisan dolumlarıdır.
        Assert.Equal(R((296.06m + 320.84m) / 910, 4), R(r.CostPerKm, 4));
        Assert.Equal(29, r.Days);
    }

    [Fact]
    public void Report_is_empty_with_no_record_or_a_single_record()
    {
        var empty = FuelMath.BuildReport([]);
        Assert.Equal(0, empty.Count);
        Assert.Null(empty.Consumption);
        Assert.Empty(empty.Months);

        var single = FuelMath.BuildReport([First4()[0]]);
        Assert.Equal(296.06m, single.TotalCost);
        Assert.Null(single.CostPerKm);
        Assert.Null(single.CostPerDay);
        Assert.Null(single.Consumption);
    }

    [Fact]
    public void Month_without_fillups_is_listed_with_zero()
    {
        var months = FuelMath.BuildReport([Fill("2026-01-20", 1000, 40, 2000), Fill("2026-03-02", 1500, 40, 2000)]).Months;
        Assert.Equal([1, 2, 3], months.Select(m => m.Month));
        Assert.Equal(0, months[1].Count);
        Assert.Null(months[1].AveragePrice);
    }

    [Fact]
    public void Station_consumption_uses_distance_driven_on_its_liters()
    {
        var stations = FuelMath.BuildReport(
        [
            Fill("2026-01-01", 1000, 40, 2000, station: "Aytemiz"),
            Fill("2026-01-10", 1500, 35, 1750, station: "Opet"),
            Fill("2026-01-15", 1700, 10, 500, full: false, station: "Aytemiz"),
            Fill("2026-01-20", 2000, 35, 1750, station: "Shell"),
        ]).Stations;
        // İlk aralık 7, ikinci aralık 9 L/100 km. İkincisinde Opet ve Aytemiz yakıtı birlikte harcandı.
        // Aytemiz: 40 L ile 571,4 km, 10 L ile 111,1 km; 50 / 682,5 = 7,326.
        Assert.Equal(7.326m, R(stations.Single(s => s.Station == "Aytemiz").Consumption));
        Assert.Equal(9m, R(stations.Single(s => s.Station == "Opet").Consumption));
        Assert.Null(stations.Single(s => s.Station == "Shell").Consumption);
    }

    [Theory]
    [InlineData(true, new[] { 8.0, 6.0 })]
    [InlineData(false, new[] { 8.0 })]
    public void Interval_with_missed_fillup_is_excluded_from_consumption(bool full, double[] expected)
    {
        var intervals = FuelMath.Intervals(FuelMath.Sort(
        [
            Fill("2026-01-01", 500, 40, 2000), Fill("2026-01-10", 1000, 40, 2000), Fill("2026-01-15", 1200, 10, 500, full: false),
            Fill("2026-01-25", 1900, 35, 1750, full: full, missed: true), Fill("2026-02-05", 2400, 30, 1500),
        ]));
        Assert.Equal(expected.Select(e => (decimal)e), intervals.Select(i => i.Consumption));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Extra_fillup_after_missed_one_is_not_added_to_previous_interval(bool firstMarked)
    {
        var intervals = FuelMath.Intervals(FuelMath.Sort(
        [
            Fill("2026-01-01", 500, 40, 2000), Fill("2026-01-10", 1000, 40, 2000),
            Fill("2026-01-25T10:00", 1900, 35, 1750, missed: firstMarked), Fill("2026-01-25T10:05", 1900, 5, 250, missed: !firstMarked), Fill("2026-02-05", 2400, 30, 1500),
        ]));
        Assert.Equal([8m, 6m], intervals.Select(i => i.Consumption));
    }

    [Fact]
    public void Distance_with_missed_fillup_is_excluded_from_cost_and_routine()
    {
        var r = FuelMath.BuildReport(
        [
            Fill("2026-01-01", 500, 40, 2000), Fill("2026-01-11", 1000, 40, 2400),
            Fill("2026-01-31", 2000, 40, 2400, missed: true), Fill("2026-02-10", 2500, 40, 2400),
        ]);
        Assert.Equal(2000, r.Km);
        Assert.Equal(4.4m, r.CostPerKm);
        // 41 günün 20'si eksik dolumlu yolda geçti.
        Assert.Equal(R(4400m / 21, 4), R(r.CostPerDay, 4));
        Assert.Equal((41, 21), (r.Days, r.CostDays));
        Assert.Equal(500m, r.Routine!.KmBetweenFillups);
        Assert.Equal(10m, r.Routine.DaysBetweenFillups);

        var onlyMissed = FuelMath.BuildReport([Fill("2026-01-01", 500, 40, 2000), Fill("2026-01-11", 1000, 40, 2400, missed: true)]);
        Assert.Equal(500, onlyMissed.Km);
        Assert.Null(onlyMissed.CostPerKm);
        Assert.Null(onlyMissed.CostPerDay);
        Assert.Null(onlyMissed.Routine);
    }

    [Fact]
    public void Extra_fillup_at_same_odometer_is_excluded_from_cost_until_used()
    {
        List<MyCar.Api.Data.Fillup> fillups = [.. First4(), Fill("2021-05-06", 5585, 4, 31)];
        var all = FuelMath.BuildReport(fillups);
        Assert.Equal(1465, all.Km);
        // Son km'deki iki dolum dışında 833,12 TL; 27 Mart - 6 Mayıs 41 gün.
        Assert.Equal(R(833.12m / 1465, 4), R(all.CostPerKm, 4));
        Assert.Equal(R(833.12m / 41, 4), R(all.CostPerDay, 4));
        Assert.Equal(488.333m, R(all.Routine!.KmBetweenFillups));

        var may = FuelMath.BuildReport(fillups, new DateOnly(2021, 5, 1), new DateOnly(2021, 5, 31));
        Assert.Equal(R(216.22m / 555, 4), R(may.CostPerKm, 4));

        // Sonraki yolda o km'deki iki dolumun yakıtı harcanır.
        fillups.Add(Fill("2021-06-01", 6020, 35, 280));
        var june = FuelMath.BuildReport(fillups, new DateOnly(2021, 6, 1), new DateOnly(2021, 6, 30));
        Assert.Equal(R(355.34m / 435, 4), R(june.CostPerKm, 4));
    }

    [Fact]
    public void Station_names_differing_only_in_case_are_one_station()
    {
        var stations = FuelMath.BuildReport(
        [
            Fill("2026-01-01", 500, 40, 2000), Fill("2026-01-05", 1000, 40, 2040, station: "SHELL İstasyon"), Fill("2026-01-15", 1500, 40, 2000, station: "Shell istasyon"),
        ]).Stations;
        Assert.Equal(["Shell istasyon", null], stations.Select(s => s.Station));
        Assert.Equal((2, 4040m, null), (stations[0].Count, stations[0].TotalCost, stations[0].PriceDifference));
        Assert.Equal(8m, stations[0].Consumption);
    }

    [Fact]
    public void Routine_gives_interval_range_and_monthly_cost()
    {
        List<MyCar.Api.Data.Fillup> fillups = [Fill("2026-01-01", 1000, 40, 2000), Fill("2026-01-11", 1500, 40, 2000), Fill("2026-01-21", 2000, 40, 2400)];
        var r = FuelMath.BuildReport(fillups, tankCapacity: 50);
        Assert.Equal(500m, r.Routine!.KmBetweenFillups);
        Assert.Equal(10m, r.Routine.DaysBetweenFillups);
        Assert.Equal(625m, r.Routine.Range);
        // 21 günde 1000 km, 8 L/100 km ve son fiyat 60 TL.
        Assert.Equal(R(1000m / 21 * 30 * 4.8m, 2), R(r.Routine.MonthlyCost, 2));
        Assert.Null(FuelMath.BuildReport(fillups).Routine!.Range);
    }

    [Fact]
    public void Routine_interval_is_distance_and_days_over_leg_count()
    {
        var r = FuelMath.BuildReport(LongPeriod()).Routine!;
        // 6 dolum arasında 5 yol var: 36870 km ve 602 gün.
        Assert.Equal(7374m, r.KmBetweenFillups);
        Assert.Equal(120.4m, r.DaysBetweenFillups);
    }

    [Fact]
    public void Next_fillup_is_the_range_of_last_liters()
    {
        var next = FuelMath.Next(FuelMath.Sort(PartialFillups()))!;
        // Tüketim 100,280 L / 1300 km = 7,714; 14,260 L ile 184,9 km. 45 günde 1515 km ile 5,5 günden az: km yukarı, gün aşağı yuvarlanır.
        Assert.Equal(72900, next.Odometer);
        Assert.Equal(new DateTime(2022, 7, 17), next.Date);
    }

    [Fact]
    public void Next_fillup_is_null_without_enough_data_or_for_unused_vehicle()
    {
        Assert.Null(FuelMath.Next([]));
        Assert.Null(FuelMath.Next([First4()[0]]));
        Assert.Null(FuelMath.Next([Fill("2026-01-01", 1000, 40, 2000), Fill("2026-01-11", 1500, 10, 500, full: false)]));
        Assert.Null(FuelMath.Next([Fill("2020-01-01", 1000, 40, 2000), Fill("2026-01-11", 1500, 40, 2000)]));
    }

    [Fact]
    public void Station_price_is_compared_with_other_stations_in_same_month()
    {
        var stations = FuelMath.BuildReport(
        [
            // Shell eski ve ucuz aylarda da kullanılmış; bütün dönemin ortalaması onu ucuz gösterir.
            Fill("2024-01-05", 1000, 40, 800, station: "Shell"),
            Fill("2026-01-05", 2000, 40, 2040, station: "Shell"), Fill("2026-01-15", 2500, 40, 2000, station: "Opet"),
            Fill("2026-02-05", 3000, 40, 2400, station: "Opet"), Fill("2026-02-15", 3500, 40, 2000),
        ]).Stations;
        var shell = stations.Single(s => s.Station == "Shell");
        var opet = stations.Single(s => s.Station == "Opet");
        Assert.True(shell.AveragePrice < opet.AveragePrice);
        Assert.Equal(0.02m, shell.PriceDifference);
        Assert.Equal(1, shell.ComparedMonths);
        Assert.Equal(-0.0196m, R(opet.PriceDifference, 4));
        Assert.Null(stations.Single(s => s.Station is null).PriceDifference);
    }
}
