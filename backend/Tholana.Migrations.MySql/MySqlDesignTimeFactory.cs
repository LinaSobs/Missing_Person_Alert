using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Tholana.Api.Data;

namespace Tholana.Migrations.MySql;

/// <summary>
/// Creates the shared context with the Huawei RDS MySQL provider only for EF Core design-time commands.
/// The placeholder connection string is never opened during migration scaffolding.
/// </summary>
public sealed class MySqlDesignTimeFactory : IDesignTimeDbContextFactory<TholanaDbContext>
{
    public TholanaDbContext CreateDbContext(string[] args)
    {
        var connectionString = args.FirstOrDefault()
            ?? "Server=localhost;Port=3306;Database=TholanaDesignTime;User=design;Password=design-time-only";

        var serverVersion = new MySqlServerVersion(new Version(8, 0, 36));
        var options = new DbContextOptionsBuilder<TholanaDbContext>()
            .UseMySql(
                connectionString,
                serverVersion,
                mySql => mySql.MigrationsAssembly(
                    typeof(MySqlDesignTimeFactory).Assembly.GetName().Name))
            .Options;

        return new TholanaDbContext(options);
    }
}
