<#
.SYNOPSIS
    Loads who may sign in as SuperAdmin or Admin (YSA.AppUsers) from a file kept outside this repository.

.DESCRIPTION
    The list holds personal emails, and this repository is public, so it never goes into a migration or into git.
    Keep it outside the repository, for example D:\CodeBaseYSA14\app-users.json:

        [
          { "email": "someone@example.com", "displayName": "Name (calling)", "role": "SuperAdmin" },
          { "email": "other@example.com",   "displayName": "Name (calling)", "role": "Admin" }
        ]

    Each entry is matched on its (lower-case) email: a new email is added, an existing one gets the file's name and
    role and is reactivated. People not in the file are only reported, never changed. Anyone Access lets in who is
    not listed (or is inactive) is a Member and only sees the ward directory.
    Afterwards a SuperAdmin can manage the list through the API (/api/app-users).

    Everything runs in one transaction. Only counts are printed.

.PARAMETER Path
    The JSON file. Refused if it is inside this repository.

.PARAMETER Environment
    Dev (local, Windows auth against DESKTOP-GAHBRKG by default) or Prod.

.PARAMETER ServerInstance
    SQL Server instance. Defaults to DESKTOP-GAHBRKG for Dev. Required for Prod.

.PARAMETER Database
    Target database. Default SOS_YSA14SP.

.PARAMETER CredentialName
    Load the SQL login saved with ..\deploy\Save-DeployCredential.ps1 under this name (Prod).

.PARAMETER ConfirmTarget
    For Prod, the 'server/database' text you would otherwise type at the prompt.

.PARAMETER WhatIf
    Validate the file and report what would change, without changing anything.

.EXAMPLE
    .\Set-AppUsers.ps1 -Path D:\CodeBaseYSA14\app-users.json -Environment Prod -ServerInstance SOLITMDB001 -CredentialName Prod -WhatIf
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$Path,

    [Parameter(Mandatory = $true)]
    [ValidateSet('Dev', 'Prod')]
    [string]$Environment,

    [string]$ServerInstance,

    [string]$Database = 'SOS_YSA14SP',

    [ValidatePattern('^[A-Za-z0-9_-]+$')]
    [string]$CredentialName,

    [string]$ConfirmTarget,

    [switch]$WhatIf
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

if (-not $ServerInstance) {
    if ($Environment -eq 'Prod') { throw 'Prod needs -ServerInstance.' }
    $ServerInstance = 'DESKTOP-GAHBRKG'
}

$full = (Resolve-Path -LiteralPath $Path).Path
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..\..')).Path
if ($full.StartsWith($repoRoot.TrimEnd('\') + '\', [StringComparison]::OrdinalIgnoreCase)) {
    throw "The file is inside the repository ($repoRoot). Move it outside first; it holds personal emails."
}

# Windows PowerShell 5.1 returns a JSON array as one object; piping it on enumerates the rows.
$parsed = Get-Content -LiteralPath $full -Raw -Encoding UTF8 | ConvertFrom-Json
$rows = @($parsed | ForEach-Object { $_ })
if ($rows.Count -eq 0) { throw 'The file has no entries.' }

$problems = New-Object System.Collections.Generic.List[string]
$clean = New-Object System.Collections.Generic.List[object]
$seen = @{}
for ($i = 0; $i -lt $rows.Count; $i++) {
    $n = $i + 1
    $email = ([string]$rows[$i].email).Trim().ToLowerInvariant()
    $name = if ($rows[$i].PSObject.Properties['displayName'] -and $rows[$i].displayName) { ([string]$rows[$i].displayName).Trim() } else { $null }
    $role = [string]$rows[$i].role
    if ($email -notmatch '^[^@\s]+@[^@\s]+\.[^@\s]+$' -or $email.Length -gt 254) { $problems.Add("entry ${n}: email is not an email address") }
    elseif ($seen.ContainsKey($email)) { $problems.Add("entry ${n}: email repeats entry $($seen[$email])") }
    else { $seen[$email] = $n }
    if ($role -cnotin @('SuperAdmin', 'Admin', 'Member')) { $problems.Add("entry ${n}: role must be SuperAdmin, Admin or Member") }
    if ($name -and $name.Length -gt 150) { $problems.Add("entry ${n}: displayName is longer than 150 characters") }
    $clean.Add([ordered]@{ email = $email; displayName = $name; role = $role })
}
if (-not ($clean | Where-Object { $_.role -eq 'SuperAdmin' })) { $problems.Add('the file has no SuperAdmin; at least one person must be able to manage the list') }
if ($problems.Count -gt 0) {
    Write-Host "The file has $($problems.Count) problem(s); nothing was changed:" -ForegroundColor Red
    $problems | ForEach-Object { Write-Host "  - $_" -ForegroundColor Red }
    exit 1
}
$json = $clean | ConvertTo-Json -Depth 3 -Compress
if ($clean.Count -eq 1) { $json = "[$json]" }

$credential = $null
if ($CredentialName) {
    $savedPath = Join-Path $env:APPDATA "Solasta\DeployCredentials\$CredentialName.xml"
    if (-not (Test-Path $savedPath)) { throw "No saved login '$CredentialName'. Run ..\deploy\Save-DeployCredential.ps1 -Name $CredentialName first." }
    $credential = Import-Clixml -Path $savedPath
}
$builder = New-Object System.Data.SqlClient.SqlConnectionStringBuilder
$builder['Data Source'] = $ServerInstance
$builder['Initial Catalog'] = $Database
if ($credential) {
    $builder['User ID'] = $credential.UserName
    $builder['Password'] = $credential.GetNetworkCredential().Password
} else {
    $builder['Integrated Security'] = $true
}

Write-Host ''
Write-Host "=== AppUsers: $Environment ($ServerInstance / $Database), $($clean.Count) entries ===" -ForegroundColor Cyan
if ($Environment -eq 'Prod' -and -not $WhatIf) {
    Write-Host 'This changes who is an admin in PRODUCTION.' -ForegroundColor Red
    $expected = "$ServerInstance/$Database"
    $typed = if ($ConfirmTarget) { $ConfirmTarget } else { Read-Host "Type '$expected' to continue" }
    if ($typed -ne $expected) { Write-Host 'Not confirmed. Nothing changed.' -ForegroundColor Yellow; exit 1 }
}

$sql = @'
SET XACT_ABORT ON;
DECLARE @List TABLE (Email nvarchar(254) PRIMARY KEY, DisplayName nvarchar(150) NULL, Role varchar(10));
INSERT INTO @List (Email, DisplayName, Role)
SELECT email, displayName, role FROM OPENJSON(@json) WITH (email nvarchar(254), displayName nvarchar(150), role varchar(10));

DECLARE @Added int, @Changed int, @Unchanged int, @NotInFile int;
SELECT @Added = COUNT(*) FROM @List l WHERE NOT EXISTS (SELECT 1 FROM YSA.AppUsers u WHERE u.Email = l.Email);
SELECT @Changed = COUNT(*) FROM @List l JOIN YSA.AppUsers u ON u.Email = l.Email
WHERE u.Role <> l.Role OR ISNULL(u.DisplayName, N'') <> ISNULL(l.DisplayName, N'') OR u.IsActive = 0;
SELECT @Unchanged = (SELECT COUNT(*) FROM @List) - @Added - @Changed;
SELECT @NotInFile = COUNT(*) FROM YSA.AppUsers u WHERE u.IsActive = 1 AND NOT EXISTS (SELECT 1 FROM @List l WHERE l.Email = u.Email);

IF @WhatIf = 0
BEGIN
    BEGIN TRANSACTION;
    UPDATE u SET u.Role = l.Role, u.DisplayName = l.DisplayName, u.IsActive = 1, u.ModifiedDate = SYSDATETIMEOFFSET()
    FROM YSA.AppUsers u JOIN @List l ON u.Email = l.Email
    WHERE u.Role <> l.Role OR ISNULL(u.DisplayName, N'') <> ISNULL(l.DisplayName, N'') OR u.IsActive = 0;
    INSERT INTO YSA.AppUsers (Email, DisplayName, Role)
    SELECT l.Email, l.DisplayName, l.Role FROM @List l WHERE NOT EXISTS (SELECT 1 FROM YSA.AppUsers u WHERE u.Email = l.Email);
    COMMIT TRANSACTION;
END;

SELECT @Added AS Added, @Changed AS Changed, @Unchanged AS Unchanged, @NotInFile AS NotInFile,
       (SELECT COUNT(*) FROM @List WHERE Role = 'SuperAdmin') AS SuperAdmins, (SELECT COUNT(*) FROM @List WHERE Role = 'Admin') AS Admins;
'@

$cn = New-Object System.Data.SqlClient.SqlConnection $builder.ConnectionString
$cn.Open()
try {
    $cmd = $cn.CreateCommand()
    $cmd.CommandText = $sql
    [void]$cmd.Parameters.Add('@json', [System.Data.SqlDbType]::NVarChar, -1)
    $cmd.Parameters['@json'].Value = $json
    [void]$cmd.Parameters.AddWithValue('@WhatIf', [int][bool]$WhatIf)
    $rd = $cmd.ExecuteReader()
    [void]$rd.Read()
    $r = [pscustomobject]@{ Added = $rd['Added']; Changed = $rd['Changed']; Unchanged = $rd['Unchanged']; NotInFile = $rd['NotInFile']; SuperAdmins = $rd['SuperAdmins']; Admins = $rd['Admins'] }
    $rd.Close()
}
finally {
    $cn.Close()
}

$pre = if ($WhatIf) { 'Would ' } else { '' }
Write-Host ("  {0}add: {1}" -f $pre, $r.Added) -ForegroundColor Green
Write-Host ("  {0}change: {1}" -f $pre, $r.Changed) -ForegroundColor Green
Write-Host ("  Unchanged: {0}" -f $r.Unchanged)
Write-Host ("  In the file: {0} SuperAdmin, {1} Admin" -f $r.SuperAdmins, $r.Admins)
if ($r.NotInFile -gt 0) { Write-Host ("  {0} active user(s) are not in the file and were left as they are." -f $r.NotInFile) -ForegroundColor Yellow }
if ($WhatIf) { Write-Host 'WhatIf: nothing changed.' -ForegroundColor Cyan }
exit 0
