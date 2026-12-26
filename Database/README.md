# Database (SOS_YSA14SP, schema YSA)

Database-first: every change is a hand-written T-SQL migration. There are no EF migrations. The API's models are
generated from the live Dev schema by the AutoGenerator (AGC, profile `ysa14`).

| Folder | Holds |
|---|---|
| `Migrations/` | `YYYYMMDD_HHMM_<Verb>YSA_<What>.sql` (UTC), the source of truth, run in timestamp order. |
| `Schemas/`, `Tables/`, `Views/`, `Procedures/`, `Data/` | The current state of each object, one per file. A migration that changes an object also updates its file. |
| `Scripts/deploy/` | `Deploy_Migrations.ps1` (generic runner), one `Deploy_<YYYYMMDD_HHMM>_YSA_<Change>.ps1` wrapper per change, `Save-DeployCredential.ps1`. |
| `ProxyID-PrefixRegistry.md` | Proxy prefixes (`YS**`). |

## Environments

| | Dev | Prod |
|---|---|---|
| Server | `DESKTOP-GAHBRKG`, Windows auth | `SOLITMDB001`, SQL login saved with `Save-DeployCredential.ps1 -Name Prod` |
| Database | `SOS_YSA14SP` | `SOS_YSA14SP` |
| When | While the PR is open | After the PR is merged, and only with the owner's explicit go |

## Deploying a change

```powershell
cd Database\Scripts\deploy
.\Deploy_20261130_1600_YSA_InitialSchema.ps1 -Environment Dev -WhatIf
.\Deploy_20261130_1600_YSA_InitialSchema.ps1 -Environment Dev
```

Prod, after the merge and a backup:

```powershell
.\Deploy_20261130_1600_YSA_InitialSchema.ps1 -Environment Prod -ServerInstance SOLITMDB001 -CredentialName Prod -WhatIf
.\Deploy_20261130_1600_YSA_InitialSchema.ps1 -Environment Prod -ServerInstance SOLITMDB001 -CredentialName Prod
```

**Never run `Deploy_Migrations.ps1` on its own against Prod.** Always go through the change's wrapper.

## Loading the ward roster

The roster export (`roster-members.json`, a JSON array of `{id, given, surname, gender, age}`) is member data. Keep it
outside this repository, for example `D:\CodeBaseYSA14\roster-members.json`. The script refuses a file inside the
repository.

```powershell
cd Database\Scripts\import
.\Import-Roster.ps1 -Path D:\CodeBaseYSA14\roster-members.json -Environment Dev -WhatIf
.\Import-Roster.ps1 -Path D:\CodeBaseYSA14\roster-members.json -Environment Dev
```

- Rows match on `ExternalSource = 'ROSTER'` and the roster id, so running it again never makes duplicates.
- New people are inserted with a `YSME` proxy. For existing people, only the roster's fields (names, gender, age) are updated.
- Phone, email, photo, preferred name and notes are never touched.
- People missing from the file are reported, not deactivated.
- The whole file loads in one transaction, and the script prints only counts.

### From LCR custom reports (CSV)

`Import-LcrReports.ps1` updates the members from LCR custom reports saved as CSV, for example the sisters and the
brothers reports (columns: preferred name, full name, gender, address, birth date, individual email and phone). The
files are member data: keep them outside this repository.

```powershell
cd Database\Scripts\import
.\Import-LcrReports.ps1 -Path $HOME\Downloads\LCR_Sisters_2026-12-26.csv, $HOME\Downloads\LCR_Brothers_2026-12-26.csv -Environment Dev -WhatIf
```

- LCR reports have no member id, so each row is matched to a `ROSTER` member already in the database: by full name
  (accents and case ignored), then by an id made from the preferred name (what older imports used), then by birth
  date and gender when only one unmatched member has them. Anything else is a new member, with an id from the full name.
- It writes the roster JSON and `lcr-match-report-<date>-<Environment>.csv` (how each row matched, with names) next to the first
  CSV, then runs `Import-Roster.ps1 -FillContacts` with it, so the rules above apply: names, gender and age are
  updated, and phone, email, preferred name, birth date and address are only filled where they are empty.
- Check the report's `BirthDate` and `New` rows after `-WhatIf`, before loading Prod.
- Every load that changes the database (not `-WhatIf`) is recorded in `YSA.RosterSyncs` and `YSA.RosterSyncChanges`
  (migration `20261226_1600_AddYSA_RosterSyncs`), in the same transaction: who was added, which fields were updated
  (old and new value), which empty fields were filled, and which active members were not in the file. Admins see it
  in the app's **Sincronizaciones** tab. Without those tables the load still runs and says the history was not saved.

## Rules (from the Solasta database standards)

- Tables: PK `<Singular>ID`, then FKs (`<RefTable>Id`), `Proxy`/`PartKey`, business columns, then the audit tail
  (`IsActive`, `IsDeleted`, `ModifiedDate`, `ModifiedById uniqueidentifier`, `CreatedDate`, `CreatedById
  uniqueidentifier`, `DEX_ROW_TS`). Named constraints: `PK_`, `FK_`, `UQ_`, `CK_`, `DF_`, `IX_`.
- Soft delete with `IsActive = 0`. Never hard-delete rows that history points to.
- Invariants as `CHECK` constraints and filtered unique indexes.
- Every migration: header (dependencies, rollback, impact), one `XACT_ABORT` transaction, skip if applied, guarded
  idempotent statements, a `dbo.SchemaVersion` row. Test it locally twice; the second run must skip.
- A migration deployed beyond local Dev is never edited; changes are a new migration.
- After a change: run AGC (`ysa14` profile) against Dev, build and test the API, commit the generated files.

This is a single-ward database: there is no `DealerTenantId`, tenant guard or session context.
