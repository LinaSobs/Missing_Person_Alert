# Deploy Tholana on Render with a Huawei Cloud database

This guide puts the website and the API on **Render**, and the database on **Huawei Cloud RDS for MySQL**. That satisfies the competition rule to use at least one Huawei Cloud service (RDS, MySQL database).

```text
Browser --> Render static site (React website)
                |
                v
            Render web service (Tholana API, Docker)  --->  Huawei Cloud RDS for MySQL
                |
                v
            Brevo email API (verification codes)
```

Prices, menus and limits change. Where this guide says "check", look at the current page before you rely on it.

## 0. What you need

- A GitHub repository with this project (see `docs/COMMIT_GUIDE.md`).
- A Render account (https://render.com) connected to GitHub.
- A Huawei Cloud account with your competition voucher applied (https://www.huaweicloud.com/intl/en-us/).
- A Brevo account (https://www.brevo.com) for emailing verification codes.
- A MySQL client on your laptop: MySQL Workbench or DBeaver (free), or the `mysql` command.

## 1. Create the Huawei Cloud database (RDS for MySQL)

1. Sign in to the Huawei Cloud console and choose a region. A region close to your users (for example AF-Johannesburg) is best, but check that **RDS for MySQL** is offered there and covered by your voucher.
2. Open **Relational Database Service (RDS)** and choose **Buy DB Instance**.
3. Choose **MySQL 8.0**. For a demo, choose the smallest single-node option that your voucher covers (check the price shown on the page).
4. Choose a VPC and subnet (create the default ones if asked) and a security group. Set a strong password for the root user and write it down in a password manager. Never paste it into chat or a screenshot.
5. Wait until the instance status is **Available**.

## 2. Let Render reach the database

Render connects to your database over the internet, so the instance needs a public address and a tight firewall.

1. Open the instance, then **Basic Information**. Under connection information, **bind an EIP** (public IP address). Huawei's guide is called *Connecting to a DB Instance Through a Public Network*.
2. Open the instance's **security group** and add an **inbound rule** for **TCP 3306**. Do not leave it open to everyone. Allow only:
   - your own laptop's public IP (temporary, to create the database), and
   - the **outbound IP addresses of your Render API service** (added in step 6).
3. Check that **SSL** is enabled for the instance. The app uses `SslMode=Required`, so the connection is encrypted.

## 3. Create the database and an app user

Connect from your laptop (replace the address with your EIP):

```text
mysql -h YOUR-EIP -P 3306 -u root -p
```

Then run:

```sql
CREATE DATABASE tholana CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci;
CREATE USER 'tholana_app'@'%' IDENTIFIED BY 'A-LONG-RANDOM-PASSWORD';
GRANT ALL PRIVILEGES ON tholana.* TO 'tholana_app'@'%';
FLUSH PRIVILEGES;
```

(You can also create the database and account on the RDS console's *Databases* and *Accounts* pages.)

**Photos.** Photos are stored in the database, up to 5 MB each. MySQL refuses very large single messages, so open the instance's **Parameters** page and set `max_allowed_packet` to `16777216` (16 MB). Save, and restart the instance if the console says it is required.

**Your connection string** (keep it secret):

```text
Server=YOUR-EIP;Port=3306;Database=tholana;User=tholana_app;Password=A-LONG-RANDOM-PASSWORD;SslMode=Required;
```

## 4. Set up the email service (Brevo)

Render's free web services block the normal email (SMTP) ports, so the API sends email through Brevo's web API instead.

1. Create a Brevo account.
2. Add and **verify a sender address** (Brevo emails you a link). Use an address you own.
3. Create an **API key** (v3) in the SMTP and API settings.
4. You will enter two values in Render: `Email__ApiKey` (the key) and `Email__FromAddress` (the verified sender).

Check Brevo's current free daily sending limit before you invite many testers.

## 5. Deploy on Render

1. Push the project to GitHub.
2. In Render choose **New > Blueprint**, pick the repository, and approve. Render reads `render.yaml` and creates two services: `tholana-api` (Docker) and `tholana-web` (static site).
3. Render asks for the values marked `sync: false`. Enter:

   | Service | Variable | Value |
   |---|---|---|
   | API | `ConnectionStrings__DefaultConnection` | the connection string from section 3 |
   | API | `SeedAdmin__Email` | your administrator email |
   | API | `SeedAdmin__Password` | a strong password |
   | API | `Email__ApiKey` | the Brevo API key |
   | API | `Email__FromAddress` | the verified Brevo sender |
   | API | `AllowedOrigins__0` | the website address (step 4 below) |
   | Website | `VITE_API_BASE_URL` | the API address (step 4 below) |

   Any value you cannot fill yet, enter a placeholder such as `https://example.com` and fix it in step 4.
4. When both services exist, copy their real addresses, which look like `https://tholana-api.onrender.com` and `https://tholana-web.onrender.com` (Render adds letters if a name is taken). Then:
   - set the API's `AllowedOrigins__0` to the **website** address (no trailing slash), and
   - set the website's `VITE_API_BASE_URL` to the **API** address (no trailing slash).
   - **Redeploy both.** The website must be rebuilt because Vite bakes `VITE_` values into the files at build time.
5. Find the API's **outbound IP addresses** in the Render dashboard (the API service, under *Connect*, outbound). Add each one to the Huawei security group rule from section 2, then remove your own laptop's IP.

The `Jwt__SigningKey` is generated for you by Render. Never share it.

## 6. Test it

1. Open `https://YOUR-API.onrender.com/health`. It should show `"status":"ok"`. The first request after a quiet period can take about a minute (see the notes below).
2. Open the website. Register with your own email address. You should receive a 6-digit code. Enter it.
3. Sign in with the administrator email and password you set. You should see the Administrator dashboard.
4. Submit a test report with a fictional person and a photo, then approve it using the checklist.

## 7. Evidence for the competition

Keep screenshots of: the RDS instance in the Huawei Cloud console (name, engine, status), the security group rules, the Render services, the working website, and the commit history on GitHub. Write one paragraph that says: *Tholana uses Huawei Cloud RDS for MySQL as its production database; the API runs on Render and connects over an encrypted connection from allowed addresses only.*

## 8. Things to know about Render's free tier

- Free web services go to sleep after a period with no traffic, and the first request afterwards is slow (about a minute). Open the site a few minutes before a presentation.
- The disk is temporary, so nothing written to files survives a restart. That is why photos are stored in the database.
- The usual SMTP ports are blocked, which is why email uses Brevo's web API.
- Check Render's free-tier page for current limits.

## 9. Database migrations (important)

The API applies provider-specific EF Core migrations to new empty databases and to databases that already have migration history. Read `docs/DATABASE_MIGRATIONS.md` before deployment.

- A brand-new empty database is created from the selected provider's migration set.
- A database previously created with `EnsureCreatedAsync` has no matching EF InitialCreate migration record. The API logs a warning and stays in legacy mode without changing its schema. Back it up, verify its schema, and baseline the initial migration exactly as described in the migration guide before relying on future schema migrations.
- Never drop or recreate a production database to introduce migrations.

## 10. Troubleshooting

| Symptom | Likely cause and fix |
|---|---|
| API logs show it cannot connect to MySQL | The security group does not allow Render's outbound IPs, the instance has no EIP, or the connection string is wrong. |
| `Unable to connect ... SSL` | Enable SSL on the RDS instance, or check `SslMode=Required` is in the string. |
| `Packet too large` when saving a report with a photo | Raise `max_allowed_packet` (section 3). |
| Website says `Cannot reach the API` | `VITE_API_BASE_URL` is wrong or the website was not rebuilt after changing it. |
| Browser shows a CORS error | `AllowedOrigins__0` does not exactly match the website address (scheme, host, no trailing slash). Restart the API after changing it. |
| Registration says email is unavailable | `Email__ApiKey` or `Email__FromAddress` is missing, or the sender is not verified in Brevo. Check the API logs. |
| Registration works but no email arrives | Check the spam folder and Brevo's activity log. |
| Cannot sign in as administrator | `SeedAdmin__Enabled` was not `true` on first start. Set it, set the email and password, redeploy. Set it back to `false` afterwards. |
| Build fails with a NuGet version message | Run `dotnet add package Microting.EntityFrameworkCore.MySql` in `backend/Tholana.Api` and commit the updated `.csproj`. |
| Everything is very slow | The API is waking from sleep, or the database is in a region far from Render. |

## 11. Alternative: run the API on a Huawei Cloud server

If you want the API on Huawei Cloud too (ECS), follow the steps in the README, section 10A, and keep RDS for MySQL as the database. Set `Database__Provider=MySql` there as well.
