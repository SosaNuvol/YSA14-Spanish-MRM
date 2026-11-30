# YSA14-Spanish-MRM

Bishopric tool for the Orem YSA 14th Ward (Spanish): meeting agendas, a callings board, future missionaries and new converts boards, and a ward directory with photos. The interface is in Spanish and English.

It runs on Cloudflare at **https://ysa14.nuvol9.com**:

- `public/` is the page (`index.html`) plus `claude-shim.js`, which connects the page to this site's API.
- `src/worker.js` is a Cloudflare Worker that serves the page and a small JSON API.
- Data lives in **D1** (`docs` table, one JSON document per row), and photos live in **R2**.
- **Cloudflare Access** handles sign-in. The Worker checks the Access token on every API call.

## Who sees what

| Person | Sees |
|---|---|
| Emails in `ADMIN_EMAILS` (bishopric, clerks) | Everything, and can edit |
| Anyone else that Access lets in | Only the ward directory: who holds which calling, with their photo, phone and email |

Members never receive agendas, proposed callings, the missionary or convert boards, notes, ages, or people who have no calling. The Worker filters this data before it is sent, so hiding it in the page is not what keeps it private.

> This repository is public. Never commit member data (rosters, exports, `.dev.vars`). `.gitignore` already excludes `roster*.json`, `*.sql` outside `migrations/`, and `.dev.vars`.

## One-time setup

Prerequisites: Node 18+, a Cloudflare account, and the `nuvol9.com` zone on Cloudflare.

```bash
npm install
npx wrangler login
```

### 1. Create the database and photo bucket

```bash
npx wrangler d1 create ysa14-mrm          # copy the database_id it prints into wrangler.toml
npx wrangler r2 bucket create ysa14-mrm-photos
npm run db:migrate                         # creates the docs table in the remote database
```

### 2. Protect the domain with Cloudflare Access

In the Cloudflare dashboard, go to **Zero Trust → Access → Applications → Add an application → Self-hosted**.

1. Application domain: `ysa14.nuvol9.com` (the whole domain, no path).
2. Add a policy with **Action: Allow** and **Include → Emails**, listing everyone you want to give access to. An email list or an Access group also works. The free plan covers up to 50 users.
3. Choose the login method. One-time PIN by email needs no extra setup. Google login also works.
4. Save. Then open the application's **Overview** tab and copy the **Application Audience (AUD) Tag**.
5. Under **Zero Trust → Settings → Custom pages**, note your team domain, which looks like `https://<team>.cloudflareaccess.com`.

Put the team domain in `wrangler.toml` as `ACCESS_TEAM_DOMAIN`, then add the secrets:

```bash
npx wrangler secret put ACCESS_AUD      # paste the AUD tag
npx wrangler secret put ADMIN_EMAILS    # e.g. bishop@example.com,counselor1@example.com,clerk@example.com
```

### 3. Deploy

```bash
npm run deploy
```

`wrangler.toml` attaches the Worker to `ysa14.nuvol9.com` as a custom domain, and Cloudflare creates the DNS record and certificate. The `workers.dev` URL and preview URLs are turned off, so the only way in is through Access.

### 4. Load the ward roster

Get the roster file (`roster-members.json`, a JSON array of `{id, given, surname, gender, age}`) from the bishop. Keep it outside this folder, or at least out of git.

```bash
node scripts/import-roster.mjs path/to/roster-members.json > roster.sql
npx wrangler d1 execute ysa14-mrm --remote --file roster.sql
rm roster.sql
```

The import uses `INSERT OR IGNORE`, so running it again never overwrites the phone numbers, emails or photos you have already added.

## Local development

```bash
cp .dev.vars.example .dev.vars   # DEV_EMAIL lets you skip Access locally
npm run db:migrate:local
npm run dev                      # http://localhost:8787
```

To see the member (directory-only) view, set `DEV_EMAIL` to an address that is not in `ADMIN_EMAILS`. Never add `DEV_EMAIL` to the deployed Worker.

## Copying the data into SQL Server

Cloudflare D1 is the live database. `scripts/backup-to-sqlserver.ps1` copies it into SQL Server on `DESKTOP-GAHBRKG` for backup and reporting (Windows authentication, SQL Server 2016 SP1+):

| `-Environment` | Reads from | Writes to |
|---|---|---|
| `Dev` | local D1 (`npm run dev`) | `SOS_YSA14SP` |
| `Prod` | remote D1 (the live site) | `SOLITMDB001` |

```powershell
.\scripts\backup-to-sqlserver.ps1 -Environment Prod -CreateDatabase   # first time, creates SOLITMDB001
.\scripts\backup-to-sqlserver.ps1 -Environment Prod                   # after that
```

Each run replaces `dbo.Ysa14Docs` with exactly what D1 holds, in one transaction, and refreshes these views: `vw_Ysa14Members`, `vw_Ysa14Callings`, `vw_Ysa14Missionaries`, `vw_Ysa14Converts` and `vw_Ysa14Agendas`. Photos stay in R2. To run it on a schedule, point a Windows Task Scheduler job at the script, with the repo folder as the start-in directory. That copy is church member data, so keep the SQL Server access as tight as the site's.

## Adding people and changing access

- **To give someone access**, add their email to the Access policy.
- **To make someone an editor**, also add them to `ADMIN_EMAILS` with `npx wrangler secret put ADMIN_EMAILS`.
- **To remove someone**, take them out of the Access policy. They lose access on their next sign-in, and Access sessions expire after the session duration set on the application.
