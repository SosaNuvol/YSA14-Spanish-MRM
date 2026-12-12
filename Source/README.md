# API (Source/Ysa14)

ASP.NET Core (.NET 10) API for the bishopric tool, laid out like the Solasta API. Production runs on IIS on
QUADITMAPP001 (`api-ysa14.nuvol9.com`), reached through a Cloudflare Tunnel. It checks a NOAH token on every request (see Sign-in in the main README).

| Project | Holds |
|---|---|
| `Ysa14.WebApi.Host` | Controllers, sign-in (`Authorization/CloudflareAccess.cs`, `Authorization/NoahIdentity.cs`), DSM/NLog plumbing, `Program.cs` |
| `Ysa14.Business` | Facades (return DSM envelopes through `DsmFlow`), role rules, DTOs in the page's document shape |
| `Ysa14.Data` | `HistoricalEntity` and the AGC-generated models (`Models/YSA/*.generated.cs`) |
| `Ysa14.Data.Entity` | Repository interfaces |
| `Ysa14.Data.Repository` | `Ysa14DbContext` (+ generated DbSets and repositories), the keyless `vwDirectory` mapping |
| `Ysa14.DataAccess` | `UnitOfWork` (+ generated part) |
| `Ysa14.Tests` | xUnit: unit tests, and integration tests against Dev |
| `../Nuvol9-DSM` | DSM envelopes (git submodule) |

Never edit a `*.generated.cs` file. After a database change, run AGC (`--profile ysa14`) against Dev and commit
its output.

## Sign-in and roles

Every request must carry one of two tokens:

- A **NOAH identity server** access token in `Authorization: Bearer` (the Worker's sign-in). Checked against the
  server's keys (from `{Noah:Authority}/.well-known/openid-configuration`), issuer `Noah:Authority`, audience
  `Noah:Audience` (`ysa14-api`), `tenant_id` = `Noah:TenantId`, and `email_verified` = true. Used when `Noah:Authority`
  and `Noah:TenantId` are set (IIS app pool variables `Noah__Authority`, `Noah__TenantId`).
- Otherwise a Cloudflare Access token (`Cf-Access-Jwt-Assertion` header or `CF_Authorization` cookie).

For the Access token, the API checks the RS256 signature against `{TeamDomain}/cdn-cgi/access/certs`, the audience (the Access
application's AUD tag), the issuer and the expiry. The verified email gets its role from `YSA.AppUsers`; an email
that is not listed is a **Member** and only receives the directory (current callings, and the people holding them
with name, phone, email and photo). Writes also need the header `X-Requested-With: ysa14`.

Invitations: with `Noah:InviteClientId` (`ysa14-api-identity`) and `Noah:InviteClientSecret` (IIS variable
`Noah__InviteClientSecret`, never in appsettings) set, adding or re-activating someone in `/api/app-users` calls the
identity server's `POST /api/account/invite` (role `ysa14-member`, the ward's tenant). They get an email to set their
password. `POST /api/app-users/{email}/invite` sends it again; `POST /api/app-users/invite-all` sends it to everyone
active.

Roles in `YSA.AppUsers`: **SuperAdmin** (everything, plus managing `YSA.AppUsers` through `/api/app-users`), **Admin**
(bishopric, clerks: everything) and **Member** (anyone else: the directory only).

The admin list holds personal emails, so it never goes into git. It lives in a file outside the repository and is
loaded with `Database/Scripts/admin/Set-AppUsers.ps1` (`-WhatIf` first). After that, a SuperAdmin can change it
through the API.

## Running locally

```powershell
cd Source\Ysa14\Ysa14.WebApi.Host
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=DESKTOP-GAHBRKG;Database=SOS_YSA14SP;Integrated Security=True;TrustServerCertificate=True"
dotnet user-secrets set "Access:DevEmail" "you@example.com"   # Development only: skips Access
dotnet run                                                     # http://localhost:5094
```

`Access:DevEmail` is refused at startup in any environment other than Development.

## Tests

```powershell
cd Source\Ysa14
dotnet test                                   # unit tests; integration tests skip
$env:YSA14_TEST_DB = "Server=DESKTOP-GAHBRKG;Database=SOS_YSA14SP;Integrated Security=True;TrustServerCertificate=True"
dotnet test                                   # also runs the integration tests against Dev
```

The integration tests run the real API in memory with the real Access handler (tokens signed by a test key), write
rows to Dev and delete them at the end. They refuse to run against SOLITMDB001.

## Production

`deploy/Publish-Ysa14ApiProd.ps1` tests, publishes and copies the API to IIS on QUADITMAPP001 (backup,
`app_offline.htm`, health check, `-Rollback`). Settings live in the app pool's environment, set with
`deploy/Set-Ysa14ApiProdSecret.ps1`: `ConnectionStrings__DefaultConnection`, `Access__TeamDomain`,
`Access__Audience`. Production deploys happen only with the owner's explicit go.

### IIS app pool requirements

The app pool `api-ysa14.nuvol9.com` must run **No Managed Code** with **Load User Profile = True**
(Advanced Settings → Process Model). With it off, ASP.NET Core can't create its data-protection key ring and the
site answers 404 for every route. To check or fix it on QUADITMAPP001:

```powershell
Import-Module WebAdministration
Get-ItemProperty 'IIS:\AppPools\api-ysa14.nuvol9.com' -Name processModel.loadUserProfile
Set-ItemProperty 'IIS:\AppPools\api-ysa14.nuvol9.com' -Name processModel.loadUserProfile -Value True
Restart-WebAppPool 'api-ysa14.nuvol9.com'
```

The site listens on `http://localhost:7175` (7170 belongs to another site). The Cloudflare Tunnel route
`api-ysa14.nuvol9.com → http://localhost:7175` publishes it.
