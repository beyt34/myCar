using System.Text;
using Microsoft.EntityFrameworkCore;
using MyCar.Api.Data;

namespace MyCar.Api.Features;

public record VehicleInput(
    string? Name, string? Make, string? Model, int? Year, string? Plate, decimal? TankCapacity, string? FuelType, bool IsActive = true);

public record FillupInput(
    DateTime Date, int Odometer, string? FuelType, decimal UnitPrice, decimal TotalCost, decimal Liters,
    bool IsFullTank, string? Station, string? Note, bool MissedPrevious = false);

/// <param name="Distance">Önceki dolumdan bu yana gidilen km.</param>
/// <param name="Consumption">Dolumun içinde bulunduğu tam depo aralığının tüketimi, L/100 km. Aralık kapanmadıysa null.</param>
public record FillupItem(
    int Id, DateTime Date, int Odometer, string FuelType, decimal UnitPrice, decimal TotalCost, decimal Liters,
    bool IsFullTank, bool MissedPrevious, string? Station, string? Note, int? Distance, decimal? Consumption);

public record History(IReadOnlyList<FillupItem> Items, IReadOnlyList<MonthSummary> Months, NextFillup? Next);

public record ImportInput(string? Csv, bool Commit);

public record ImportRow(
    int Line, string Status, string? Message, DateTime? Date, int? Odometer, decimal? UnitPrice, decimal? TotalCost, decimal? Liters);

/// <param name="After">Aktarımdan sonra aracın bütün kayıtlarının toplamı. Drivvo'daki toplamlarla karşılaştırılır.</param>
public record ImportResult(bool Committed, int NewCount, int DuplicateCount, int ErrorCount, IReadOnlyList<ImportRow> Rows, Report? After);

public static class Endpoints
{
    public static void MapApi(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api");

        api.MapGet("/vehicles", async (AppDb db) =>
            await db.Vehicles.AsNoTracking().OrderByDescending(v => v.IsActive).ThenBy(v => v.Name).ToListAsync());
        api.MapPost("/vehicles", (VehicleInput input, AppDb db, TimeProvider clock) => SaveVehicle(null, input, db, clock));
        api.MapPut("/vehicles/{id:int}", (int id, VehicleInput input, AppDb db, TimeProvider clock) => SaveVehicle(id, input, db, clock));
        api.MapDelete("/vehicles/{id:int}", DeleteVehicle);

        api.MapGet("/vehicles/{id:int}/fillups", GetHistory);
        api.MapPost("/vehicles/{id:int}/fillups", CreateFillup);
        api.MapPut("/fillups/{id:int}", UpdateFillup);
        api.MapDelete("/fillups/{id:int}", async (int id, AppDb db) =>
            await db.Fillups.Where(f => f.Id == id).ExecuteDeleteAsync() == 0 ? Results.NotFound() : Results.NoContent());

        api.MapGet("/vehicles/{id:int}/report", GetReport);
        api.MapGet("/vehicles/{id:int}/export.csv", ExportCsv);
        api.MapPost("/vehicles/{id:int}/import", ImportCsv);
        api.MapGet("/backup", Backup);
        api.MapGet("/backup/latest", (Backups backups) => new { date = backups.Latest });
        api.MapServices();

        api.Map("/{**rest}", () => Results.NotFound());
    }

    internal static string? Clean(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    private static async Task<IResult> SaveVehicle(int? id, VehicleInput input, AppDb db, TimeProvider clock)
    {
        var vehicle = id is null ? new Vehicle() : await db.Vehicles.FindAsync(id.Value);
        if (vehicle is null) return Results.NotFound();

        vehicle.Name = Clean(input.Name) ?? "";
        vehicle.Make = Clean(input.Make);
        vehicle.Model = Clean(input.Model);
        vehicle.Year = input.Year;
        vehicle.Plate = Clean(input.Plate);
        vehicle.TankCapacity = input.TankCapacity;
        vehicle.FuelType = Clean(input.FuelType) ?? "";
        vehicle.IsActive = input.IsActive;

        var errors = Validation.Check(vehicle, clock.GetLocalNow().DateTime);
        if (errors.Count > 0) return Results.ValidationProblem(errors);

        if (id is null) db.Vehicles.Add(vehicle);
        await db.SaveChangesAsync();
        return Results.Ok(vehicle);
    }

    private static async Task<IResult> DeleteVehicle(int id, AppDb db)
    {
        if (await db.Fillups.AnyAsync(f => f.VehicleId == id) || await db.Services.AnyAsync(s => s.VehicleId == id))
            return Results.Problem("Yakıt ya da bakım kaydı olan araç silinemez. Aracı pasif yapabilirsin.", statusCode: StatusCodes.Status409Conflict);
        return await db.Vehicles.Where(v => v.Id == id).ExecuteDeleteAsync() == 0 ? Results.NotFound() : Results.NoContent();
    }

    private static async Task<IResult> GetHistory(int id, AppDb db)
    {
        if (!await db.Vehicles.AnyAsync(v => v.Id == id)) return Results.NotFound();

        var sorted = FuelMath.Sort(await db.FillupsOf(id));
        var consumption = FuelMath.Intervals(sorted).SelectMany(i => i.Fillups.Select(f => (f.Id, i.Consumption))).ToDictionary();
        var items = sorted.Select((f, i) => new FillupItem(
            f.Id, f.Date, f.Odometer, f.FuelType, f.UnitPrice, f.TotalCost, f.Liters, f.IsFullTank, f.MissedPrevious, f.Station, f.Note,
            i == 0 ? null : f.Odometer - sorted[i - 1].Odometer,
            consumption.TryGetValue(f.Id, out var c) ? c : null)).Reverse().ToList();
        return Results.Ok(new History(items, FuelMath.BuildReport(sorted).Months, FuelMath.Next(sorted)));
    }

    private static async Task<IResult> CreateFillup(int id, FillupInput input, AppDb db, TimeProvider clock)
    {
        if (!await db.Vehicles.AnyAsync(v => v.Id == id)) return Results.NotFound();
        var fillup = new Fillup { VehicleId = id };
        return await SaveFillup(fillup, input, db, clock) ?? Results.Ok(new { fillup.Id });
    }

    private static async Task<IResult> UpdateFillup(int id, FillupInput input, AppDb db, TimeProvider clock)
    {
        var fillup = await db.Fillups.FindAsync(id);
        if (fillup is null) return Results.NotFound();
        return await SaveFillup(fillup, input, db, clock) ?? Results.Ok(new { fillup.Id });
    }

    /// <summary>Hata varsa yanıtı, kaydedildiyse null döner.</summary>
    private static async Task<IResult?> SaveFillup(Fillup fillup, FillupInput input, AppDb db, TimeProvider clock)
    {
        fillup.Date = DateTime.SpecifyKind(input.Date, DateTimeKind.Unspecified);
        fillup.Odometer = input.Odometer;
        fillup.FuelType = Clean(input.FuelType) ?? "";
        fillup.UnitPrice = input.UnitPrice;
        fillup.TotalCost = input.TotalCost;
        fillup.Liters = input.Liters;
        fillup.IsFullTank = input.IsFullTank;
        fillup.MissedPrevious = input.MissedPrevious;
        fillup.Station = Clean(input.Station);
        fillup.Note = Clean(input.Note);

        var errors = Validation.Check(fillup, clock.GetLocalNow().DateTime);
        if (errors.Count == 0)
        {
            var others = (await db.OdometerRecordsOf(fillup.VehicleId)).Where(o => o is not Fillup f || f.Id != fillup.Id);
            if (Validation.CheckOdometer(fillup, others) is { } message) errors["odometer"] = [message];
        }
        if (errors.Count > 0) return Results.ValidationProblem(errors);

        if (fillup.Id == 0) db.Fillups.Add(fillup);
        await db.SaveChangesAsync();
        return null;
    }

    private static async Task<IResult> GetReport(int id, DateOnly? from, DateOnly? to, AppDb db)
    {
        var vehicle = await db.Vehicles.AsNoTracking().FirstOrDefaultAsync(v => v.Id == id);
        if (vehicle is null) return Results.NotFound();
        return Results.Ok(FuelMath.BuildReport(await db.FillupsOf(id), from, to, vehicle.TankCapacity, await db.ServicesOf(id)));
    }

    private static async Task<IResult> ExportCsv(int id, AppDb db, TimeProvider clock)
    {
        var vehicle = await db.Vehicles.AsNoTracking().FirstOrDefaultAsync(v => v.Id == id);
        if (vehicle is null) return Results.NotFound();
        var csv = FillupCsv.Write(FuelMath.Sort(await db.FillupsOf(id)));
        // BOM olmadan Excel Türkçe karakterleri bozar.
        byte[] bytes = [.. Encoding.UTF8.Preamble, .. Encoding.UTF8.GetBytes(csv)];
        return Results.File(bytes, "text/csv; charset=utf-8", $"mycar-fillups-{vehicle.Name}-{clock.GetLocalNow():yyyy-MM-dd}.csv");
    }

    private static async Task<IResult> ImportCsv(int id, ImportInput input, AppDb db, TimeProvider clock)
    {
        var vehicle = await db.Vehicles.AsNoTracking().FirstOrDefaultAsync(v => v.Id == id);
        if (vehicle is null) return Results.NotFound();

        var existing = await db.FillupsOf(id);
        var known = existing.Select(Key).ToHashSet();
        var now = clock.GetLocalNow().DateTime;

        var parsed = FillupCsv.Parse(input.Csv ?? "", vehicle);
        var inFile = parsed.Where(r => r.Fillup is not null).Select(r => Key(r.Fillup!)).ToHashSet();
        var duplicates = new HashSet<int>();
        var errors = new Dictionary<int, string>();
        var fresh = new List<(int Line, Fillup Fillup)>();
        foreach (var row in parsed)
        {
            if (row.Fillup is not { } f) errors[row.Line] = row.Error!;
            else if (Validation.Check(f, now) is { Count: > 0 } invalid) errors[row.Line] = invalid.Values.First()[0];
            else if (!known.Add(Key(f))) duplicates.Add(row.Line);
            // Kayıtlı dolum dosyada aynen duruyorsa bu satır ek dolumdur; durmuyorsa litresi değiştirilmiştir.
            else if (existing.Find(o => o.Date.Date == f.Date.Date && o.Odometer == f.Odometer && !inFile.Contains(Key(o))) is { } same)
                errors[row.Line] = $"Aynı gün ve km'de {same.Liters.ToString("0.###", Validation.Tr)} litrelik kayıt var. Litreyi değiştirmek için kaydı uygulamada düzenle.";
            else fresh.Add((row.Line, f));
        }

        List<Fillup> merged = [.. existing, .. fresh.Select(x => x.Fillup)];
        List<IOdometerRecord> records = [.. merged, .. await db.ServicesOf(id)];
        foreach (var (line, f) in fresh)
            if (Validation.CheckOdometer(f, records.Where(o => !ReferenceEquals(o, f))) is { } message) errors[line] = message;

        var commit = input.Commit && errors.Count == 0 && fresh.Count > 0;
        if (commit)
        {
            db.Fillups.AddRange(fresh.Select(x => x.Fillup));
            await db.SaveChangesAsync();
        }

        var rows = parsed.Select(r => new ImportRow(
            r.Line,
            errors.ContainsKey(r.Line) ? "error" : duplicates.Contains(r.Line) ? "duplicate" : "new",
            errors.GetValueOrDefault(r.Line),
            r.Fillup?.Date, r.Fillup?.Odometer, r.Fillup?.UnitPrice, r.Fillup?.TotalCost, r.Fillup?.Liters)).ToList();
        return Results.Ok(new ImportResult(
            commit, rows.Count(r => r.Status == "new"), duplicates.Count, errors.Count, rows,
            errors.Count == 0 ? FuelMath.BuildReport(merged) : null));

        // Saat karşılaştırılmaz: ekran görüntüsünden aktarılan kayıtta saat bilgisi yoktur.
        static (DateTime, int, decimal) Key(Fillup f) => (f.Date.Date, f.Odometer, f.Liters);
    }

    private static IResult Backup(AppDb db, TimeProvider clock)
    {
        var path = Path.Combine(Path.GetTempPath(), $"mycar-backup-{Guid.NewGuid():N}.db");
        db.BackupTo(path);
        var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None, 81920, FileOptions.DeleteOnClose | FileOptions.Asynchronous);
        return Results.File(stream, "application/vnd.sqlite3", $"mycar-backup-{clock.GetLocalNow():yyyy-MM-dd-HHmm}.db");
    }
}
