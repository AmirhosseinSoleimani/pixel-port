using Microsoft.EntityFrameworkCore;
using PixelPort.Application;
using PixelPort.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);
var connection = builder.Configuration.GetConnectionString("Default")
    ?? throw new InvalidOperationException("Set ConnectionStrings__Default to a PostgreSQL connection string.");
builder.Services.AddDbContext<StoreDb>(options => options.UseNpgsql(connection));
builder.Services.AddScoped<IStoreDb>(services => services.GetRequiredService<StoreDb>());
builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<CatalogService>();
builder.Services.AddScoped<CommerceService>();
builder.Services.AddScoped<AdminService>();
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

// Swagger is intentionally accessible in the single deployed environment.
// The insecure demo OTP is guarded separately at the authentication endpoints.
app.Use(async (http, next) =>
{
    try { await next(); }
    catch (AppException error)
    {
        if (http.Response.HasStarted) throw;
        http.Response.StatusCode = error.StatusCode;
        await http.Response.WriteAsJsonAsync(new { error = error.Message, status = error.StatusCode });
    }
    catch (DbUpdateException error)
    {
        app.Logger.LogWarning(error, "Database constraint failed");
        if (http.Response.HasStarted) throw;
        http.Response.StatusCode = 409;
        await http.Response.WriteAsJsonAsync(new { error = "Database constraint conflict.", status = 409 });
    }
    catch (Exception error)
    {
        app.Logger.LogError(error, "Unhandled API error");
        if (http.Response.HasStarted) throw;
        http.Response.StatusCode = 500;
        await http.Response.WriteAsJsonAsync(new { error = "Unexpected server error.", status = 500 });
    }
});

// HTTPS/TLS termination belongs to Nginx when enabled; do not redirect
// HTTP requests received over the existing port 8083 deployment.
app.UseSwagger();
app.UseSwaggerUI();
app.UseStaticFiles();
app.MapControllers();
app.MapGet("/api/health", async (StoreDb db, CancellationToken ct) =>
    Results.Ok(new { status = (await db.Database.CanConnectAsync(ct)) ? "ok" : "unavailable" }));
app.MapFallbackToFile("index.html");

// Migrations and demo seeding run once on each startup; the seeder skips existing rows.
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<StoreDb>();
    await db.Database.MigrateAsync();
    if (app.Configuration.GetValue("Demo:SeedCatalog", true))
        await DemoSeed.SeedAsync(db, app.Configuration["Demo:AdminPhone"]);
}

app.Run();

// WebApplicationFactory test hosts can access the entry point.
public partial class Program { }
