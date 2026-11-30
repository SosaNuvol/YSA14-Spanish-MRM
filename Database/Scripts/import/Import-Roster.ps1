<#
.SYNOPSIS
    Loads the ward roster (roster-members.json) into YSA.Members, on Dev or Prod.

.DESCRIPTION
    The roster file is member data: keep it OUTSIDE this repository (for example D:\CodeBaseYSA14\roster-members.json)
    and never commit it. It is a JSON array of { "id", "given", "surname", "gender", "age" }, where "id" is the
    member's id in the roster export.

    Each row is matched on ExternalSource = 'ROSTER' and ExternalId = id:
      - a new id is inserted, with a new YSME proxy;
      - an existing member gets the roster's fields (given names, surnames, gender, age) when they changed;
      - phone, email, photo, preferred name and notes are never touched, so what the bishopric added is kept;
      - a member who is no longer in the roster is only reported, never deactivated (do that in the page).
    Everything runs in one transaction: either the whole roster loads or nothing changes.

    Nothing from the file is printed except counts and, for rejected rows, the row number and the problem.

.PARAMETER Path
    The roster JSON file. Refused if it is inside this repository.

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
    Validate the file and report what would be inserted and updated, without changing anything.

.EXAMPLE
    .\Import-Roster.ps1 -Path D:\CodeBaseYSA14\roster-members.json -Environment Dev -WhatIf
    .\Import-Roster.ps1 -Path D:\CodeBaseYSA14\roster-members.json -Environment Dev

.EXAMPLE
    .\Import-Roster.ps1 -Path D:\CodeBaseYSA14\roster-members.json -Environment Prod -ServerInstance SOLITMDB001 -CredentialName Prod -WhatIf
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

# --- The file ---------------------------------------------------------------------------------------------------
$full = (Resolve-Path -LiteralPath $Path).Path
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..\..')).Path
if ($full.StartsWith($repoRoot.TrimEnd('\') + '\', [StringComparison]::OrdinalIgnoreCase)) {
    throw "The roster file is inside the repository ($repoRoot). Move it outside the repository first; it is member data."
}

# Windows PowerShell 5.1 returns a JSON array as one object; piping it on enumerates the rows.
$parsed = Get-Content -LiteralPath $full -Raw -Encoding UTF8 | ConvertFrom-Json
$rows = @($parsed | ForEach-Object { $_ })
if ($rows.Count -eq 0) { throw 'The roster file has no rows.' }

$problems = New-Object System.Collections.Generic.List[string]
$seen = @{}
$clean = New-Object System.Collections.Generic.List[object]
for ($i = 0; $i -lt $rows.Count; $i++) {
    $r = $rows[$i]
    $n = $i + 1
    $id = [string]$r.id
    $given = ([string]$r.given).Trim()
    $surname = ([string]$r.surname).Trim()
    $gender = if ($null -ne $r.PSObject.Properties['gender'] -and $r.gender) { ([string]$r.gender).Trim() } else { $null }
    $age = $null
    if ($null -ne $r.PSObject.Properties['age'] -and "$($r.age)" -ne '') {
        $parsed = 0
        if ([int]::TryParse("$($r.age)", [ref]$parsed) -and $parsed -ge 0 -and $parsed -le 120) { $age = $parsed }
        else { $problems.Add("row ${n}: age must be a whole number from 0 to 120") }
    }
    if ($id -notmatch '^[A-Za-z0-9_.~:@+-]{1,100}$') { $problems.Add("row ${n}: id is missing or has characters that are not allowed") }
    elseif ($seen.ContainsKey($id)) { $problems.Add("row ${n}: id repeats row $($seen[$id])") }
    else { $seen[$id] = $n }
    if (-not $given -or $given.Length -gt 100) { $problems.Add("row ${n}: given is missing or longer than 100 characters") }
    if (-not $surname -or $surname.Length -gt 100) { $problems.Add("row ${n}: surname is missing or longer than 100 characters") }
    if ($gender -and $gender.Length -gt 20) { $problems.Add("row ${n}: gender is longer than 20 characters") }
    $clean.Add([ordered]@{ id = $id; given = $given; surname = $surname; gender = $gender; age = $age })
}
if ($problems.Count -gt 0) {
    Write-Host "The roster file has $($problems.Count) problem(s); nothing was loaded:" -ForegroundColor Red
    $problems | Select-Object -First 50 | ForEach-Object { Write-Host "  - $_" -ForegroundColor Red }
    exit 1
}
$json = $clean | ConvertTo-Json -Depth 3 -Compress
if ($clean.Count -eq 1) { $json = "[$json]" }

# --- The database -----------------------------------------------------------------------------------------------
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
Write-Host "=== Roster import: $Environment ($ServerInstance / $Database), $($clean.Count) rows ===" -ForegroundColor Cyan

if ($Environment -eq 'Prod' -and -not $WhatIf) {
    Write-Host 'This changes PRODUCTION member data. Run it in Dev first, and with -WhatIf.' -ForegroundColor Red
    $expected = "$ServerInstance/$Database"
    $typed = if ($ConfirmTarget) { $ConfirmTarget } else { Read-Host "Type '$expected' to continue" }
    if ($typed -ne $expected) { Write-Host 'Not confirmed. Nothing changed.' -ForegroundColor Yellow; exit 1 }
}

# One statement: parse the JSON, compare, and (unless -WhatIf) write, inside one transaction.
$sql = @'
SET XACT_ABORT ON;
DECLARE @Roster TABLE (ExternalId nvarchar(100) PRIMARY KEY, GivenNames nvarchar(100), Surnames nvarchar(100),
                       Gender nvarchar(20) NULL, Age tinyint NULL);
INSERT INTO @Roster (ExternalId, GivenNames, Surnames, Gender, Age)
SELECT id, given, surname, gender, age
FROM OPENJSON(@json) WITH (id nvarchar(100), given nvarchar(100), surname nvarchar(100), gender nvarchar(20), age tinyint);

DECLARE @Inserted int, @Updated int, @Unchanged int, @NotInRoster int;

SELECT @Inserted = COUNT(*) FROM @Roster r
WHERE NOT EXISTS (SELECT 1 FROM YSA.Members m WHERE m.ExternalSource = 'ROSTER' AND m.ExternalId = r.ExternalId);

SELECT @Updated = COUNT(*) FROM @Roster r
JOIN YSA.Members m ON m.ExternalSource = 'ROSTER' AND m.ExternalId = r.ExternalId
WHERE m.GivenNames <> r.GivenNames OR m.Surnames <> r.Surnames
   OR ISNULL(m.Gender, N'') <> ISNULL(r.Gender, N'') OR ISNULL(m.Age, 255) <> ISNULL(r.Age, 255);

SELECT @Unchanged = (SELECT COUNT(*) FROM @Roster) - @Inserted - @Updated;

SELECT @NotInRoster = COUNT(*) FROM YSA.Members m
WHERE m.ExternalSource = 'ROSTER' AND m.IsActive = 1
  AND NOT EXISTS (SELECT 1 FROM @Roster r WHERE r.ExternalId = m.ExternalId);

IF @WhatIf = 0
BEGIN
    BEGIN TRANSACTION;

    UPDATE m SET m.GivenNames = r.GivenNames, m.Surnames = r.Surnames, m.Gender = r.Gender, m.Age = r.Age,
                 m.ModifiedDate = SYSDATETIMEOFFSET()
    FROM YSA.Members m
    JOIN @Roster r ON m.ExternalSource = 'ROSTER' AND m.ExternalId = r.ExternalId
    WHERE m.GivenNames <> r.GivenNames OR m.Surnames <> r.Surnames
       OR ISNULL(m.Gender, N'') <> ISNULL(r.Gender, N'') OR ISNULL(m.Age, 255) <> ISNULL(r.Age, 255);

    -- New members get a YSME proxy: YSME:P###:<guid> (Database/ProxyID-PrefixRegistry.md).
    INSERT INTO YSA.Members (Proxy, PartKey, ExternalSource, ExternalId, GivenNames, Surnames, Gender, Age)
    SELECT 'YSME:' + k.PartKey + ':' + LOWER(CONVERT(varchar(36), g.Id)), k.PartKey, 'ROSTER', r.ExternalId,
           r.GivenNames, r.Surnames, r.Gender, r.Age
    FROM @Roster r
    CROSS APPLY (SELECT NEWID() AS Id) g
    CROSS APPLY (SELECT 'P' + RIGHT('000' + CONVERT(varchar(3), ABS(CHECKSUM(g.Id)) % 1000), 3) AS PartKey) k
    WHERE NOT EXISTS (SELECT 1 FROM YSA.Members m WHERE m.ExternalSource = 'ROSTER' AND m.ExternalId = r.ExternalId);

    COMMIT TRANSACTION;
END;

SELECT @Inserted AS Inserted, @Updated AS Updated, @Unchanged AS Unchanged, @NotInRoster AS NotInRoster;
'@

$cn = New-Object System.Data.SqlClient.SqlConnection $builder.ConnectionString
$cn.Open()
try {
    $cmd = $cn.CreateCommand()
    $cmd.CommandText = $sql
    $cmd.CommandTimeout = 120
    [void]$cmd.Parameters.Add('@json', [System.Data.SqlDbType]::NVarChar, -1)
    $cmd.Parameters['@json'].Value = $json
    [void]$cmd.Parameters.AddWithValue('@WhatIf', [int][bool]$WhatIf)
    $rd = $cmd.ExecuteReader()
    [void]$rd.Read()
    $result = [pscustomobject]@{ Inserted = $rd['Inserted']; Updated = $rd['Updated']; Unchanged = $rd['Unchanged']; NotInRoster = $rd['NotInRoster'] }
    $rd.Close()
}
finally {
    $cn.Close()
}

$verb = if ($WhatIf) { 'Would insert' } else { 'Inserted' }
Write-Host ("  {0}: {1}" -f $verb, $result.Inserted) -ForegroundColor Green
Write-Host ("  {0}: {1}" -f ($(if ($WhatIf) { 'Would update' } else { 'Updated' })), $result.Updated) -ForegroundColor Green
Write-Host ("  Unchanged: {0}" -f $result.Unchanged)
if ($result.NotInRoster -gt 0) {
    Write-Host ("  {0} active roster member(s) are not in this file. They were left as they are; deactivate them in the page if they moved away." -f $result.NotInRoster) -ForegroundColor Yellow
}
if ($WhatIf) { Write-Host 'WhatIf: nothing changed.' -ForegroundColor Cyan }
exit 0
