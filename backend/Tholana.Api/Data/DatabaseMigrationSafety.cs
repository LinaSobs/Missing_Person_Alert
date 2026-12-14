namespace Tholana.Api.Data;

/// <summary>
/// Prevents an InitialCreate migration from being applied over a database
/// whose schema was previously created with EnsureCreatedAsync.
/// </summary>
public static class DatabaseMigrationSafety
{
    /// <summary>
    /// Migrations are safe to apply to an empty database or a database that
    /// already records at least one migration. Existing untracked schemas stay
    /// in legacy mode until an operator has explicitly baselined them.
    /// </summary>
    public static bool ShouldApplyMigrations(
        bool databaseHasTables,
        bool hasAppliedMigrations)
        => !databaseHasTables || hasAppliedMigrations;
}
