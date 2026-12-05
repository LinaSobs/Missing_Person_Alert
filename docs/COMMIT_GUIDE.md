# Commit guide: build the history one stage at a time

The idea: each stage below is a small, testable piece of work. You apply one stage, check that it builds and runs, commit it, and push it. GitHub then shows a real history of development.

## Honest rules for this guide

- **Do the stages over your real working sessions.** Commit times come from your computer's clock. Do not backdate commits or change dates, because that is not real history.
- **Test each stage** before committing, and write what you tested in the commit description.
- **Understand what you commit.** Read the files in each stage. You should be able to explain every commit to your lecturer.
- If your university or the competition requires you to say that you used an AI assistant, say so.

## What you need

- `Tholana_Commit_Stages.zip` (extract it, for example to `C:\Tholana_Commit_Stages`). It has one folder per stage. Each folder holds only the files that change in that stage.
- Your existing local repository folder (the one connected to GitHub). In the commands below it is `C:\Projects\Tholana_Project`. Change the paths to match yours.

## Before stage 0

```powershell
cd C:\Projects\Tholana_Project
git status
git pull origin main
git checkout main
```

Make sure `git status` is clean (commit or stash anything else first).

## How to apply any stage

```powershell
$stages = "C:\Tholana_Commit_Stages"
cd C:\Projects\Tholana_Project

Copy-Item -Path "$stages\STAGE-FOLDER\*" -Destination . -Recurse -Force
git status                      # check that only the expected files changed
# run the checks listed for the stage
git add -A
git commit -m "COMMIT MESSAGE" -m "What I changed and how I tested it."
git push origin main
```

Replace `STAGE-FOLDER` and `COMMIT MESSAGE` from the table.

## The stages

| Stage | Folder | Commit message | Check before committing |
|---|---|---|---|
| 0 | `stage-00-baseline` | `chore: sync project to the Tholana baseline (rename, email verification, CORS fixes)` | See "Stage 0" below |
| 1 | `stage-01-render-ready` | `feat(deploy): add Dockerfile and render.yaml for Render` | None (new files only) |
| 2 | `stage-02-huawei-mysql` | `feat(db): allow Huawei Cloud RDS for MySQL as the database provider` | `cd backend\Tholana.Api` then `dotnet restore` and `dotnet build` |
| 3 | `stage-03-photos-in-database` | `feat(photos): keep photos in the database so they survive Render restarts` | `dotnet build` |
| 4 | `stage-04-email-api` | `feat(email): add Brevo web API sender because Render blocks SMTP ports` | `dotnet build` |
| 5 | `stage-05-moderation-api` | `feat(moderation): block self-review, require approval checklist, add request-more-information (API)` | `dotnet build` (approving in the app needs stage 6) |
| 6 | `stage-06-moderation-ui` | `feat(moderation): approval checklist and ask-for-more-information screens` | `cd frontend` then `npm install` and `npm run build`. Then run the app and approve a test report |
| 7 | `stage-07-saps-case-number` | `feat(reports): add SAPS case number for moderators to check` | `dotnet build` and `npm run build` |
| 8 | `stage-08-update-requests-api` | `feat(updates): reporter and moderator case-update requests with two-moderator Found Deceased (API)` | `dotnet build` |
| 9 | `stage-09-update-requests-ui` | `feat(updates): reporter update form and moderator update-request queue` | `npm run build`, then test the update flow (below) |
| 10 | `stage-10-deployment-guide` | `docs: Render and Huawei Cloud RDS for MySQL deployment guide` | Read the guide once |
| 11 | `stage-11-guides-and-readme` | `docs: trust policy, adding-features guide, commit guide and README update` | Read the README once |

### Stage 0 (the baseline)

Your GitHub copy still has the older `MissingPersonAlert` folder names, so stage 0 renames the project to Tholana. Run this first:

```powershell
cd C:\Projects\Tholana_Project
git rm -r -q --cached backend\MissingPersonAlert.Api
Remove-Item -Recurse -Force backend\MissingPersonAlert.Api
```

(If the folder has a different name, use the name you see under `backend`.) Then copy the stage folder (the command above) and build:

```powershell
cd backend\Tholana.Api
dotnet build
cd ..\..\frontend
npm install
npm run build
```

Keep your own `appsettings.Development.json` (it is not in Git). Copy it into `backend\Tholana.Api` if it is missing, and set the database name inside it to the one you want. A new name creates a new empty local database.

### Testing stages 8 and 9 together

1. Sign in as a normal member and submit a report. Sign in as a moderator and approve it with the checklist.
2. As the member, open **My reports > Update case**, choose **Found safe**, add details, and send it.
3. As the moderator, open **Update requests**, approve it, and give how it was confirmed. The alert should close.
4. Repeat with **Found deceased**: the first moderator gives a first approval, and a second moderator must confirm.

(Stages 5 and 6 belong together, and so do 8 and 9. Do not deploy to Render between the two halves, because the app would be in a half-finished state.)

## Reading your history

```powershell
git log --oneline --graph
```

On GitHub, open the repository and click **Commits**. Each stage appears as one commit with its message and date.

## Committing your own work after stage 11

- One commit per small change that works. Use a prefix: `feat:` for a new feature, `fix:` for a bug, `docs:` for documents, `chore:` for tidying.
- Work on a branch, for example `git checkout -b feature/password-reset`, then open a pull request on GitHub and merge it. Branches and pull requests make your process visible.
- Use `docs/ADDING_FEATURES.md` for the next features. Each item there ends with a suggested commit message.
- Never commit `.env`, `appsettings.Development.json`, passwords, API keys or database connection strings.
