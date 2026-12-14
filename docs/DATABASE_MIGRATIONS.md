# Tholana database migrations

Tholana now keeps one shared EF Core model and two separate migration histories:

- SQL Server: `backend/Tholana.Migrations.SqlServer` (local development).
- MySQL: `backend/Tholana.Migrations.MySql` (Huawei Cloud RDS).

Do not create a migration in only one provider project. Every future model change must be scaffolded and reviewed for **both** providers.

## Generated initial migration identifiers

- SQL Server: `20261214034434_InitialCreate`
- MySQL: `20261214034438_InitialCreate`
- EF Core model snapshot product version: `10.0.16`

Use these exact identifiers when comparing or baselining this initial release. If these migrations are ever regenerated or squashed, update this section from the generated file names and snapshots.

## New, empty database

1. Create the database (or let the configured database account create it, if it has that permission).
2. Set `Database:Provider` to `SqlServer` or `MySql` and configure `ConnectionStrings:DefaultConnection`.
3. Start the API. It creates the database if necessary and applies the selected provider's pending migrations before seeding application roles.

The API selects the matching migration assembly from `Database:Provider`.

## Existing database created with EnsureCreatedAsync

**Do not run the InitialCreate migration against an existing Tholana database.** EF Core's `EnsureCreatedAsync` does not populate migration history, and EF Core warns that `EnsureCreatedAsync` and migrations are not a seamless transition. The application therefore **skips migrations and remains in legacy mode** when it detects existing tables but no matching provider InitialCreate migration record. It logs a warning and continues with the existing schema so a deployment does not take the API offline. No schema is changed in this mode. This is intentional protection for existing records.

Before baselining an existing database:

1. Take and verify a full database backup. Work on a restored copy first.
2. Generate the SQL for the relevant provider:

   SQL Server:

   ```bash
   dotnet ef migrations script --project backend/Tholana.Migrations.SqlServer --startup-project backend/Tholana.Migrations.SqlServer --context TholanaDbContext --output artifacts/sqlserver-initial.sql
   ```

   MySQL:

   ```bash
   dotnet ef migrations script --project backend/Tholana.Migrations.MySql --startup-project backend/Tholana.Migrations.MySql --context TholanaDbContext --output artifacts/mysql-initial.sql
   ```

3. Compare the full initial migration schema against the restored database. Check every table, column, nullability, primary key, foreign key, unique index and ordinary index, including the ASP.NET Identity tables. Do not assume that the schemas match just because the application used to start successfully.
4. **Only if the schema already matches the initial migration exactly**, create the provider's `__EFMigrationsHistory` table and insert the initial migration row. Use the history-table creation and the exact final `INSERT` statement from the generated SQL script. The migration ID and EF product version are provider-build outputs; do not guess them. Do not execute the initial script's table-creation or index-creation operations against existing tables.
5. Start the API against the restored database and verify sign-in, role membership, reports, sightings, notifications and photo retrieval before performing the same controlled baseline on production.

If the existing schema differs, **do not baseline it** and do not run the initial-create SQL. Stop and prepare a reviewed forward-only schema repair for the specific database first. The old SQL Server compatibility statements have been removed from startup; any missing columns/tables must be dealt with as a reviewed migration or repair script, not by ad-hoc startup SQL.

The application deliberately does not apply migrations to an existing database without the matching InitialCreate migration record. It will not drop tables or overwrite records to make migrations start. The API continues to use the existing schema until it has been explicitly baselined; future schema changes will not be applied while it remains in legacy mode.

## Adding a model change later

Run both commands from the repository root, using the same migration name:

```bash
dotnet ef migrations add AddYourChange --project backend/Tholana.Migrations.SqlServer --startup-project backend/Tholana.Migrations.SqlServer --context TholanaDbContext
dotnet ef migrations add AddYourChange --project backend/Tholana.Migrations.MySql --startup-project backend/Tholana.Migrations.MySql --context TholanaDbContext
```

Review both generated `Up` and `Down` methods and snapshots. Test on disposable SQL Server and MySQL databases before deploying. Never edit an already-applied migration; add a new migration for later changes.

## Production deployment note

The API applies pending migrations during startup. Keep the API at one instance while a schema migration is being applied. For a multi-instance deployment, move migration execution to a single deployment/release job and let application instances start only after that job succeeds. Back up production data before every schema deployment.
