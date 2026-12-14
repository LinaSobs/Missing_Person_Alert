using Microsoft.Extensions.Configuration;
using Npgsql;
using Tholana.Api.Data;
using Xunit;

namespace Tholana.Api.Tests;

public sealed class PostgreSqlConnectionStringFactoryTests
{
    [Fact]
    public void Create_ParsesRenderPostgresUriAndRequiresTls()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Database:PostgreSqlConnectionString"] =
                    "postgresql://demo-user:p%40ss%3Aword@internal-host:5432/tholana_db"
            })
            .Build();

        var result = new NpgsqlConnectionStringBuilder(
            PostgreSqlConnectionStringFactory.Create(configuration));

        Assert.Equal("internal-host", result.Host);
        Assert.Equal(5432, result.Port);
        Assert.Equal("tholana_db", result.Database);
        Assert.Equal("demo-user", result.Username);
        Assert.Equal("p@ss:word", result.Password);
        Assert.Equal(SslMode.Require, result.SslMode);
    }

    [Fact]
    public void Create_UsesLocalKeywordValueConnectionStringWhenRenderUrlIsAbsent()
    {
        const string localConnectionString =
            "Host=localhost;Port=5432;Database=tholana;Username=dev;Password=dev-only";

        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = localConnectionString
            })
            .Build();

        Assert.Equal(
            localConnectionString,
            PostgreSqlConnectionStringFactory.Create(configuration));
    }

    [Fact]
    public void Create_RejectsMalformedRenderUrl()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Database:PostgreSqlConnectionString"] = "not-a-postgres-url"
            })
            .Build();

        Assert.Throws<InvalidOperationException>(
            () => PostgreSqlConnectionStringFactory.Create(configuration));
    }
}
