using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace PixelPort.Infrastructure.Persistence.Migrations;

[DbContext(typeof(StoreDb))]
public sealed class StoreDbModelSnapshot : ModelSnapshot
{
    protected override void BuildModel(ModelBuilder modelBuilder)
    {
        modelBuilder.HasAnnotation("ProductVersion", "8.0.8");
        modelBuilder.HasAnnotation("Relational:MaxIdentifierLength", 63);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(StoreDb).Assembly);
    }
}