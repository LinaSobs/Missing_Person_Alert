using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Tholana.Api.Data;

namespace Tholana.Migrations.PostgreSql;

/// <summary>
/// Creates the shared context with PostgreSQL options for EF Core design-time commands.
/// The placeholder connection string is never opened during migration scaffolding.
/// </summary>
public sealed class PostgreSqlDesignTimeFactory : IDesignTimeDbContextFactory<TholanaDbContext>
{
    public TholanaDbContext CreateDbContext(string[] args)
    {
        var connectionString = args.FirstOrDefault()
            ?? "Host=localhost;Port=5432;Database=TholanaDesignTime;Username=design;Password=design-time-only";

        var options = new DbContextOptionsBuilder<TholanaDbContext>()
            .UseNpgsql(
                connectionString,
                postgres => postgres.MigrationsAssembly(
                    typeof(PostgreSqlDesignTimeFactory).Assembly.GetName().Name))
            .Options;

        return new TholanaDbContext(options);
    }
}
