# YSA14-Spanish-MRM

Bishopric tool for the Orem YSA 14th Ward (Spanish): meeting agendas, a callings board, future missionaries and new converts boards, and a ward directory with photos. The interface is in Spanish and English.

It runs at **https://ysa14.nuvol9.com**, behind Cloudflare Access.

> This repository is public. Never commit member data (rosters, exports), connection strings, passwords, `.dev.vars` or anything under `AI-Context/`. `.gitignore` already excludes `roster*.json`, `*.sql` outside `Database/`, `.dev.vars` and `AI-Context/`.

## Architecture

```
Browser ──► Cloudflare Access (email one-time PIN)
              │
              ├─► Cloudflare Worker (ysa14.nuvol9.com): serves public/, forwards /api/* to the API
              │
              └─► Cloudflare Tunnel ──► ASP.NET Core API (.NET 10, IIS) ──► SQL Server SOS_YSA14SP
```

| Piece | Folder | What it is |
|---|---|---|
| Database | `Database/` | SQL Server `SOS_YSA14SP`, schema `YSA`. Database-first: every change is a hand-written, idempotent migration in `Database/Migrations`, deployed with a wrapper in `Database/Scripts/deploy` (Dev first, then Prod). |
| API | `Source/` | ASP.NET Core API. Models are generated from the database by the AutoGenerator (AGC, `ysa14` profile). Responses use DSM envelopes from the `Source/Nuvol9-DSM` submodule. |
| Page | `public/` | The single-page app (`index.html`) and `api-client.js`, which connects it to the API. |
| Worker | `src/worker.js`, `wrangler.toml` | Serves the page and forwards `/api/*` to the API (`API_ORIGIN`), passing the Access token on. Stores nothing. |

### Who sees what

| Person | Sees |
|---|---|
| Admins (bishopric, clerks), listed in `YSA.AppUsers` | Everything, and can edit |
| Anyone else that Access lets in | Only the ward directory: who holds which calling, with their photo, phone and email |

The API filters the data before it is sent, so hiding it in the page is not what keeps it private.

### Environments

| | Dev | Prod |
|---|---|---|
| Database | Local SQL Server, `SOS_YSA14SP`, Windows auth | Production SQL Server, `SOS_YSA14SP`, SQL login from a DPAPI-saved credential |
| When | While a PR is open | Only after the PR is merged, and only with the owner's explicit go |

## Running it locally

1. Start the API against Dev (see `Source/README.md`), on http://localhost:5094.
2. Point the Worker at it and start it:

```powershell
Set-Content .dev.vars "API_ORIGIN=http://localhost:5094"   # .dev.vars is gitignored
npx wrangler dev --port 8787
```

3. Open http://localhost:8787. Locally the API signs you in as `Access:DevEmail`. An email listed as Admin in `YSA.AppUsers` sees everything; any other email sees only the directory.

## Getting the code

The DSM library is a git submodule:

```bash
git clone --recurse-submodules https://github.com/SosaNuvol/YSA14-Spanish-MRM
# or, in an existing clone:
git submodule update --init
```

## Working on a change

1. Open a GitHub issue, then a PR whose body says `Closes #<issue>`.
2. Database changes: a migration in `Database/Migrations` plus a deploy wrapper in `Database/Scripts/deploy`. Deploy to Dev with `-WhatIf`, then for real, and run it twice (the second run must skip).
3. Regenerate the API models with AGC against Dev, then build and test the API.
4. Merge, then deploy Prod in the order database, API, Worker.
