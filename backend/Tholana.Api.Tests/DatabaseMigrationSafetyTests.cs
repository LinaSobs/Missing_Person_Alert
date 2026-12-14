using Tholana.Api.Data;
using Xunit;

namespace Tholana.Api.Tests;

public sealed class DatabaseMigrationSafetyTests
{
    [Fact]
    public void EmptyDatabase_CanApplyInitialMigration()
    {
        Assert.True(DatabaseMigrationSafety.ShouldApplyMigrations(
            databaseHasTables: false,
            hasAppliedMigrations: false));
    }

    [Fact]
    public void ExistingDatabaseWithMigrationHistory_CanApplyPendingMigrations()
    {
        Assert.True(DatabaseMigrationSafety.ShouldApplyMigrations(
            databaseHasTables: true,
            hasAppliedMigrations: true));
    }

    [Fact]
    public void ExistingDatabaseWithoutMigrationHistory_RemainsInLegacyMode()
    {
        Assert.False(DatabaseMigrationSafety.ShouldApplyMigrations(
            databaseHasTables: true,
            hasAppliedMigrations: false));
    }
}
