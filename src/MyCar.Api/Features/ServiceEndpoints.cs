using Microsoft.EntityFrameworkCore;
using MyCar.Api.Data;

namespace MyCar.Api.Features;

public record ServiceLine(string? Name, decimal Cost);

public record ServiceInput(DateTime Date, int Odometer, IReadOnlyList<ServiceLine>? Items, string? Place, string? Note);

public record ServiceEntry(
    int Id, DateTime Date, int Odometer, IReadOnlyList<ServiceLine> Items, decimal TotalCost, string? Place, string? Note);

public record ReminderInput(string? ItemName, int? EveryKm, int? EveryMonths, DateTime? BaseDate, int? BaseOdometer);

public record OdometerReading(DateTime Date, int Odometer) : IOdometerRecord;

/// <param name="ItemNames">Formda önerilen kalemler: hazır liste ve daha önce yazılanlar.</param>
/// <param name="Current">Aracın yakıt ve bakım kayıtlarındaki son km'si.</param>
public record ServiceHistory(
    IReadOnlyList<ServiceEntry> Items, IReadOnlyList<ReminderStatus> Reminders, IReadOnlyList<string> ItemNames, OdometerReading? Current);

public static class ServiceEndpoints
{
    public static void MapServices(this IEndpointRouteBuilder api)
    {
        api.MapGet("/vehicles/{id:int}/services", GetServices);
        api.MapPost("/vehicles/{id:int}/services", CreateService);
        api.MapPut("/services/{id:int}", UpdateService);
        api.MapDelete("/services/{id:int}", async (int id, AppDb db) =>
            await db.Services.Where(s => s.Id == id).ExecuteDeleteAsync() == 0 ? Results.NotFound() : Results.NoContent());

        api.MapPost("/vehicles/{id:int}/reminders", CreateReminder);
        api.MapPut("/reminders/{id:int}", UpdateReminder);
        api.MapDelete("/reminders/{id:int}", async (int id, AppDb db) =>
            await db.Reminders.Where(r => r.Id == id).ExecuteDeleteAsync() == 0 ? Results.NotFound() : Results.NoContent());
    }

    private static string CleanName(string? s) => string.Join(' ', (s ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    private static async Task<IResult> GetServices(int id, AppDb db, TimeProvider clock)
    {
        if (!await db.Vehicles.AnyAsync(v => v.Id == id)) return Results.NotFound();

        var services = await db.ServicesOf(id);
        var fillups = FuelMath.Sort(await db.FillupsOf(id));
        var reminders = await db.Reminders.AsNoTracking().Where(r => r.VehicleId == id).ToListAsync();
        var used = await db.ServiceItems.Select(i => i.Name).Union(db.Reminders.Select(r => r.ItemName)).ToListAsync();
        var current = ServiceMath.Current([.. fillups, .. services]);
        return Results.Ok(new ServiceHistory(
            [.. services.OrderByDescending(s => s.Odometer).ThenByDescending(s => s.Date).ThenByDescending(s => s.Id).Select(s => new ServiceEntry(
                s.Id, s.Date, s.Odometer, [.. s.Items.OrderBy(i => i.Id).Select(i => new ServiceLine(i.Name, i.Cost))], s.TotalCost, s.Place, s.Note))],
            ServiceMath.Reminders(reminders, services, fillups, clock.GetLocalNow().DateTime),
            [.. ServiceMath.CommonItems.Concat(used).Distinct(Validation.Names).Order(Validation.Names)],
            current is null ? null : new OdometerReading(current.Date, current.Odometer)));
    }

    private static async Task<IResult> CreateService(int id, ServiceInput input, AppDb db, TimeProvider clock)
    {
        if (!await db.Vehicles.AnyAsync(v => v.Id == id)) return Results.NotFound();
        return await SaveService(new Service { VehicleId = id }, input, db, clock);
    }

    private static async Task<IResult> UpdateService(int id, ServiceInput input, AppDb db, TimeProvider clock)
    {
        var service = await db.Services.Include(s => s.Items).FirstOrDefaultAsync(s => s.Id == id);
        return service is null ? Results.NotFound() : await SaveService(service, input, db, clock);
    }

    private static async Task<IResult> SaveService(Service service, ServiceInput input, AppDb db, TimeProvider clock)
    {
        service.Date = DateTime.SpecifyKind(input.Date.Date, DateTimeKind.Unspecified);
        service.Odometer = input.Odometer;
        service.Place = Endpoints.Clean(input.Place);
        service.Note = Endpoints.Clean(input.Note);
        service.Items = [.. (input.Items ?? []).Select(i => new ServiceItem { Name = CleanName(i.Name), Cost = i.Cost })];

        var errors = Validation.Check(service, clock.GetLocalNow().DateTime);
        if (errors.Count == 0)
        {
            var others = (await db.OdometerRecordsOf(service.VehicleId)).Where(o => o is not Service s || s.Id != service.Id);
            if (Validation.CheckOdometer(service, others) is { } message) errors["odometer"] = [message];
        }
        if (errors.Count > 0) return Results.ValidationProblem(errors);

        if (service.Id == 0) db.Services.Add(service);
        await db.SaveChangesAsync();
        return Results.Ok(new { service.Id });
    }

    private static async Task<IResult> CreateReminder(int id, ReminderInput input, AppDb db, TimeProvider clock)
    {
        if (!await db.Vehicles.AnyAsync(v => v.Id == id)) return Results.NotFound();
        return await SaveReminder(new Reminder { VehicleId = id }, input, db, clock);
    }

    private static async Task<IResult> UpdateReminder(int id, ReminderInput input, AppDb db, TimeProvider clock)
    {
        var reminder = await db.Reminders.FindAsync(id);
        return reminder is null ? Results.NotFound() : await SaveReminder(reminder, input, db, clock);
    }

    private static async Task<IResult> SaveReminder(Reminder reminder, ReminderInput input, AppDb db, TimeProvider clock)
    {
        reminder.ItemName = CleanName(input.ItemName);
        reminder.EveryKm = input.EveryKm;
        reminder.EveryMonths = input.EveryMonths;
        reminder.BaseDate = input.BaseDate is { } date ? DateTime.SpecifyKind(date.Date, DateTimeKind.Unspecified) : null;
        reminder.BaseOdometer = input.BaseOdometer;

        var records = await db.OdometerRecordsOf(reminder.VehicleId);
        var hasRecord = records.OfType<Service>().Any(s => ServiceMath.HasItem(s, reminder.ItemName));
        var errors = Validation.Check(reminder, hasRecord, ServiceMath.Current(records)?.Odometer, clock.GetLocalNow().DateTime);
        if (reminder is { BaseDate: { } doneAt, BaseOdometer: { } km } && !errors.ContainsKey("baseDate") && !errors.ContainsKey("baseOdometer")
            && Validation.CheckOdometer(new OdometerReading(doneAt, km), records) is { } message) errors["baseOdometer"] = [message];

        var others = await db.Reminders.AsNoTracking().Where(r => r.VehicleId == reminder.VehicleId && r.Id != reminder.Id).ToListAsync();
        if (others.Any(r => Validation.Names.Equals(r.ItemName, reminder.ItemName)))
            errors["itemName"] = ["Bu kalemin hatırlatması zaten var."];
        if (errors.Count > 0) return Results.ValidationProblem(errors);

        if (reminder.Id == 0) db.Reminders.Add(reminder);
        await db.SaveChangesAsync();
        return Results.Ok(new { reminder.Id });
    }
}
