using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Tholana.Api.Data;

namespace Tholana.Migrations.SqlServer;

/// <summary>
/// Creates the shared context with SQL Server options only for EF Core design-time commands.
/// The placeholder connection string is never opened during migration scaffolding.
/// </summary>
public sealed class SqlServerDesignTimeFactory : IDesignTimeDbContextFactory<TholanaDbContext>
{
    public TholanaDbContext CreateDbContext(string[] args)
    {
        var connectionString = args.FirstOrDefault()
            ?? "Server=(localdb)\\MSSQLLocalDB;Database=TholanaDesignTime;Trusted_Connection=True;TrustServerCertificate=True";

        var options = new DbContextOptionsBuilder<TholanaDbContext>()
            .UseSqlServer(
                connectionString,
                sqlServer => sqlServer.MigrationsAssembly(
                    typeof(SqlServerDesignTimeFactory).Assembly.GetName().Name))
            .Options;

        return new TholanaDbContext(options);
    }
}
