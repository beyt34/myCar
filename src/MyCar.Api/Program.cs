using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using MyCar.Api.Data;
using MyCar.Api.Features;

var builder = WebApplication.CreateBuilder(args);

var dataFolder = Path.GetFullPath(builder.Configuration["DataFolder"]!, builder.Environment.ContentRootPath);
var dbFile = Path.Combine(dataFolder, "mycar.db");
var backupFolder = Path.GetFullPath(builder.Configuration["BackupFolder"]!, builder.Environment.ContentRootPath);
var connection = new SqliteConnectionStringBuilder { DataSource = dbFile }.ToString();

builder.Services.AddDbContext<AppDb>(o => o.UseSqlite(connection));
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton(s => ActivatorUtilities.CreateInstance<Backups>(s, backupFolder));
builder.Services.AddHostedService<DailyBackup>();
builder.Services.AddProblemDetails();

var app = builder.Build();

Directory.CreateDirectory(dataFolder);
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDb>();
    // Yeni sürüm şemayı kayıtların üzerinde değiştirir; önceki sürüme dönmek için kopya gerekir.
    if (File.Exists(dbFile) && db.Database.GetPendingMigrations().Any())
        app.Services.GetRequiredService<Backups>().SaveBeforeMigration(db);
    db.Database.Migrate();
}

// Tarayıcı saklı sayfayı sormadan kullanırsa yeni sürüm görünmez.
var pages = new StaticFileOptions { OnPrepareResponse = c => c.Context.Response.Headers.CacheControl = "no-cache" };

app.UseExceptionHandler();
app.UseDefaultFiles();
app.UseStaticFiles(pages);
app.MapApi();
app.MapFallbackToFile("index.html", pages);
app.Run();
