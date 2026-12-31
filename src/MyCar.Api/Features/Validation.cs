using System.Globalization;
using MyCar.Api.Data;

namespace MyCar.Api.Features;

public static class Validation
{
    public static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");

    /// <summary>Elle yazılan adlarda büyük küçük harf farkı önemsizdir: "yağ değişimi" ile "Yağ Değişimi" aynı kalemdir.</summary>
    public static readonly StringComparer Names = StringComparer.Create(Tr, ignoreCase: true);

    public static Dictionary<string, string[]> Check(Vehicle v, DateTime now)
    {
        var errors = new Dictionary<string, string[]>();
        if (string.IsNullOrWhiteSpace(v.Name)) errors["name"] = ["Araç adı gerekli."];
        if (string.IsNullOrWhiteSpace(v.FuelType)) errors["fuelType"] = ["Yakıt türü gerekli."];
        if (v.Year is { } y && (y < 1950 || y > now.Year + 1)) errors["year"] = [$"Yıl 1950 ile {now.Year + 1} arasında olmalı."];
        if (v.TankCapacity is <= 0) errors["tankCapacity"] = ["Depo kapasitesi sıfırdan büyük olmalı."];
        return errors;
    }

    /// <summary>Kaydın kendi alanlarını denetler. Komşu kayıtlarla ilişki <see cref="CheckOdometer"/> içindedir.</summary>
    public static Dictionary<string, string[]> Check(Fillup f, DateTime now)
    {
        var errors = new Dictionary<string, string[]>();
        if (CheckDate(f.Date, now) is { } date) errors["date"] = [date];
        if (f.Odometer <= 0) errors["odometer"] = ["Kilometre sıfırdan büyük olmalı."];
        if (string.IsNullOrWhiteSpace(f.FuelType)) errors["fuelType"] = ["Yakıt türü gerekli."];
        if (f.UnitPrice <= 0) errors["unitPrice"] = ["Litre fiyatı sıfırdan büyük olmalı."];
        if (f.TotalCost <= 0) errors["totalCost"] = ["Toplam tutar sıfırdan büyük olmalı."];
        if (f.Liters <= 0) errors["liters"] = ["Litre sıfırdan büyük olmalı."];
        if (errors.Count == 0 && !AmountsMatch(f))
            errors["totalCost"] = [$"Fiyat × litre {(f.UnitPrice * f.Liters).ToString("N2", Tr)} ediyor, toplam tutarla uyuşmuyor."];
        return errors;
    }

    public static Dictionary<string, string[]> Check(Service s, DateTime now)
    {
        var errors = new Dictionary<string, string[]>();
        if (CheckDate(s.Date, now) is { } date) errors["date"] = [date];
        if (s.Odometer <= 0) errors["odometer"] = ["Kilometre sıfırdan büyük olmalı."];
        if (s.Items.Count == 0) errors["items"] = ["En az bir kalem ekle."];
        else if (s.Items.FindIndex(i => i.Name.Length == 0) is >= 0 and var unnamed) errors["items"] = [$"{unnamed + 1}. kalemin adını gir."];
        else if (s.Items.Any(i => i.Cost < 0)) errors["items"] = ["Kalemin tutarı eksi olamaz."];
        return errors;
    }

    /// <param name="hasRecord">Kalemin bakım kaydı var; son yapılışı oradan bilinir.</param>
    /// <param name="currentOdometer">Aracın kayıtlardaki son km'si.</param>
    public static Dictionary<string, string[]> Check(Reminder r, bool hasRecord, int? currentOdometer, DateTime now)
    {
        var errors = new Dictionary<string, string[]>();
        if (r.ItemName.Length == 0) errors["itemName"] = ["Kalemin adını gir."];
        if (r.EveryKm is null && r.EveryMonths is null) errors["everyKm"] = ["Km ya da ay aralığından en az birini gir."];
        if (r.EveryKm is <= 0 or > 1_000_000) errors["everyKm"] = ["Km aralığı 1 ile 1.000.000 arasında olmalı."];
        if (r.EveryMonths is <= 0 or > 240) errors["everyMonths"] = ["Süre 1 ile 240 ay arasında olmalı."];

        if (r.BaseOdometer is < 0) errors["baseOdometer"] = ["Kilometre eksi olamaz."];
        // Son kayıttan sonra yapılan işin km'si daha büyük olabilir; tarihi verilirse komşu kayıtlarla karşılaştırılır.
        else if (r.BaseDate is null && r.BaseOdometer > currentOdometer)
            errors["baseOdometer"] = [$"Kayıtlardaki son km {currentOdometer.Value.ToString("N0", Tr)}. Daha sonra yapıldıysa tarihini de gir."];
        else if (r.BaseOdometer is null && r.EveryKm is not null)
        {
            if (!hasRecord) errors["baseOdometer"] = ["Bu kalemin bakım kaydı yok. Son yapıldığı km'yi gir."];
            else if (r.BaseDate is not null) errors["baseOdometer"] = ["Tarihi girdin; o günkü km'yi de gir."];
        }

        if (r.BaseDate is { } date) { if (CheckDate(date, now) is { } message) errors["baseDate"] = [message]; }
        else if (r.EveryMonths is not null)
        {
            if (!hasRecord) errors["baseDate"] = ["Bu kalemin bakım kaydı yok. Son yapıldığı tarihi gir."];
            else if (r.BaseOdometer is not null) errors["baseDate"] = ["Km'yi girdin; yapıldığı tarihi de gir."];
        }
        return errors;
    }

    private static string? CheckDate(DateTime date, DateTime now) =>
        date.Year < 1950 ? "Tarih geçerli değil." : date.Date > now.Date ? "Tarih ileri bir gün olamaz." : null;

    /// <summary>Yuvarlama farkına izin verir: en çok 5 kuruş ya da tutarın %1'i.</summary>
    public static bool AmountsMatch(Fillup f) =>
        Math.Abs(f.UnitPrice * f.Liters - f.TotalCost) <= Math.Max(0.05m, f.TotalCost * 0.01m);

    /// <summary>Km, tarih sırasıyla artmalı. Uymuyorsa Türkçe hata metni döner.</summary>
    public static string? CheckOdometer(IOdometerRecord f, IEnumerable<IOdometerRecord> others)
    {
        IOdometerRecord? before = null, after = null;
        foreach (var o in others)
        {
            // Saati bilinmeyen kayıt 00:00 durur; aynı gündeki kayıtla hangisinin önce olduğu bilinemez.
            if (o.Date.Date == f.Date.Date && (o.Date.TimeOfDay == TimeSpan.Zero || f.Date.TimeOfDay == TimeSpan.Zero)) continue;
            if (o.Date < f.Date && (before is null || o.Odometer > before.Odometer)) before = o;
            if (o.Date > f.Date && (after is null || o.Odometer < after.Odometer)) after = o;
        }
        if (before is not null && f.Odometer < before.Odometer)
            return $"{Day(before)} km {Km(before)}. Sonraki kaydın km'si bundan küçük olamaz.";
        if (after is not null && f.Odometer > after.Odometer)
            return $"{Day(after)} km {Km(after)}. Önceki kaydın km'si bundan büyük olamaz.";
        return null;

        static string Day(IOdometerRecord x) => $"{x.Date.ToString("dd.MM.yyyy", Tr)} tarihli {(x is Service ? "bakımda" : "dolumda")}";
        static string Km(IOdometerRecord x) => x.Odometer.ToString("N0", Tr);
    }
}
