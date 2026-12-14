namespace Tholana.Api.Data;

/// <summary>
/// Prevents an InitialCreate migration from being applied over a database
/// whose schema was previously created with EnsureCreatedAsync.
/// </summary>
public static class DatabaseMigrationSafety
{
    public static void EnsureCanApplyMigrations(
        bool databaseHasTables,
        bool hasAppliedMigrations)
    {
        if (databaseHasTables && !hasAppliedMigrations)
        {
            throw new InvalidOperationException(
                "Tholana found existing database tables but no EF Core migration history. " +
                "Automatic migrations were stopped to protect existing data. " +
                "Back up the database, verify its schema against the InitialCreate migration, " +
                "and follow docs/DATABASE_MIGRATIONS.md to baseline it. Do not drop the database.");
        }
    }
}
