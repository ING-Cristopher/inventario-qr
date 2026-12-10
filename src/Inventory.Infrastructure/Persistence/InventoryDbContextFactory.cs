using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Inventory.Infrastructure.Persistence;

public sealed class InventoryDbContextFactory : IDesignTimeDbContextFactory<InventoryDbContext>
{
    public InventoryDbContext CreateDbContext(string[] args)
    {
        var conn = Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection")
            ?? "Host=localhost;Port=5435;Database=inventario_qr;Username=inventario_user;Password=design_time_only";

        var optionsBuilder = new DbContextOptionsBuilder<InventoryDbContext>();
        optionsBuilder.UseNpgsql(conn, npgsql =>
            npgsql.MigrationsAssembly(typeof(InventoryDbContext).Assembly.FullName))
            .UseSnakeCaseNamingConvention();

        return new InventoryDbContext(optionsBuilder.Options);
    }
}
