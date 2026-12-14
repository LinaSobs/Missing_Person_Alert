# Deploy Tholana on Render with PostgreSQL and Huawei Cloud monitoring

This guide deploys the React website and ASP.NET Core API on Render, stores application data in Render PostgreSQL, and uses Huawei Cloud Eye (CES) as the Huawei Cloud monitoring component.

```text
Browser --> Render static site (React website)
                |
                v
          Render web service (Tholana API, Docker)
                |
                v
        Render PostgreSQL (private Frankfurt connection)

Huawei Cloud Eye (CES) --> monitors the public website and API health endpoint
Brevo API                --> sends account verification emails
```

## 1. Resources

- Render workspace connected to `LinaSobs/Missing_Person_Alert`.
- Render services: `tholana-api` and `tholana-web`.
- Render PostgreSQL database: `tholana-db`, in Frankfurt.
- Huawei Cloud account with access to Cloud Eye (CES).
- Brevo account and verified sender address for verification emails.

The free Render PostgreSQL plan has a 1 GB limit and expires 30 days after creation. It is for evaluation/demo use, not durable production storage. Upgrade before the expiry date or migrate the database before the grace period ends.

## 2. Database and connection

The Render Blueprint references the existing database by its Render resource name, `tholana-db`, and injects its private connection URL into `Database__PostgreSqlConnectionString`. Keep the database and API in the same Frankfurt region. The API parses this URL into Npgsql connection options and requires TLS.

Do not copy the database URL into GitHub, source files, screenshots or chat. It is a secret. Render's Blueprint references it directly from the database resource.

## 3. Render environment variables

The Blueprint supplies the database connection, JWT signing key, website/API URLs, provider selection and CORS origin. In the API service's Environment page, configure these remaining values:

| Variable | Purpose |
|---|---|
| `SeedAdmin__Email` | Email address for the initial administrator |
| `SeedAdmin__Password` | Unique strong administrator password |
| `Email__ApiKey` | Brevo API key |
| `Email__FromAddress` | Verified Brevo sender address |

Keep `SeedAdmin__Enabled` set to `false` until both administrator credentials have been saved. Then set it to `true` and deploy once to create the first administrator. Afterwards, set it back to `false` so the initial seed password is not reapplied on every restart.

Do not paste secrets into GitHub or chat.

## 4. Test the deployment

1. Open `https://tholana-api-t8bz.onrender.com/health`. It should return a JSON response with `"status":"ok"`.
2. Open `https://tholana-web-t8bz.onrender.com`.
3. Configure Brevo and verify that registration sends a 6-digit email code.
4. Configure the administrator credentials and sign in.
5. Submit a test report using fictional data and a test photograph.
6. Verify that the report, photo and generated Tholana case reference persist after an API restart.

## 5. Huawei Cloud Eye monitoring

1. Sign in to Huawei Cloud and open Cloud Eye (CES).
2. Use its website monitoring feature to monitor the public website URL and API health URL.
3. Configure a sensible availability check interval and alert threshold.
4. Review any SMS/email notification channel charges before enabling paid notification delivery.
5. Keep screenshots of the Cloud Eye monitoring configuration and the healthy Render services as project evidence.

Cloud Eye's base monitoring and website-check entitlements may vary by region and account. Confirm the available features and any charges in the Huawei console before enabling them.

## 6. Free-tier limits and backups

- Render's free API service can spin down after inactivity; its first request after sleeping may be delayed.
- Free Render PostgreSQL has 1 GB storage, no backups, and a 30-day expiry. It may restart or undergo maintenance.
- Before the free database expires, upgrade it or export and migrate the data to a durable database. Do not wait until after deletion.
- Render's free web services cannot send SMTP traffic on ports 25, 465 or 587. Tholana uses the Brevo HTTP API for verification email.
- Render's filesystem is ephemeral on the free service, so report photos are stored in PostgreSQL.

## 7. Database migrations

Read `docs/DATABASE_MIGRATIONS.md` before changing database schemas. The API applies PostgreSQL migrations to a new empty database. It deliberately skips InitialCreate on an existing schema without migration history to protect existing data. Never drop or recreate a production database to introduce migrations.
