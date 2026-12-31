using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace MyCar.Api.Data;

public class AppDb(DbContextOptions<AppDb> options) : DbContext(options)
{
    public DbSet<Vehicle> Vehicles => Set<Vehicle>();
    public DbSet<Fillup> Fillups => Set<Fillup>();
    public DbSet<Service> Services => Set<Service>();
    public DbSet<ServiceItem> ServiceItems => Set<ServiceItem>();
    public DbSet<Reminder> Reminders => Set<Reminder>();

    public Task<List<Fillup>> FillupsOf(int vehicleId) =>
        Fillups.AsNoTracking().Where(f => f.VehicleId == vehicleId).ToListAsync();

    public Task<List<Service>> ServicesOf(int vehicleId) =>
        Services.AsNoTracking().Include(s => s.Items).Where(s => s.VehicleId == vehicleId).ToListAsync();

    public async Task<List<IOdometerRecord>> OdometerRecordsOf(int vehicleId) =>
        [.. await FillupsOf(vehicleId), .. await ServicesOf(vehicleId)];

    /// <summary>Kayıt yazılırken de tutarlı kopya için SQLite'ın kendi yedekleme arayüzü kullanılır.</summary>
    public void BackupTo(string path)
    {
        Database.OpenConnection();
        using var target = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Pooling = false }.ToString());
        target.Open();
        ((SqliteConnection)Database.GetDbConnection()).BackupDatabase(target);
    }

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<Fillup>(e =>
        {
            e.HasIndex(f => new { f.VehicleId, f.Odometer });
            e.HasOne<Vehicle>().WithMany().HasForeignKey(f => f.VehicleId).OnDelete(DeleteBehavior.Restrict);
        });
        model.Entity<Service>(e =>
        {
            e.HasIndex(s => new { s.VehicleId, s.Odometer });
            e.HasOne<Vehicle>().WithMany().HasForeignKey(s => s.VehicleId).OnDelete(DeleteBehavior.Restrict);
            e.HasMany(s => s.Items).WithOne().HasForeignKey(i => i.ServiceId).OnDelete(DeleteBehavior.Cascade);
        });
        model.Entity<Reminder>().HasOne<Vehicle>().WithMany().HasForeignKey(r => r.VehicleId).OnDelete(DeleteBehavior.Cascade);
    }
}
