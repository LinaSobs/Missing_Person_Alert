using Tholana.Api.Data;
using Xunit;

namespace Tholana.Api.Tests;

public sealed class DatabaseMigrationSafetyTests
{
    [Fact]
    public void EmptyDatabase_CanApplyInitialMigration()
    {
        var exception = Record.Exception(
            () => DatabaseMigrationSafety.EnsureCanApplyMigrations(
                databaseHasTables: false,
                hasAppliedMigrations: false));

        Assert.Null(exception);
    }

    [Fact]
    public void ExistingDatabaseWithMigrationHistory_CanApplyPendingMigrations()
    {
        var exception = Record.Exception(
            () => DatabaseMigrationSafety.EnsureCanApplyMigrations(
                databaseHasTables: true,
                hasAppliedMigrations: true));

        Assert.Null(exception);
    }

    [Fact]
    public void ExistingDatabaseWithoutMigrationHistory_IsBlocked()
    {
        var exception = Assert.Throws<InvalidOperationException>(
            () => DatabaseMigrationSafety.EnsureCanApplyMigrations(
                databaseHasTables: true,
                hasAppliedMigrations: false));

        Assert.Contains("protect existing data", exception.Message);
        Assert.Contains("docs/DATABASE_MIGRATIONS.md", exception.Message);
    }
}
