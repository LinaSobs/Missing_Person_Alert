using Microsoft.Extensions.Configuration;
using Npgsql;

namespace Tholana.Api.Data;

/// <summary>
/// Builds an Npgsql keyword/value connection string from Render's private PostgreSQL URL.
/// Npgsql expects keyword/value syntax; Render exposes a postgresql:// URI.
/// </summary>
public static class PostgreSqlConnectionStringFactory
{
    public static string Create(IConfiguration configuration)
    {
        var renderUrl = configuration["Database:PostgreSqlConnectionString"];
        if (string.IsNullOrWhiteSpace(renderUrl))
        {
            var localConnectionString = configuration.GetConnectionString("DefaultConnection");
            if (string.IsNullOrWhiteSpace(localConnectionString))
            {
                throw new InvalidOperationException(
                    "Database:PostgreSqlConnectionString or ConnectionStrings:DefaultConnection must be configured for PostgreSQL.");
            }

            return localConnectionString;
        }

        if (!Uri.TryCreate(renderUrl, UriKind.Absolute, out var uri) ||
            (uri.Scheme != "postgres" && uri.Scheme != "postgresql"))
        {
            throw new InvalidOperationException(
                "Database:PostgreSqlConnectionString must be a valid postgres:// or postgresql:// URI.");
        }

        var userInfo = Uri.UnescapeDataString(uri.UserInfo);
        var separator = userInfo.IndexOf(':');
        if (separator <= 0 || separator == userInfo.Length - 1)
        {
            throw new InvalidOperationException(
                "The PostgreSQL connection URI must include a username and password.");
        }

        var database = Uri.UnescapeDataString(uri.AbsolutePath.TrimStart('/'));
        if (string.IsNullOrWhiteSpace(database))
        {
            throw new InvalidOperationException(
                "The PostgreSQL connection URI must include a database name.");
        }

        var connection = new NpgsqlConnectionStringBuilder
        {
            Host = uri.Host,
            Port = uri.IsDefaultPort || uri.Port < 1 ? 5432 : uri.Port,
            Database = database,
            Username = userInfo[..separator],
            Password = userInfo[(separator + 1)..],
            SslMode = SslMode.Require
        };

        return connection.ConnectionString;
    }
}
