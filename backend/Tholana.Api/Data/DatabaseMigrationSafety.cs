namespace Tholana.Api.Data;

/// <summary>
/// Prevents an InitialCreate migration from being applied over a database
/// whose schema was previously created with EnsureCreatedAsync.
/// </summary>
public static class DatabaseMigrationSafety
{
    public const string SqlServerInitialMigrationId = "20261214034434_InitialCreate";
    public const string MySqlInitialMigrationId = "20261214034438_InitialCreate";

    /// <summary>
    /// Migrations are safe to apply to an empty database or a database that
    /// already records this provider's InitialCreate migration. Existing
    /// untracked schemas stay in legacy mode until explicitly baselined.
    /// </summary>
    public static bool ShouldApplyMigrations(
        bool databaseHasTables,
        bool hasAppliedInitialMigration)
        => !databaseHasTables || hasAppliedInitialMigration;
}
