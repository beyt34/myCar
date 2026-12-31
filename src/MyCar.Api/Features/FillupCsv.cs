using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using MyCar.Api.Data;

namespace MyCar.Api.Features;

public record ParsedRow(int Line, Fillup? Fillup, string? Error);

/// <summary>
/// Yakıt kayıtlarının CSV biçimi. Dışa aktarma Excel'in Türkçe ayarına uyar: noktalı virgül ayraç, virgüllü ondalık.
/// İçe aktarma ayrıca virgül ve sekme ayraçlı dosyaları okur.
/// </summary>
public static partial class FillupCsv
{
    public static readonly string[] Header =
        ["Tarih", "Saat", "Km", "Yakıt", "Fiyat/L", "Tutar", "Litre", "Tam Depo", "Önceki Dolum Eksik", "İstasyon", "Not"];

    private static readonly string[] DateFormats = ["d.M.yyyy", "d/M/yyyy", "yyyy-M-d"];
    private static readonly string[] TimeFormats = ["H:mm", "H:mm:ss"];

    public static string Write(IEnumerable<Fillup> fillups)
    {
        var sb = new StringBuilder();
        sb.AppendJoin(';', Header).Append("\r\n");
        foreach (var f in fillups)
        {
            string[] cells =
            [
                f.Date.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture),
                f.Date.ToString("HH:mm", CultureInfo.InvariantCulture),
                f.Odometer.ToString(CultureInfo.InvariantCulture),
                f.FuelType,
                Number(f.UnitPrice), Number(f.TotalCost), Number(f.Liters),
                f.IsFullTank ? "Evet" : "Hayır",
                f.MissedPrevious ? "Evet" : "Hayır",
                f.Station ?? "", f.Note ?? "",
            ];
            sb.AppendJoin(';', cells.Select(Quote)).Append("\r\n");
        }
        return sb.ToString();

        static string Number(decimal d) => d.ToString("0.00###", Validation.Tr);
        static string Quote(string s) =>
            s.AsSpan().IndexOfAny(";\"\r\n") < 0 ? s : $"\"{s.Replace("\"", "\"\"")}\"";
    }

    public static List<ParsedRow> Parse(string csv, Vehicle vehicle)
    {
        var records = ReadRecords(csv.TrimStart('\uFEFF'), out var delimiter);
        if (records.Count == 0) return [new ParsedRow(1, null, "Dosya boş.")];

        var columns = new Dictionary<string, int>();
        for (var i = 0; i < records[0].Cells.Count; i++)
            columns.TryAdd(Normalize(records[0].Cells[i]), i);

        List<string> missing = [.. new[] { "Tarih", "Km", "Litre" }.Where(h => !columns.ContainsKey(Normalize(h)))];
        if (!columns.ContainsKey(Normalize("Tutar")) && !columns.ContainsKey(Normalize("Fiyat/L"))) missing.Add("Tutar");
        if (missing.Count > 0)
            return [new ParsedRow(records[0].Line, null, $"Başlık satırında eksik sütun: {string.Join(", ", missing)}.")];

        return [.. records.Skip(1).Select(r => IsShifted(r)
            ? new ParsedRow(r.Line, null, "Satırda başlıktan fazla sütun var. Ondalık virgül kullanıyorsan sütunları noktalı virgülle ayır.")
            : ParseRow(r, columns, vehicle))];

        // Virgül ayraçlı dosyada tırnaksız "320,84" iki hücreye bölünür ve sonraki sütunlar kayar.
        // Sondaki sütunlar boşsa fazla hücre de boş olur; o yüzden virgülde sayı yeter.
        bool IsShifted(Record r)
        {
            var width = records[0].Cells.Count;
            return r.Cells.Count > width && (delimiter == ',' || r.Cells.Skip(width).Any(c => c.Trim().Length > 0));
        }
    }

    private static ParsedRow ParseRow(Record record, Dictionary<string, int> columns, Vehicle vehicle)
    {
        string? Cell(string header) =>
            columns.TryGetValue(Normalize(header), out var i) && i < record.Cells.Count && record.Cells[i].Trim() is { Length: > 0 } s
                ? s : null;

        ParsedRow Fail(string message) => new(record.Line, null, message);

        if (!DateTime.TryParseExact(Cell("Tarih"), DateFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
            return Fail("Tarih okunamadı.");
        if (Cell("Saat") is { } timeText)
        {
            if (!TimeOnly.TryParseExact(timeText, TimeFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var time))
                return Fail("Saat okunamadı.");
            date = date.Add(time.ToTimeSpan());
        }

        if (ParseNumber(Cell("Km"), 0) is not { } km || km != Math.Truncate(km) || km > int.MaxValue) return Fail("Km okunamadı.");
        if (ParseNumber(Cell("Litre"), 3) is not { } liters || liters <= 0) return Fail("Litre okunamadı.");

        var total = ParseNumber(Cell("Tutar"), 2);
        var price = ParseNumber(Cell("Fiyat/L"), 3);
        if (Cell("Tutar") is not null && total is null) return Fail("Tutar okunamadı.");
        if (Cell("Fiyat/L") is not null && price is null) return Fail("Litre fiyatı okunamadı.");
        if (total is null && price is null) return Fail("Tutar ya da litre fiyatı gerekli.");
        total ??= Math.Round(price!.Value * liters, 2, MidpointRounding.AwayFromZero);
        price ??= Math.Round(total.Value / liters, 3, MidpointRounding.AwayFromZero);

        bool isFull;
        switch (columns.ContainsKey(Normalize("Tam Depo")) ? Normalize(Cell("Tam Depo") ?? "") : "evet")
        {
            case "evet": isFull = true; break;
            case "hayir": isFull = false; break;
            default: return Fail("Tam Depo sütunu Evet ya da Hayır olmalı.");
        }

        bool missedPrevious;
        switch (Normalize(Cell("Önceki Dolum Eksik") ?? "hayır"))
        {
            case "evet": missedPrevious = true; break;
            case "hayir": missedPrevious = false; break;
            default: return Fail("Önceki Dolum Eksik sütunu Evet ya da Hayır olmalı.");
        }

        return new ParsedRow(record.Line, new Fillup
        {
            VehicleId = vehicle.Id,
            Date = date,
            Odometer = (int)km,
            FuelType = Cell("Yakıt") ?? vehicle.FuelType,
            UnitPrice = price.Value,
            TotalCost = total.Value,
            Liters = liters,
            IsFullTank = isFull,
            MissedPrevious = missedPrevious,
            Station = Cell("İstasyon"),
            Note = Cell("Not"),
        }, null);
    }

    /// <summary>
    /// "1.000,50", "1000.50" ve "38,7" biçimlerini okur. Virgül yoksa nokta, yalnız üçerli gruplarda ve alan üç
    /// ondalık almıyorsa binlik ayracıdır: tutarda "1.000" bin, litrede "27.914" yirmi yedi virgül dokuz yüz on dört.
    /// </summary>
    public static decimal? ParseNumber(string? text, int maxDecimals)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        var s = text.Trim().Replace("₺", "").Replace(" ", "").Replace("\u00A0", "");
        if (s.Contains(','))
            s = s.LastIndexOf('.') > s.LastIndexOf(',') ? s.Replace(",", "") : s.Replace(".", "").Replace(',', '.');
        else if (ThousandGroups().IsMatch(s) && (maxDecimals < 3 || s.Count(c => c == '.') > 1))
            s = s.Replace(".", "");
        return decimal.TryParse(s, NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var d)
            ? d : null;
    }

    [GeneratedRegex(@"^\d{1,3}(\.\d{3})+$")]
    private static partial Regex ThousandGroups();

    private static string Normalize(string s)
    {
        var sb = new StringBuilder();
        foreach (var c in s.Trim().ToLower(Validation.Tr))
        {
            var ascii = c switch { 'ı' => 'i', 'ş' => 's', 'ğ' => 'g', 'ü' => 'u', 'ö' => 'o', 'ç' => 'c', _ => c };
            if (char.IsAsciiLetterOrDigit(ascii)) sb.Append(ascii);
        }
        return sb.ToString();
    }

    private record Record(int Line, List<string> Cells);

    private static List<Record> ReadRecords(string text, out char delimiter)
    {
        var headerEnd = text.IndexOfAny(['\r', '\n']);
        var header = headerEnd < 0 ? text : text[..headerEnd];
        delimiter = new[] { ';', '\t', ',' }.MaxBy(d => header.Count(c => c == d));

        var records = new List<Record>();
        var cells = new List<string>();
        var cell = new StringBuilder();
        var quoted = false;
        int line = 1, startLine = 1;

        void EndRecord()
        {
            cells.Add(cell.ToString());
            cell.Clear();
            if (cells.Any(c => c.Trim().Length > 0)) records.Add(new Record(startLine, cells));
            cells = [];
        }

        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (c == '\n') line++;
            if (quoted)
            {
                if (c != '"') cell.Append(c);
                else if (i + 1 < text.Length && text[i + 1] == '"') { cell.Append('"'); i++; }
                else quoted = false;
            }
            else if (c == '"' && cell.Length == 0) quoted = true;
            else if (c == delimiter) { cells.Add(cell.ToString()); cell.Clear(); }
            else if (c == '\n') { EndRecord(); startLine = line; }
            else if (c != '\r') cell.Append(c);
        }
        EndRecord();
        return records;
    }
}
