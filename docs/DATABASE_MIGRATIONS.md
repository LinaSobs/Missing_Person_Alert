# Tholana database migrations

Tholana uses one shared Entity Framework Core model and provider-specific migration assemblies:

- SQL Server: `backend/Tholana.Migrations.SqlServer` (local development).
- MySQL: `backend/Tholana.Migrations.MySql` (optional Huawei Cloud RDS deployment).
- PostgreSQL: `backend/Tholana.Migrations.PostgreSql` (Render deployment).

Every model change must be scaffolded and reviewed in all three provider projects. Do not copy a migration from one provider to another: each provider generates its own types, identity-column syntax, indexes and constraints.

## Initial migration identifiers

- SQL Server: `20261214034434_InitialCreate`
- MySQL: `20261214034438_InitialCreate`
- PostgreSQL: `20261214044952_InitialCreate`
- EF Core model snapshot product version: `10.0.16`.

## New, empty database

1. Create the database and configure the selected provider plus connection details.
2. Set `Database:Provider` to `SqlServer`, `MySql`, or `PostgreSql`.
3. Start the API. It creates the database if required and applies the selected provider's pending migrations before seeding application roles.

The API selects the matching migration assembly using `Database:Provider`.

For Render PostgreSQL, the Blueprint injects the private `postgresql://...` connection URL as `Database__PostgreSqlConnectionString`. The API converts that URL into an Npgsql keyword/value connection string and requires TLS. Local PostgreSQL can instead use `ConnectionStrings:DefaultConnection` in normal Npgsql keyword/value format.

## Existing database created with EnsureCreatedAsync

**Do not run an InitialCreate migration against an existing Tholana database.** EF Core's `EnsureCreatedAsync` does not populate migration history. The API therefore skips migrations and stays in legacy mode if it detects existing tables but no matching provider InitialCreate migration record. It logs a warning and does not alter that schema.

Before baselining an existing database:

1. Take and verify a full backup. Work on a restored copy first.
2. Generate the provider-specific SQL script:
   ```bash
   dotnet ef migrations script --project backend/Tholana.Migrations.PostgreSql --startup-project backend/Tholana.Migrations.PostgreSql --context TholanaDbContext --output artifacts/postgresql-initial.sql
   ```
3. Compare every table, column, nullability, primary key, foreign key, unique index and ordinary index, including ASP.NET Identity tables.
4. **Only if the schema matches exactly**, create the provider's `__EFMigrationsHistory` table and insert the migration row using the exact SQL emitted by the generated script. Do not execute the initial table-creation operations against existing tables.
5. Verify sign-in, role membership, reports, sightings, notifications and photo retrieval on a restored copy before baselining production.

If the schema differs, do not baseline it or run the initial-create SQL. Prepare a reviewed, forward-only repair migration for that database. Never drop or recreate a production database to introduce migrations.

## Adding a model change later

From the repository root, scaffold a migration with the same name in each project:

```bash
dotnet ef migrations add AddYourChange --project backend/Tholana.Migrations.SqlServer --startup-project backend/Tholana.Migrations.SqlServer --context TholanaDbContext
dotnet ef migrations add AddYourChange --project backend/Tholana.Migrations.MySql --startup-project backend/Tholana.Migrations.MySql --context TholanaDbContext
dotnet ef migrations add AddYourChange --project backend/Tholana.Migrations.PostgreSql --startup-project backend/Tholana.Migrations.PostgreSql --context TholanaDbContext
```

Review all three `Up` and `Down` methods and model snapshots. Test on disposable SQL Server, MySQL and PostgreSQL databases before deploying. Never edit an already-applied migration; add a new one.

## Deployment safety

The API applies pending migrations during startup. Keep the API at one instance while a schema migration is applied. Back up persistent data before every schema deployment. Render's free PostgreSQL database is temporary and expires after 30 days; upgrade it before expiry or migrate the data elsewhere before it becomes inaccessible.
