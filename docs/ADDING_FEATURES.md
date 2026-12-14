# How to add the features that are still missing

Each item says what to build, where it fits in the code, how to test it, and a suggested commit message. Do one item per branch, build it, test it, and commit in small steps (see `docs/COMMIT_GUIDE.md`).

**Where things live**

- API: `backend/Tholana.Api` (`Controllers`, `Models`, `DTOs/Contracts.cs`, `Services`, `Data/TholanaDbContext.cs`, `Program.cs`).
- Website: `frontend/src` (`App.jsx`, `api.js`, and the new `moderation.jsx` and `updates.jsx`).
- A new table or column: add the model and the `DbSet` and settings in `TholanaDbContext`, then see item 13 (migrations). Until you use migrations, a new table does not appear in an existing database.

**A safe order:** 13, 14, 1, 3, 2, 4, 5, 15, 6, 7, 8, 9, 10, 11, 12, 16.

---

## 1. Multi-factor sign-in for moderators and administrators

**Implemented:** Moderator and Administrator accounts must enable authenticator-app MFA before receiving a normal sign-in token. Setup is initiated only after a correct password and uses an ASP.NET Core Identity setup token. The user enters the shared key in an authenticator app and confirms setup with a six-digit time-based code. Ten one-time recovery codes are generated and shown once. Subsequent privileged sign-ins require either a valid authenticator code or an unused recovery code. Member accounts continue to use password-only sign-in.

**Security notes:** MFA setup and login endpoints use the existing per-IP rate limit. The setup token is invalidated when MFA is enabled by updating the Identity security stamp. The authenticator key and recovery codes are stored through ASP.NET Core Identity; no new database migration is required. Successful MFA setup and privileged sign-ins are audited.

**Test:** verify that Moderator and Administrator accounts cannot receive a normal token before MFA is enabled; valid authenticator codes and recovery codes allow sign-in; invalid/reused recovery codes are refused; Member sign-in remains unchanged.

**Commit:** `feat(auth): require authenticator-app codes for moderators and administrators`

## 2. Password reset by email

**Steps:** reuse the email code approach in `Services/EmailVerificationService.cs`. Add `forgot-password` (always answers the same message, whether or not the address exists) and `reset-password` (code, email, new password). Store the code hash and expiry in new columns (or a new table), limit attempts, and send the email with `IAppEmailSender`. Rate limit both endpoints with the existing `emailcode` policy. In the website, add a "Forgot password?" link and two screens.
**Test:** reset works once, the old password stops working, an old code is refused.
**Commit:** `feat(auth): add password reset by email code`

## 3. "Report this alert" button

**Implemented:** Public alert details include a concern form with controlled reasons (false or misleading information, duplicate alert, outdated or already resolved, privacy or safety concern, or other) and an optional explanation. The endpoint is anonymous-capable, validates that the alert is approved and not closed, and uses the existing `tips` rate limit. A signed-in user can submit only one flag per alert.

Moderators and administrators can see pending flags in the review dashboard and mark each as reviewed or dismissed, with an optional moderation note. Flagging never automatically hides, rejects or changes the status of an alert. The submission and resolution are append-only events in the existing audit log. This avoids an immediate schema change because the deployed database may still be in legacy `EnsureCreated` mode; introduce a dedicated `AlertFlags` table only after the production schema has a verified migration-history baseline.

**Test:** submit each allowed reason on an approved public alert, check the flag appears in the moderator queue, and resolve it as reviewed or dismissed. Confirm the public alert remains visible and that the same signed-in user cannot submit a second flag for that alert.

**Commit:** `feat(trust): let the public flag a suspicious alert for review`

## 4. Phone number verification (SMS code)

**Steps**

1. Choose an SMS provider that works in South Africa. Huawei Cloud has messaging services; check what is available in your region and what it costs.
2. Create `ISmsSender` like `IAppEmailSender`, with a provider class and settings in `appsettings.json`.
3. Add `PhoneNumber` and `PhoneVerified` to the user, with a **unique index** on verified numbers so one number cannot back many accounts. SIMs are registered to a person's identity in South Africa, so this reduces duplicate accounts without Tholana storing ID numbers.
4. Require a verified phone before a member can submit a report (sightings can stay open).
5. Rate limit and cost-limit the endpoint.

**Commit:** `feat(auth): verify phone numbers by SMS and allow one account per number`

## 5. Optional "Verified reporter" step (ID number)

Do **not** make this compulsory. An ID number can be typed by anyone, and a real family must never be blocked in an emergency. Offer it as an optional badge, and require it for moderators and partner organisations.

**Steps**

1. Add a validator (format and check digit only):

```csharp
public static bool IsValidSouthAfricanId(string id)
{
    if (id.Length != 13 || !id.All(char.IsDigit)) return false;
    var month = int.Parse(id.AsSpan(2, 2));
    var day = int.Parse(id.AsSpan(4, 2));
    if (month is < 1 or > 12 || day is < 1 or > 31) return false;
    if (id[10] is not ('0' or '1')) return false;            // citizen or permanent resident
    var sum = 0;
    for (var i = 0; i < 13; i++)
    {
        var digit = id[12 - i] - '0';
        if (i % 2 == 1) { digit *= 2; if (digit > 9) digit -= 9; }
        sum += digit;
    }
    return sum % 10 == 0;
}
```

2. This only proves the number is well formed, **not** that the person owns it. For real assurance, use a licensed identity-verification provider that checks against Home Affairs, and store only the result.
3. If you store anything, store a **keyed hash**, never the number: `HMACSHA256.HashData(secretKeyBytes, idBytes)`, with the secret in an environment variable. Put a unique index on the hash. A plain hash is not enough because ID numbers can be guessed.
4. Face matching and liveness checks are biometric processing. Read `docs/MODERATION_AND_TRUST.md`, section 6, and get legal advice first. For a demo, use fictional data only.

**Commit:** `feat(trust): optional verified-reporter badge with keyed ID hash`

## 6. Store photos in Huawei Cloud OBS (Object Storage Service)

**Steps:** create a private bucket and an IAM user with access to only that bucket. Add an `IPhotoStore` interface with the database store (existing) and an OBS store (use Huawei's SDK for .NET or its S3-compatible interface; check the current OBS docs). Keep `PhotoStorage:Mode` to switch between them. Serve photos through the API after the existing permission check, not through public bucket links. Remove the 5 MB database size concern.
**Commit:** `feat(photos): store photographs in Huawei Cloud OBS`

## 7. Huawei Cloud Content Moderation on uploads and tips

**Steps:** enable the service in the Huawei console, create credentials with minimum permissions, and install the Huawei Cloud SDK for .NET for that service (check the exact package name on the service's SDK page). Call it from `PhotoStorageService.SaveAsync` and from the sighting endpoint. Treat a "risky" result as "send to a moderator with a warning", never as an automatic rejection. Keep the key in an environment variable.
**Test:** upload an ordinary photo (passes) and a test image from Huawei's documentation (flagged).
**Commit:** `feat(ai): screen uploads with Huawei Cloud Content Moderation`

## 8. Future consideration: external SAPS reference

The current version uses only the automatically generated Tholana case reference (`MPA-YYYY-...`). Do not collect a SAPS case number or upload police case slips at this stage. After formal discussion with the relevant SAPS station or representatives, the team may consider adding an optional external police reference if it fits the agreed workflow, privacy requirements and permissions. It must not replace the Tholana-generated reference or become a requirement for submitting a report.

**Status:** deferred pending consultation with SAPS; no implementation is included in the current release.

## 9. Face-comparison triage for moderators (Huawei Face Recognition)

Only after legal and privacy sign-off. Moderators only. Never public.

**Steps:** when a sighting has a photo, compare it with the photos of active, approved cases and show the moderator a similarity score with a clear warning ("a suggestion, not proof"). Log every comparison. Delete the sighting photo and the comparison data when the case closes. Test accuracy and error rates on consented data before using it, including across different groups of people.
**Commit:** `feat(ai): suggest possible photo matches to moderators (triage only)`

## 10. Installable web app (PWA) with offline drafts

**Steps:** install `vite-plugin-pwa` (`npm install -D vite-plugin-pwa`), add it to `vite.config.js`, add a manifest (name Tholana, icons 192 and 512 px, `display: standalone`), and cache the app shell. For offline drafts, save the report form to IndexedDB and send it when the connection returns. Send a unique `Idempotency-Key` (a GUID created when the draft starts) so a retry never creates two reports. Show clear states: draft, sending, received by the server. Never show "submitted" until the API confirms.
**Commit:** `feat(pwa): make Tholana installable with offline report drafts`

## 11. Eleven languages

**Steps:** move text out of `App.jsx` into `frontend/src/i18n/en.json`, then add `zu.json`, `xh.json`, `af.json` and so on. Add a `t('key')` helper and a language switcher. **Have fluent speakers review the emergency wording.** Machine translation alone is not safe for emergency instructions. Do the safety messages first (call SAPS, what happens next).
**Commit:** `feat(i18n): add language files and a language switcher`

## 12. Safe Check-In with a GPS tag (IoT)

**Steps:** register a device in Huawei Cloud IoT Device Access, send location messages from a low-cost GPS tag, and create a rule that calls a new API endpoint (`api/devices/events`, authenticated with a secret). The API checks a safe-zone radius and low battery, then notifies the family member with the existing notifications. A missed check-in must remind first and only then notify the chosen contact. It must never create a public missing-person alert by itself. Hardware is optional for the competition, and a simulated device (a script that posts events) is enough for a demo.
**Commit:** `feat(iot): safe-zone alerts from a GPS tag through Huawei IoTDA`

## 13. EF Core migrations (instead of EnsureCreated)

**Implemented:** Tholana uses provider-specific EF Core migration sets for SQL Server, MySQL and PostgreSQL. Render uses PostgreSQL; local development can continue to use SQL Server. MySQL support remains available for Huawei Cloud RDS. See `docs/DATABASE_MIGRATIONS.md` for migration and legacy-database safety rules.

For future model changes, create a migration with the same name in **all three** provider projects, review each generated migration and model snapshot, and test on disposable SQL Server, MySQL and PostgreSQL databases. Never apply InitialCreate to an existing schema without a verified backup, an exact schema comparison and an explicit migration-history baseline.

**Commit:** `feat(db): add PostgreSQL support for Render`

## 14. Automated tests

**Steps:** add a test project (`dotnet new xunit -n Tholana.Api.Tests`), reference the API, and use `WebApplicationFactory` to call the endpoints. Write tests for the rules that matter most: a moderator cannot approve their own report, approval needs the checklist, Found Deceased needs two different moderators, a wrong or expired email code is refused, and public endpoints never return private fields. Run `dotnet test` before each commit. Add the same command to a GitHub Actions workflow (`.github/workflows/ci.yml`) so every push is checked.
**Commit:** `test: add tests for moderation and verification rules`

## 15. Monitoring and alerts

**Steps:** in Huawei Cloud Eye, create alarm rules for the RDS instance (CPU, connections, storage) and send notifications to your email. For the Render API, add an uptime monitor that calls `/health`. Keep a short runbook: how to redeploy, roll back, rotate the signing key and reset the database.
**Commit:** `docs: add monitoring and incident runbook`

## 16. Moderator onboarding record

**Steps:** a `ModeratorProfiles` table (user id, training completed date, agreement signed date, appointed by, status, last access review). Add an administrator-only screen to appoint a moderator (it sets the role and requires the training and agreement dates), and to remove one. Write each change to the audit trail. Block moderator access if the record is missing or expired.
**Commit:** `feat(admin): record moderator training, agreement and appointment`

---

## Safety reminders for every feature

- Use fictional data until legal, privacy and security checks are done.
- Collect the minimum, and say why on screen.
- Never put secrets in Git. Keys go in environment variables.
- A human makes every decision that affects a person's safety or privacy.
