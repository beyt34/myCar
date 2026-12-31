using MyCar.Api.Data;

namespace MyCar.Api.Features;

/// <param name="LastDate">Kalemin son yapılışı: bakım kaydı ile elle girilen başlangıçtan geç olanı.</param>
/// <param name="ExpectedDate">Süre ve km sınırından önce gelenin tarihi. Km sınırının tarihi son 90 günün hızıyla bulunur.</param>
/// <param name="Status">due: zamanı geldi, soon: yaklaşıyor, ok: zamanı var, unknown: son yapılışı bilinmiyor.</param>
public record ReminderStatus(
    int Id, string ItemName, int? EveryKm, int? EveryMonths, DateTime? BaseDate, int? BaseOdometer,
    DateTime? LastDate, int? LastOdometer, DateTime? DueDate, int? DueOdometer, int? RemainingKm, DateTime? ExpectedDate, string Status);

/// <summary>Bakım ve hatırlatma hesapları. Kuralların dayanağı: docs/notes.md.</summary>
public static class ServiceMath
{
    public static readonly string[] CommonItems =
    [
        "Periyodik bakım", "Yağ değişimi", "Yağ filtresi", "Hava filtresi", "Polen filtresi", "Yakıt filtresi", "Buji",
        "Fren balatası", "Fren diski", "Fren hidroliği", "Şanzıman yağı", "Antifriz", "Triger", "Akü", "Lastik değişimi",
        "Yeni lastik", "Rot balans", "Silecek", "Klima bakımı", "Muayene", "İşçilik",
    ];

    /// <summary>Aracın bilinen son km'si ve o kaydın tarihi.</summary>
    public static IOdometerRecord? Current(IEnumerable<IOdometerRecord> records) =>
        records.OrderByDescending(r => r.Odometer).ThenByDescending(r => r.Date).FirstOrDefault();

    public static bool HasItem(Service service, string itemName) => service.Items.Any(i => Validation.Names.Equals(i.Name, itemName));

    public static List<ReminderStatus> Reminders(
        IEnumerable<Reminder> reminders, IReadOnlyCollection<Service> services, IReadOnlyList<Fillup> sorted, DateTime today)
    {
        var current = Current([.. sorted, .. services]);
        var pace = FuelMath.RecentPace(sorted);
        string[] order = ["due", "soon", "ok", "unknown"];
        return [.. reminders
            .Select(r => Build(r, [.. services.Where(s => HasItem(s, r.ItemName))], current, pace, today.Date))
            .OrderBy(r => Array.IndexOf(order, r.Status)).ThenBy(r => r.ExpectedDate ?? DateTime.MaxValue).ThenBy(r => r.ItemName, Validation.Names)];
    }

    /// <summary>Tarih ve km aynı yapılıştan alınır; bakım kaydı ile elle girilen başlangıcın geç olanı geçerlidir.</summary>
    private static (DateTime? Date, int? Odometer) LastDone(Reminder r, List<Service> done)
    {
        var record = done.OrderByDescending(s => s.Date.Date).ThenByDescending(s => s.Odometer).FirstOrDefault();
        var useBase = record is null || (r.BaseDate is { } date ? date.Date > record.Date.Date : r.BaseOdometer > record.Odometer);
        return useBase ? (r.BaseDate?.Date, r.BaseOdometer) : (record!.Date.Date, record.Odometer);
    }

    private static ReminderStatus Build(Reminder r, List<Service> done, IOdometerRecord? current, decimal? pace, DateTime today)
    {
        var (lastDate, lastOdometer) = LastDone(r, done);
        // Son kayıttan sonra yapılmış iş, aracın km'si için de daha yeni bir bilgidir.
        if (current is not null && lastOdometer > current.Odometer) current = new OdometerReading(lastDate ?? current.Date, lastOdometer.Value);
        var dueDate = r.EveryMonths is { } months ? lastDate?.AddMonths(months) : null;
        var dueOdometer = lastOdometer + r.EveryKm;
        var remaining = dueOdometer - current?.Odometer;

        DateTime? kmDate = null;
        if (remaining <= 0) kmDate = current!.Date.Date;
        // On yıldan uzak tarih tahmin sayılmaz.
        else if (remaining / pace is { } days and <= 3650) kmDate = current!.Date.Date.AddDays((double)Math.Round(days));

        // Uyarı aralığın son onda birinde başlar; en çok 500 km ve 30 gün önce.
        var warnKm = Math.Min(500, r.EveryKm / 10 ?? 0);
        var warnDays = Math.Min(30, r.EveryMonths * 3 ?? 0);
        var status =
            dueDate is null && dueOdometer is null ? "unknown"
            : remaining <= 0 || dueDate <= today ? "due"
            : remaining <= warnKm || dueDate <= today.AddDays(warnDays) || kmDate <= today ? "soon"
            : "ok";

        return new ReminderStatus(
            r.Id, r.ItemName, r.EveryKm, r.EveryMonths, r.BaseDate, r.BaseOdometer,
            lastDate, lastOdometer, dueDate, dueOdometer, remaining,
            kmDate is null || dueDate < kmDate ? dueDate : kmDate, status);
    }
}
