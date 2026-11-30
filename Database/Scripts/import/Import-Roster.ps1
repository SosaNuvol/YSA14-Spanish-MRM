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
      - phone, email, photo, preferred name and notes are never overwritten, so what the bishopric added is kept;
      - a member who is no longer in the roster is only reported, never deactivated (do that in the page).

    With -FillContacts, the optional fields "phone", "email" and "pref" (preferred name) in the file are used too, but
    only where the member's value is EMPTY (and for new members). A phone is stored as written, plus its E.164 form
    when it can be understood (+18015551234), the same way the API does it. Other fields in the file (birthDate,
    address, ...) are ignored.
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

.PARAMETER FillContacts
    Also fill phone, email and preferred name from the file, only where the member has none yet.

.EXAMPLE
    .\Import-Roster.ps1 -Path D:\CodeBaseYSA14\roster-members.json -Environment Dev -WhatIf
    .\Import-Roster.ps1 -Path D:\CodeBaseYSA14\roster-members.json -Environment Dev

.EXAMPLE
    .\Import-Roster.ps1 -Path D:\CodeBaseYSA14\membership-roster.json -Environment Dev -FillContacts -WhatIf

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

    [switch]$WhatIf,

    [switch]$FillContacts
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

# E.164 for a phone as typed, or $null; the same rules as the API (Ysa14.Business/Helpers/Phones.cs).
function ConvertTo-E164([string]$typed) {
    if ([string]::IsNullOrWhiteSpace($typed)) { return $null }
    $t = $typed.Trim()
    $cut = $t.IndexOfAny([char[]]'xXeE,;')
    if ($cut -gt 0) { $t = $t.Substring(0, $cut) }
    $digits = -join ($t.ToCharArray() | Where-Object { $_ -ge '0' -and $_ -le '9' })
    if ($digits.Length -eq 0) { return $null }
    if ($t.StartsWith('+') -or $t.StartsWith('00')) {
        if ($t.StartsWith('00')) { $digits = $digits.Substring(2) }
        if ($digits.Length -ge 8 -and $digits.Length -le 15 -and $digits[0] -ne '0') { return '+' + $digits }
        return $null
    }
    if ($digits.Length -eq 10 -and $digits[0] -ge '2') { return '+1' + $digits }
    if ($digits.Length -eq 11 -and $digits[0] -eq '1' -and $digits[1] -ge '2') { return '+' + $digits }
    return $null
}
function Get-OptionalText($row, [string]$name) {
    if ($null -eq $row.PSObject.Properties[$name] -or $null -eq $row.$name) { return $null }
    $v = ([string]$row.$name).Trim()
    if ($v -eq '') { return $null }
    return $v
}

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
        $ageValue = 0
        if ([int]::TryParse("$($r.age)", [ref]$ageValue) -and $ageValue -ge 0 -and $ageValue -le 120) { $age = $ageValue }
        else { $problems.Add("row ${n}: age must be a whole number from 0 to 120") }
    }
    $pref = $null; $phone = $null; $phoneE164 = $null; $email = $null
    if ($FillContacts) {
        $pref = Get-OptionalText $r 'pref'
        $phone = Get-OptionalText $r 'phone'
        $email = Get-OptionalText $r 'email'
        if ($email) { $email = $email.ToLowerInvariant() }
        if ($pref -and $pref.Length -gt 100) { $problems.Add("row ${n}: pref is longer than 100 characters") }
        if ($phone -and $phone.Length -gt 30) { $problems.Add("row ${n}: phone is longer than 30 characters") }
        if ($email -and ($email.Length -gt 254 -or $email -notmatch '^[^@\s]+@[^@\s]+$')) { $problems.Add("row ${n}: email is not an email address") }
        $phoneE164 = ConvertTo-E164 $phone
    }
    if ($id -notmatch '^[A-Za-z0-9_.~:@+-]{1,100}$') { $problems.Add("row ${n}: id is missing or has characters that are not allowed") }
    elseif ($seen.ContainsKey($id)) { $problems.Add("row ${n}: id repeats row $($seen[$id])") }
    else { $seen[$id] = $n }
    if (-not $given -or $given.Length -gt 100) { $problems.Add("row ${n}: given is missing or longer than 100 characters") }
    if (-not $surname -or $surname.Length -gt 100) { $problems.Add("row ${n}: surname is missing or longer than 100 characters") }
    if ($gender -and $gender.Length -gt 20) { $problems.Add("row ${n}: gender is longer than 20 characters") }
    $clean.Add([ordered]@{ id = $id; given = $given; surname = $surname; gender = $gender; age = $age;
                           pref = $pref; phone = $phone; phoneE164 = $phoneE164; email = $email })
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
                       Gender nvarchar(20) NULL, Age tinyint NULL, PreferredName nvarchar(100) NULL,
                       Phone nvarchar(30) NULL, PhoneE164 varchar(16) NULL, Email nvarchar(254) NULL);
INSERT INTO @Roster (ExternalId, GivenNames, Surnames, Gender, Age, PreferredName, Phone, PhoneE164, Email)
SELECT id, given, surname, gender, age, pref, phone, phoneE164, email
FROM OPENJSON(@json) WITH (id nvarchar(100), given nvarchar(100), surname nvarchar(100), gender nvarchar(20), age tinyint,
                           pref nvarchar(100), phone nvarchar(30), phoneE164 varchar(16), email nvarchar(254));

DECLARE @Inserted int, @Updated int, @Unchanged int, @NotInRoster int, @ContactsFilled int = 0;

-- -FillContacts: existing members with an empty phone, email or preferred name that the file can fill.
IF @Fill = 1
    SELECT @ContactsFilled = COUNT(*) FROM @Roster r
    JOIN YSA.Members m ON m.ExternalSource = 'ROSTER' AND m.ExternalId = r.ExternalId
    WHERE (NULLIF(m.Phone, N'') IS NULL AND r.Phone IS NOT NULL)
       OR (NULLIF(m.Email, N'') IS NULL AND r.Email IS NOT NULL)
       OR (NULLIF(m.PreferredName, N'') IS NULL AND r.PreferredName IS NOT NULL);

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

    -- -FillContacts: only empty values are filled; anything the bishopric entered stays.
    IF @Fill = 1
        UPDATE m SET
            m.Phone         = CASE WHEN NULLIF(m.Phone, N'') IS NULL AND r.Phone IS NOT NULL THEN r.Phone ELSE m.Phone END,
            m.PhoneE164     = CASE WHEN NULLIF(m.Phone, N'') IS NULL AND r.Phone IS NOT NULL THEN r.PhoneE164 ELSE m.PhoneE164 END,
            m.Email         = CASE WHEN NULLIF(m.Email, N'') IS NULL AND r.Email IS NOT NULL THEN r.Email ELSE m.Email END,
            m.PreferredName = CASE WHEN NULLIF(m.PreferredName, N'') IS NULL AND r.PreferredName IS NOT NULL THEN r.PreferredName ELSE m.PreferredName END,
            m.ModifiedDate  = SYSDATETIMEOFFSET()
        FROM YSA.Members m
        JOIN @Roster r ON m.ExternalSource = 'ROSTER' AND m.ExternalId = r.ExternalId
        WHERE (NULLIF(m.Phone, N'') IS NULL AND r.Phone IS NOT NULL)
           OR (NULLIF(m.Email, N'') IS NULL AND r.Email IS NOT NULL)
           OR (NULLIF(m.PreferredName, N'') IS NULL AND r.PreferredName IS NOT NULL);

    -- New members get a YSME proxy: YSME:P###:<guid> (Database/ProxyID-PrefixRegistry.md).
    -- Their contact fields are only set with -FillContacts (otherwise they are NULL in @Roster).
    INSERT INTO YSA.Members (Proxy, PartKey, ExternalSource, ExternalId, GivenNames, Surnames, Gender, Age,
                             PreferredName, Phone, PhoneE164, Email)
    SELECT 'YSME:' + k.PartKey + ':' + LOWER(CONVERT(varchar(36), g.Id)), k.PartKey, 'ROSTER', r.ExternalId,
           r.GivenNames, r.Surnames, r.Gender, r.Age, r.PreferredName, r.Phone, r.PhoneE164, r.Email
    FROM @Roster r
    CROSS APPLY (SELECT NEWID() AS Id) g
    CROSS APPLY (SELECT 'P' + RIGHT('000' + CONVERT(varchar(3), ABS(CHECKSUM(g.Id)) % 1000), 3) AS PartKey) k
    WHERE NOT EXISTS (SELECT 1 FROM YSA.Members m WHERE m.ExternalSource = 'ROSTER' AND m.ExternalId = r.ExternalId);

    COMMIT TRANSACTION;
END;

SELECT @Inserted AS Inserted, @Updated AS Updated, @Unchanged AS Unchanged, @NotInRoster AS NotInRoster,
       @ContactsFilled AS ContactsFilled;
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
    [void]$cmd.Parameters.AddWithValue('@Fill', [int][bool]$FillContacts)
    $rd = $cmd.ExecuteReader()
    [void]$rd.Read()
    $result = [pscustomobject]@{ Inserted = $rd['Inserted']; Updated = $rd['Updated']; Unchanged = $rd['Unchanged']; NotInRoster = $rd['NotInRoster']; ContactsFilled = $rd['ContactsFilled'] }
    $rd.Close()
}
finally {
    $cn.Close()
}

$verb = if ($WhatIf) { 'Would insert' } else { 'Inserted' }
Write-Host ("  {0}: {1}" -f $verb, $result.Inserted) -ForegroundColor Green
Write-Host ("  {0}: {1}" -f ($(if ($WhatIf) { 'Would update' } else { 'Updated' })), $result.Updated) -ForegroundColor Green
Write-Host ("  Unchanged: {0}" -f $result.Unchanged)
if ($FillContacts) {
    Write-Host ("  {0} contacts on existing members: {1} (empty phone, email or preferred name filled; nothing overwritten)" -f ($(if ($WhatIf) { 'Would fill' } else { 'Filled' })), $result.ContactsFilled) -ForegroundColor Green
}
if ($result.NotInRoster -gt 0) {
    Write-Host ("  {0} active roster member(s) are not in this file. They were left as they are; deactivate them in the page if they moved away." -f $result.NotInRoster) -ForegroundColor Yellow
}
if ($WhatIf) { Write-Host 'WhatIf: nothing changed.' -ForegroundColor Cyan }
exit 0
