using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Tholana.Api.Models;

namespace Tholana.Api.Data;

public static class DatabaseSeeder
{
    private static readonly string[] Roles =
    [
        "Member",
        "Reporter",
        "Moderator",
        "Administrator"
    ];

    public static async Task InitializeAsync(
        IServiceProvider services,
        IConfiguration configuration)
    {
        using var scope = services.CreateScope();

        var database = scope.ServiceProvider
            .GetRequiredService<TholanaDbContext>();

        // Create the database itself if it does not exist yet. Migrations create its schema.
        var creator = database.Database.GetService<IRelationalDatabaseCreator>();
        if (!await creator.ExistsAsync())
        {
            await creator.CreateAsync();
        }

        // Never apply InitialCreate over tables created by EnsureCreatedAsync. Existing databases
        // without migration history remain in legacy mode until an operator explicitly baselines
        // them after a backup and schema comparison. This keeps an existing deployment available.
        var databaseHasTables = await creator.HasTablesAsync();
        var databaseProvider = configuration["Database:Provider"] ?? "SqlServer";
        var initialMigrationId = databaseProvider.Equals("MySql", StringComparison.OrdinalIgnoreCase)
            ? DatabaseMigrationSafety.MySqlInitialMigrationId
            : DatabaseMigrationSafety.SqlServerInitialMigrationId;
        var appliedMigrations = await database.Database.GetAppliedMigrationsAsync();
        var hasAppliedInitialMigration = appliedMigrations.Contains(initialMigrationId, StringComparer.Ordinal);
        var loggerFactory = scope.ServiceProvider.GetRequiredService<ILoggerFactory>();
        var logger = loggerFactory.CreateLogger("Tholana.Api.Data.DatabaseSeeder");

        if (DatabaseMigrationSafety.ShouldApplyMigrations(databaseHasTables, hasAppliedInitialMigration))
        {
            await database.Database.MigrateAsync();
        }
        else
        {
            logger.LogWarning(
                "The database contains tables but no EF Core migration history. " +
                "Migrations were skipped; the database remains in legacy mode. " +
                "Back up and baseline it using docs/DATABASE_MIGRATIONS.md before relying on future schema migrations.");
        }

        // Create application roles when they do not already exist.
        var roleManager = scope.ServiceProvider
            .GetRequiredService<RoleManager<IdentityRole>>();

        foreach (var role in Roles)
        {
            if (!await roleManager.RoleExistsAsync(role))
            {
                var result = await roleManager.CreateAsync(
                    new IdentityRole(role));

                if (!result.Succeeded)
                {
                    throw new InvalidOperationException(
                        $"Could not create role {role}: " +
                        string.Join(
                            ", ",
                            result.Errors.Select(error => error.Description)));
                }
            }
        }

        // Administrator account creation is disabled unless explicitly enabled
        // through configuration or environment variables.
        if (!configuration.GetValue<bool>("SeedAdmin:Enabled"))
        {
            return;
        }

        var email = configuration["SeedAdmin:Email"];
        var password = configuration["SeedAdmin:Password"];

        if (string.IsNullOrWhiteSpace(email) ||
            string.IsNullOrWhiteSpace(password))
        {
            throw new InvalidOperationException(
                "SeedAdmin is enabled but its email or password is missing.");
        }

        var userManager = scope.ServiceProvider
            .GetRequiredService<UserManager<AppUser>>();

        var admin = await userManager.FindByEmailAsync(email);

        if (admin is null)
        {
            admin = new AppUser
            {
                UserName = email,
                Email = email,
                DisplayName = "Tholana Administrator",
                EmailConfirmed = true
            };

            var created = await userManager.CreateAsync(admin, password);

            if (!created.Succeeded)
            {
                throw new InvalidOperationException(
                    "Could not create the configured administrator: " +
                    string.Join(
                        ", ",
                        created.Errors.Select(error => error.Description)));
            }
        }

        // Ensure the configured account has the Administrator role.
        if (!await userManager.IsInRoleAsync(admin, "Administrator"))
        {
            var roleResult = await userManager.AddToRoleAsync(
                admin,
                "Administrator");

            if (!roleResult.Succeeded)
            {
                throw new InvalidOperationException(
                    "Could not assign the Administrator role: " +
                    string.Join(
                        ", ",
                        roleResult.Errors.Select(error => error.Description)));
            }
        }

        // Disable the old development moderator account if it exists.
        // This prevents outdated starter credentials from remaining usable.
        var legacyModerator = await userManager.FindByEmailAsync(
            "moderator@missingpersonalert.local");

        if (legacyModerator is not null &&
            !string.Equals(
                legacyModerator.Email,
                email,
                StringComparison.OrdinalIgnoreCase))
        {
            if (await userManager.IsInRoleAsync(
                    legacyModerator, "Moderator"))
            {
                await userManager.RemoveFromRoleAsync(
                    legacyModerator, "Moderator");
            }

            if (!legacyModerator.LockoutEnabled)
            {
                await userManager.SetLockoutEnabledAsync(
                    legacyModerator, true);
            }

            await userManager.SetLockoutEndDateAsync(
                legacyModerator, DateTimeOffset.MaxValue);
        }
    }
}