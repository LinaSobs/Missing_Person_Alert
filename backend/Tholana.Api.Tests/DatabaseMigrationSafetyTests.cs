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
            hasAppliedInitialMigration: false));
    }

    [Fact]
    public void ExistingDatabaseWithMigrationHistory_CanApplyPendingMigrations()
    {
        Assert.True(DatabaseMigrationSafety.ShouldApplyMigrations(
            databaseHasTables: true,
            hasAppliedInitialMigration: true));
    }

    [Fact]
    public void ExistingDatabaseWithoutMigrationHistory_RemainsInLegacyMode()
    {
        Assert.False(DatabaseMigrationSafety.ShouldApplyMigrations(
            databaseHasTables: true,
            hasAppliedInitialMigration: false));
    }

    [Theory]
    [InlineData("SqlServer", DatabaseMigrationSafety.SqlServerInitialMigrationId)]
    [InlineData("MySql", DatabaseMigrationSafety.MySqlInitialMigrationId)]
    [InlineData("PostgreSql", DatabaseMigrationSafety.PostgreSqlInitialMigrationId)]
    public void GetInitialMigrationId_ReturnsProviderSpecificId(string provider, string expected)
    {
        Assert.Equal(expected, DatabaseMigrationSafety.GetInitialMigrationId(provider));
    }

    [Fact]
    public void GetInitialMigrationId_RejectsUnsupportedProvider()
    {
        Assert.Throws<NotSupportedException>(
            () => DatabaseMigrationSafety.GetInitialMigrationId("Oracle"));
    }
}
