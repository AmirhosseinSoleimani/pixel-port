using Microsoft.EntityFrameworkCore;
using PixelPort.Application;
using PixelPort.Application.Abstractions.Persistence;
using PixelPort.Application.Common.Errors;
using PixelPort.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);
var connection = builder.Configuration.GetConnectionString("Default")
    ?? throw new InvalidOperationException("Set ConnectionStrings__Default to a PostgreSQL connection string.");

builder.Services.AddDbContext<StoreDb>(options => options.UseNpgsql(connection));
builder.Services.AddScoped<IStoreDb>(services => services.GetRequiredService<StoreDb>());
builder.Services.AddApplication();
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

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
});

app.UseSwagger();
app.UseSwaggerUI();
app.UseStaticFiles();
app.MapControllers();
app.MapGet("/api/health", async (StoreDb db, CancellationToken ct) =>
    Results.Ok(new { status = await db.Database.CanConnectAsync(ct) ? "ok" : "unavailable" }));
app.MapFallbackToFile("index.html");

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<StoreDb>();
    await db.Database.MigrateAsync();
}

app.Run();

public partial class Program { }
