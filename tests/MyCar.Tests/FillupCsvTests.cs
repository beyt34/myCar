using MyCar.Api.Data;
using MyCar.Api.Features;

namespace MyCar.Tests;

public class FillupCsvTests
{
    private static readonly Vehicle TestVehicle = new() { Id = 1, Name = "Deneme", FuelType = "Benzin" };

    [Theory]
    [InlineData("38,7", 3, 38.7)]
    [InlineData("38.700", 3, 38.7)]
    [InlineData("27.914", 3, 27.914)]
    [InlineData("1.000", 2, 1000)]
    [InlineData("1000.50", 2, 1000.50)]
    [InlineData("₺1.000,00", 2, 1000)]
    [InlineData("1,234.56", 2, 1234.56)]
    [InlineData("63.208", 0, 63208)]
    [InlineData("1.234.567", 0, 1234567)]
    [InlineData("31.70648215", 3, 31.70648215)]
    [InlineData("63208.0", 0, 63208)]
    [InlineData("1234.567", 2, 1234.567)]
    public void Number_formats(string text, int decimals, double expected) =>
        Assert.Equal((decimal)expected, FillupCsv.ParseNumber(text, decimals));

    [Theory]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("12x")]
    public void Non_numeric_text_is_null(string text) => Assert.Null(FillupCsv.ParseNumber(text, 2));

    [Fact]
    public void Written_file_reads_back_unchanged()
    {
        List<Fillup> source =
        [
            new() { VehicleId = 1, Date = new(2022, 7, 12, 18, 40, 0), Odometer = 72715, FuelType = "Benzin", UnitPrice = 25.95m, TotalCost = 370m, Liters = 14.26m, IsFullTank = false, MissedPrevious = true, Station = "Aytemiz; \"Çıkış\"", Note = "iki\nsatır" },
            new() { VehicleId = 1, Date = new(2021, 4, 24), Odometer = 5030, FuelType = "Benzin", UnitPrice = 7.58m, TotalCost = 216.22m, Liters = 28.525m },
        ];
        var rows = FillupCsv.Parse("\uFEFF" + FillupCsv.Write(source), TestVehicle);

        Assert.All(rows, r => Assert.Null(r.Error));
        Assert.Equivalent(source, rows.Select(r => r.Fillup), strict: true);
    }

    [Fact]
    public void Comma_separated_file_with_missing_total()
    {
        var row = Assert.Single(FillupCsv.Parse("tarih,km,fiyat/l,litre\n2021-04-09,4655,7.61,42.160\n", TestVehicle));
        Assert.Null(row.Error);
        // 7,61 × 42,160 = 320,8376.
        Assert.Equal(320.84m, row.Fillup!.TotalCost);
        Assert.True(row.Fillup.IsFullTank);
        Assert.Equal("Benzin", row.Fillup.FuelType);
    }

    [Fact]
    public void Empty_full_tank_cell_is_not_guessed()
    {
        var rows = FillupCsv.Parse("Tarih;Km;Litre;Tutar;Tam Depo\n01.03.2024;20;5;100;Evet\n02.03.2024;30;5;100;hayır\n03.03.2024;40;5;100;\n", TestVehicle);
        Assert.Equal([true, false, null], rows.Select(r => r.Fillup?.IsFullTank));
        Assert.Equal("Tam Depo sütunu Evet ya da Hayır olmalı.", rows[2].Error);
    }

    [Fact]
    public void Missed_previous_column_is_optional()
    {
        var rows = FillupCsv.Parse("Tarih;Km;Litre;Tutar;Önceki Dolum Eksik\n01.03.2024;20;5;100;Evet\n02.03.2024;30;5;100;\n03.03.2024;40;5;100;x\n", TestVehicle);
        Assert.Equal([true, false, null], rows.Select(r => r.Fillup?.MissedPrevious));
        Assert.Equal("Önceki Dolum Eksik sütunu Evet ya da Hayır olmalı.", rows[2].Error);
        Assert.False(Assert.Single(FillupCsv.Parse("Tarih;Km;Litre;Tutar\n01.03.2024;20;5;100\n", TestVehicle)).Fillup!.MissedPrevious);
    }

    [Fact]
    public void Row_split_by_decimal_comma_is_rejected()
    {
        var rows = FillupCsv.Parse("Tarih,Km,Tutar,Litre\n09.04.2021,4655,320,84,42,160\n09.04.2021,4655,\"320,84\",\"42,160\"\n", TestVehicle);
        Assert.StartsWith("Satırda başlıktan fazla sütun var.", rows[0].Error);
        Assert.Equal(320.84m, rows[1].Fillup!.TotalCost);

        // Sondaki sütunlar boşken fazla hücre de boştur.
        var shifted = Assert.Single(FillupCsv.Parse("Tarih,Km,Tutar,Litre,İstasyon,Not\n09.04.2021,4655,320,84,42,160,,\n", TestVehicle));
        Assert.StartsWith("Satırda başlıktan fazla sütun var.", shifted.Error);
        Assert.Null(Assert.Single(FillupCsv.Parse("Tarih;Km;Tutar;Litre\n09.04.2021;4655;320,84;42,160;;\n", TestVehicle)).Error);
    }

    [Fact]
    public void Invalid_row_is_reported_with_line_number()
    {
        var rows = FillupCsv.Parse("Tarih;Km;Litre;Tutar\n31.02.2024;10;5;100\n01.03.2024;x;5;100\n01.03.2024;20;5;100\n", TestVehicle);
        Assert.Equal([2, 3, 4], rows.Select(r => r.Line));
        Assert.Equal(["Tarih okunamadı.", "Km okunamadı.", null], rows.Select(r => r.Error));
    }

    [Fact]
    public void Missing_column_is_reported() =>
        Assert.Equal("Başlık satırında eksik sütun: Km, Tutar.", Assert.Single(FillupCsv.Parse("Tarih;Litre\n1.1.2024;5", TestVehicle)).Error);
}
