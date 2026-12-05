using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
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

        // Create the database if it does not already exist.
        await database.Database.EnsureCreatedAsync();

        // Ensure older local coursework databases have the optional
        // sighting map-coordinate and contact-publication columns.
        // These statements do nothing when the columns already exist.
        // This compatibility SQL is T-SQL, so it only runs on SQL Server. A new MySQL database is
        // created complete by EnsureCreated above.
        if (database.Database.IsSqlServer())
            await database.Database.ExecuteSqlRawAsync("""
            IF OBJECT_ID(N'dbo.Sightings', N'U') IS NOT NULL
                AND COL_LENGTH(N'dbo.Sightings', N'SightingLatitude') IS NULL
                ALTER TABLE dbo.Sightings ADD SightingLatitude float NULL;

            IF OBJECT_ID(N'dbo.Sightings', N'U') IS NOT NULL
                AND COL_LENGTH(N'dbo.Sightings', N'SightingLongitude') IS NULL
                ALTER TABLE dbo.Sightings ADD SightingLongitude float NULL;

            IF OBJECT_ID(N'dbo.MissingPersonCases', N'U') IS NOT NULL
                AND COL_LENGTH(N'dbo.MissingPersonCases', N'PublishContactDetails') IS NULL
                ALTER TABLE dbo.MissingPersonCases
                ADD PublishContactDetails bit NOT NULL
                CONSTRAINT DF_MissingPersonCases_PublishContactDetails
                DEFAULT (0);

            -- Email verification columns. Accounts that already exist are marked as verified so
            -- that nobody is locked out; only accounts created after this update must verify.
            IF OBJECT_ID(N'dbo.AspNetUsers', N'U') IS NOT NULL
                AND COL_LENGTH(N'dbo.AspNetUsers', N'VerificationCodeHash') IS NULL
            BEGIN
                ALTER TABLE dbo.AspNetUsers ADD
                    VerificationCodeHash nvarchar(256) NULL,
                    VerificationCodeExpiresAt datetimeoffset NULL,
                    VerificationAttempts int NOT NULL
                        CONSTRAINT DF_AspNetUsers_VerificationAttempts DEFAULT (0),
                    VerificationSentAt datetimeoffset NULL;

                UPDATE dbo.AspNetUsers SET EmailConfirmed = 1;
            END

            -- Requests from reporters or moderators to change an approved case.
            IF OBJECT_ID(N'dbo.CaseUpdateRequests', N'U') IS NULL
                CREATE TABLE dbo.CaseUpdateRequests (
                    Id int IDENTITY(1,1) NOT NULL PRIMARY KEY,
                    CaseId int NOT NULL,
                    RequestType nvarchar(30) NOT NULL,
                    Note nvarchar(1000) NOT NULL,
                    EvidenceNote nvarchar(500) NULL,
                    Status nvarchar(30) NOT NULL,
                    RequestedByUserId nvarchar(450) NOT NULL,
                    CreatedAt datetimeoffset NOT NULL,
                    FirstReviewerUserId nvarchar(450) NULL,
                    FirstReviewedAt datetimeoffset NULL,
                    FinalReviewerUserId nvarchar(450) NULL,
                    ReviewedAt datetimeoffset NULL,
                    DecisionReason nvarchar(500) NULL,
                    CONSTRAINT FK_CaseUpdateRequests_MissingPersonCases FOREIGN KEY (CaseId) REFERENCES dbo.MissingPersonCases (Id)
                );

            -- SAPS case number on reports.
            IF OBJECT_ID(N'dbo.MissingPersonCases', N'U') IS NOT NULL
                AND COL_LENGTH(N'dbo.MissingPersonCases', N'SapsCaseNumber') IS NULL
                ALTER TABLE dbo.MissingPersonCases ADD SapsCaseNumber nvarchar(40) NULL;

            -- Photos kept in the database (PhotoStorage:Mode = Database).
            IF OBJECT_ID(N'dbo.StoredPhotos', N'U') IS NULL
                CREATE TABLE dbo.StoredPhotos (
                    StorageKey nvarchar(100) NOT NULL PRIMARY KEY,
                    ContentType nvarchar(100) NOT NULL,
                    Content varbinary(max) NOT NULL,
                    CreatedAt datetimeoffset NOT NULL
                );
            """);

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