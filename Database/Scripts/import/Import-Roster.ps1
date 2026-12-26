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

    With -FillContacts, the optional fields "phone", "email", "pref" (preferred name), "birthDate" ("yyyy-MM-dd")
    and "address" ({street1, street2, city, state, postalCode, country}) in the file are used too, but only where the
    member's value is EMPTY (and for new members). The address is filled only when the member has no address at all,
    so two addresses are never mixed. A phone is stored as written, plus its E.164 form when it can be understood
    (+18015551234), the same way the API does it. Birth date and address are admins-only data in the site.

    With -SyncSource lcr-members (Import-LcrReports.ps1), the file's address is also kept as LCR's address
    (YSA.Members.LcrAddress*, LcrAddressDate; migration 20261226_1900_AlterYSA_MembersLcrAddress), for every member in
    the file, whatever the member's current address is. The app compares the two (Miembros > Direcciones vs LCR).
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
    Also fill phone, email, preferred name, birth date and address from the file, only where the member has none yet.

.PARAMETER SyncSource
    How the run is named in the sync history (YSA.SyncRuns, shown in the app under Llamamientos > Sincronizar con LCR):
    roster (default) or lcr-members (Import-LcrReports.ps1 passes it). Every member added, and every member whose
    names, gender, age or empty contacts changed, is written to YSA.SyncChanges with what changed, in the same
    transaction, and so is every active member the file does not have (as "missing": they stay active). Nothing is recorded with -WhatIf, when nothing changed, or before migration
    20261226_1600_AddYSA_SyncHistory is deployed.

.PARAMETER SyncNotes
    Optional note for the sync history (for example the report files' names). Never put member data in it.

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

    [switch]$FillContacts,

    [ValidateSet('roster', 'lcr-members')]
    [string]$SyncSource = 'roster',

    [string]$SyncNotes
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
    $pref = $null; $phone = $null; $phoneE164 = $null; $email = $null; $birthDate = $null
    $street1 = $null; $street2 = $null; $city = $null; $state = $null; $postal = $null; $country = $null
    if ($FillContacts) {
        $pref = Get-OptionalText $r 'pref'
        $phone = Get-OptionalText $r 'phone'
        $email = Get-OptionalText $r 'email'
        if ($email) { $email = $email.ToLowerInvariant() }
        if ($pref -and $pref.Length -gt 100) { $problems.Add("row ${n}: pref is longer than 100 characters") }
        if ($phone -and $phone.Length -gt 30) { $problems.Add("row ${n}: phone is longer than 30 characters") }
        if ($email -and ($email.Length -gt 254 -or $email -notmatch '^[^@\s]+@[^@\s]+$')) { $problems.Add("row ${n}: email is not an email address") }
        $phoneE164 = ConvertTo-E164 $phone
        $birthDate = Get-OptionalText $r 'birthDate'
        if ($birthDate) {
            $d = [datetime]::MinValue
            if (-not [datetime]::TryParseExact($birthDate, 'yyyy-MM-dd', [Globalization.CultureInfo]::InvariantCulture, 'None', [ref]$d) -or $d.Year -lt 1900 -or $d -gt (Get-Date)) {
                $problems.Add("row ${n}: birthDate must be a past date written yyyy-MM-dd")
            }
        }
        if ($null -ne $r.PSObject.Properties['address'] -and $r.address) {
            $street1 = Get-OptionalText $r.address 'street1'; $street2 = Get-OptionalText $r.address 'street2'
            $city = Get-OptionalText $r.address 'city'; $state = Get-OptionalText $r.address 'state'
            $postal = Get-OptionalText $r.address 'postalCode'; $country = Get-OptionalText $r.address 'country'
            foreach ($check in @(@($street1, 'street1', 150), @($street2, 'street2', 150), @($city, 'city', 100),
                                 @($state, 'state', 100), @($postal, 'postalCode', 20), @($country, 'country', 100))) {
                if ($check[0] -and $check[0].Length -gt $check[2]) { $problems.Add("row ${n}: address.$($check[1]) is longer than $($check[2]) characters") }
            }
        }
    }
    if ($id -notmatch '^[A-Za-z0-9_.~:@+-]{1,100}$') { $problems.Add("row ${n}: id is missing or has characters that are not allowed") }
    elseif ($seen.ContainsKey($id)) { $problems.Add("row ${n}: id repeats row $($seen[$id])") }
    else { $seen[$id] = $n }
    if (-not $given -or $given.Length -gt 100) { $problems.Add("row ${n}: given is missing or longer than 100 characters") }
    if (-not $surname -or $surname.Length -gt 100) { $problems.Add("row ${n}: surname is missing or longer than 100 characters") }
    if ($gender -and $gender.Length -gt 20) { $problems.Add("row ${n}: gender is longer than 20 characters") }
    $clean.Add([ordered]@{ id = $id; given = $given; surname = $surname; gender = $gender; age = $age;
                           pref = $pref; phone = $phone; phoneE164 = $phoneE164; email = $email; birthDate = $birthDate;
                           street1 = $street1; street2 = $street2; city = $city; state = $state; postalCode = $postal; country = $country })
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
# It needs YSA.Members.LcrAddress* (migration 20261226_1900_AlterYSA_MembersLcrAddress); check that first.
$pre = New-Object System.Data.SqlClient.SqlConnection $builder.ConnectionString
$pre.Open()
try {
    $c = $pre.CreateCommand()
    $c.CommandText = "SELECT CASE WHEN COL_LENGTH(N'YSA.Members', N'LcrAddressStreet1') IS NULL THEN 0 ELSE 1 END;"
    $hasLcrAddress = [int]$c.ExecuteScalar()
}
finally {
    $pre.Close()
}
if ($hasLcrAddress -ne 1) {
    Write-Host 'Stopping: deploy migration 20261226_1900_AlterYSA_MembersLcrAddress first (..\deploy\Deploy_20261226_1900_YSA_MembersLcrAddress.ps1). Nothing changed.' -ForegroundColor Red
    exit 1
}
$sql = @'
SET XACT_ABORT ON;
DECLARE @Roster TABLE (ExternalId nvarchar(100) PRIMARY KEY, GivenNames nvarchar(100), Surnames nvarchar(100),
                       Gender nvarchar(20) NULL, Age tinyint NULL, PreferredName nvarchar(100) NULL,
                       Phone nvarchar(30) NULL, PhoneE164 varchar(16) NULL, Email nvarchar(254) NULL, BirthDate date NULL,
                       Street1 nvarchar(150) NULL, Street2 nvarchar(150) NULL, City nvarchar(100) NULL, State nvarchar(100) NULL,
                       PostalCode nvarchar(20) NULL, Country nvarchar(100) NULL,
                       HasAddress AS (CASE WHEN COALESCE(Street1, Street2, City, State, PostalCode, Country) IS NULL THEN 0 ELSE 1 END));
INSERT INTO @Roster (ExternalId, GivenNames, Surnames, Gender, Age, PreferredName, Phone, PhoneE164, Email, BirthDate,
                     Street1, Street2, City, State, PostalCode, Country)
SELECT id, given, surname, gender, age, pref, phone, phoneE164, email, birthDate, street1, street2, city, state, postalCode, country
FROM OPENJSON(@json) WITH (id nvarchar(100), given nvarchar(100), surname nvarchar(100), gender nvarchar(20), age tinyint,
                           pref nvarchar(100), phone nvarchar(30), phoneE164 varchar(16), email nvarchar(254), birthDate date,
                           street1 nvarchar(150), street2 nvarchar(150), city nvarchar(100), state nvarchar(100),
                           postalCode nvarchar(20), country nvarchar(100));

DECLARE @Inserted int, @Updated int, @Unchanged int, @NotInRoster int, @ContactsFilled int = 0;

-- -FillContacts: existing members with an empty phone, email, preferred name, birth date or address the file can fill.
IF @Fill = 1
    SELECT @ContactsFilled = COUNT(*) FROM @Roster r
    JOIN YSA.Members m ON m.ExternalSource = 'ROSTER' AND m.ExternalId = r.ExternalId
    WHERE (NULLIF(m.Phone, N'') IS NULL AND r.Phone IS NOT NULL)
       OR (NULLIF(m.Email, N'') IS NULL AND r.Email IS NOT NULL)
       OR (NULLIF(m.PreferredName, N'') IS NULL AND r.PreferredName IS NOT NULL)
       OR (m.BirthDate IS NULL AND r.BirthDate IS NOT NULL)
       OR (COALESCE(m.AddressStreet1, m.AddressStreet2, m.AddressCity, m.AddressState, m.AddressPostalCode, m.AddressCountry) IS NULL AND r.HasAddress = 1);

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

    -- The sync history (migration 20261226_1600_AddYSA_SyncHistory): what this run changes, read before it changes it.
    DECLARE @New TABLE (ExternalId nvarchar(100) PRIMARY KEY);
    INSERT INTO @New (ExternalId)
    SELECT r.ExternalId FROM @Roster r
    WHERE NOT EXISTS (SELECT 1 FROM YSA.Members m WHERE m.ExternalSource = 'ROSTER' AND m.ExternalId = r.ExternalId);
    DECLARE @Log TABLE (Action varchar(12), TargetProxy varchar(100) NULL, Label nvarchar(300), Details nvarchar(2000) NULL);
    IF OBJECT_ID(N'YSA.SyncChanges', N'U') IS NOT NULL
    BEGIN
        INSERT INTO @Log (Action, TargetProxy, Label, Details)
        SELECT 'updated', m.Proxy, LEFT(r.GivenNames + N' ' + r.Surnames, 300), LEFT(NULLIF(CONCAT(
                   CASE WHEN m.GivenNames <> r.GivenNames THEN CONCAT(N'given names: ', m.GivenNames, N' -> ', r.GivenNames, N'; ') END,
                   CASE WHEN m.Surnames <> r.Surnames THEN CONCAT(N'surnames: ', m.Surnames, N' -> ', r.Surnames, N'; ') END,
                   CASE WHEN ISNULL(m.Gender, N'') <> ISNULL(r.Gender, N'') THEN CONCAT(N'gender: ', ISNULL(m.Gender, N'(empty)'), N' -> ', ISNULL(r.Gender, N'(empty)'), N'; ') END,
                   CASE WHEN ISNULL(m.Age, 255) <> ISNULL(r.Age, 255) THEN CONCAT(N'age: ', ISNULL(CONVERT(nvarchar(3), m.Age), N'(empty)'), N' -> ', ISNULL(CONVERT(nvarchar(3), r.Age), N'(empty)'), N'; ') END,
                   CASE WHEN @Fill = 1 AND NULLIF(m.Phone, N'') IS NULL AND r.Phone IS NOT NULL THEN CONCAT(N'phone: (empty) -> ', r.Phone, N'; ') END,
                   CASE WHEN @Fill = 1 AND NULLIF(m.Email, N'') IS NULL AND r.Email IS NOT NULL THEN CONCAT(N'email: (empty) -> ', r.Email, N'; ') END,
                   CASE WHEN @Fill = 1 AND NULLIF(m.PreferredName, N'') IS NULL AND r.PreferredName IS NOT NULL THEN CONCAT(N'preferred name: (empty) -> ', r.PreferredName, N'; ') END,
                   CASE WHEN @Fill = 1 AND m.BirthDate IS NULL AND r.BirthDate IS NOT NULL THEN N'birth date: (empty) -> filled; ' END,
                   CASE WHEN @Fill = 1 AND r.HasAddress = 1 AND COALESCE(m.AddressStreet1, m.AddressStreet2, m.AddressCity, m.AddressState, m.AddressPostalCode, m.AddressCountry) IS NULL
                        THEN CONCAT(N'address: (empty) -> ', CONCAT_WS(N', ', r.Street1, r.Street2, r.City, r.State, r.PostalCode), N'; ') END,
                   -- LCR's own address changed since the last LCR reports (not logged the first time it is read).
                   CASE WHEN @Lcr = 1 AND m.LcrAddressDate IS NOT NULL
                             AND CONCAT_WS(N'|', m.LcrAddressStreet1, m.LcrAddressStreet2, m.LcrAddressCity, m.LcrAddressState, m.LcrAddressPostalCode, m.LcrAddressCountry)
                              <> CONCAT_WS(N'|', r.Street1, r.Street2, r.City, r.State, r.PostalCode, r.Country)
                        THEN CONCAT(N'LCR address: ', ISNULL(NULLIF(CONCAT_WS(N', ', m.LcrAddressStreet1, m.LcrAddressStreet2, m.LcrAddressCity, m.LcrAddressState, m.LcrAddressPostalCode), N''), N'(empty)'),
                                    N' -> ', ISNULL(NULLIF(CONCAT_WS(N', ', r.Street1, r.Street2, r.City, r.State, r.PostalCode), N''), N'(empty)'), N'; ') END), N''), 2000)
        FROM YSA.Members m
        JOIN @Roster r ON m.ExternalSource = 'ROSTER' AND m.ExternalId = r.ExternalId;
        DELETE FROM @Log WHERE Details IS NULL;
    END;

    UPDATE m SET m.GivenNames = r.GivenNames, m.Surnames = r.Surnames, m.Gender = r.Gender, m.Age = r.Age,
                 m.ModifiedDate = SYSDATETIMEOFFSET()
    FROM YSA.Members m
    JOIN @Roster r ON m.ExternalSource = 'ROSTER' AND m.ExternalId = r.ExternalId
    WHERE m.GivenNames <> r.GivenNames OR m.Surnames <> r.Surnames
       OR ISNULL(m.Gender, N'') <> ISNULL(r.Gender, N'') OR ISNULL(m.Age, 255) <> ISNULL(r.Age, 255);

    -- -FillContacts: only empty values are filled; anything the bishopric entered stays. The address is taken as a
    -- whole, and only when the member has no address at all.
    IF @Fill = 1
        UPDATE m SET
            m.Phone         = CASE WHEN NULLIF(m.Phone, N'') IS NULL AND r.Phone IS NOT NULL THEN r.Phone ELSE m.Phone END,
            m.PhoneE164     = CASE WHEN NULLIF(m.Phone, N'') IS NULL AND r.Phone IS NOT NULL THEN r.PhoneE164 ELSE m.PhoneE164 END,
            m.Email         = CASE WHEN NULLIF(m.Email, N'') IS NULL AND r.Email IS NOT NULL THEN r.Email ELSE m.Email END,
            m.PreferredName = CASE WHEN NULLIF(m.PreferredName, N'') IS NULL AND r.PreferredName IS NOT NULL THEN r.PreferredName ELSE m.PreferredName END,
            m.BirthDate     = ISNULL(m.BirthDate, r.BirthDate),
            m.AddressStreet1    = CASE WHEN a.NoAddress = 1 AND r.HasAddress = 1 THEN r.Street1    ELSE m.AddressStreet1 END,
            m.AddressStreet2    = CASE WHEN a.NoAddress = 1 AND r.HasAddress = 1 THEN r.Street2    ELSE m.AddressStreet2 END,
            m.AddressCity       = CASE WHEN a.NoAddress = 1 AND r.HasAddress = 1 THEN r.City       ELSE m.AddressCity END,
            m.AddressState      = CASE WHEN a.NoAddress = 1 AND r.HasAddress = 1 THEN r.State      ELSE m.AddressState END,
            m.AddressPostalCode = CASE WHEN a.NoAddress = 1 AND r.HasAddress = 1 THEN r.PostalCode ELSE m.AddressPostalCode END,
            m.AddressCountry    = CASE WHEN a.NoAddress = 1 AND r.HasAddress = 1 THEN r.Country    ELSE m.AddressCountry END,
            m.ModifiedDate  = SYSDATETIMEOFFSET()
        FROM YSA.Members m
        JOIN @Roster r ON m.ExternalSource = 'ROSTER' AND m.ExternalId = r.ExternalId
        CROSS APPLY (SELECT CASE WHEN COALESCE(m.AddressStreet1, m.AddressStreet2, m.AddressCity, m.AddressState,
                                               m.AddressPostalCode, m.AddressCountry) IS NULL THEN 1 ELSE 0 END AS NoAddress) a
        WHERE (NULLIF(m.Phone, N'') IS NULL AND r.Phone IS NOT NULL)
           OR (NULLIF(m.Email, N'') IS NULL AND r.Email IS NOT NULL)
           OR (NULLIF(m.PreferredName, N'') IS NULL AND r.PreferredName IS NOT NULL)
           OR (m.BirthDate IS NULL AND r.BirthDate IS NOT NULL)
           OR (a.NoAddress = 1 AND r.HasAddress = 1);

    -- New members get a YSME proxy: YSME:P###:<guid> (Database/ProxyID-PrefixRegistry.md).
    -- Their contact fields are only set with -FillContacts (otherwise they are NULL in @Roster).
    INSERT INTO YSA.Members (Proxy, PartKey, ExternalSource, ExternalId, GivenNames, Surnames, Gender, Age,
                             PreferredName, Phone, PhoneE164, Email, BirthDate, AddressStreet1, AddressStreet2,
                             AddressCity, AddressState, AddressPostalCode, AddressCountry)
    SELECT 'YSME:' + k.PartKey + ':' + LOWER(CONVERT(varchar(36), g.Id)), k.PartKey, 'ROSTER', r.ExternalId,
           r.GivenNames, r.Surnames, r.Gender, r.Age, r.PreferredName, r.Phone, r.PhoneE164, r.Email,
           r.BirthDate, r.Street1, r.Street2, r.City, r.State, r.PostalCode, r.Country
    FROM @Roster r
    CROSS APPLY (SELECT NEWID() AS Id) g
    CROSS APPLY (SELECT 'P' + RIGHT('000' + CONVERT(varchar(3), ABS(CHECKSUM(g.Id)) % 1000), 3) AS PartKey) k
    WHERE NOT EXISTS (SELECT 1 FROM YSA.Members m WHERE m.ExternalSource = 'ROSTER' AND m.ExternalId = r.ExternalId);

    -- lcr-members: what LCR has, kept apart from the member's current address (the app compares the two).
    IF @Lcr = 1
        UPDATE m SET
            m.LcrAddressStreet1    = r.Street1,
            m.LcrAddressStreet2    = r.Street2,
            m.LcrAddressCity       = r.City,
            m.LcrAddressState      = r.State,
            m.LcrAddressPostalCode = r.PostalCode,
            m.LcrAddressCountry    = r.Country,
            m.LcrAddressDate       = SYSDATETIMEOFFSET()
        FROM YSA.Members m
        JOIN @Roster r ON m.ExternalSource = 'ROSTER' AND m.ExternalId = r.ExternalId;

    IF OBJECT_ID(N'YSA.SyncChanges', N'U') IS NOT NULL
    BEGIN
        INSERT INTO @Log (Action, TargetProxy, Label, Details)
        SELECT 'added', m.Proxy, LEFT(m.GivenNames + N' ' + m.Surnames, 300),
               LEFT(NULLIF(CONCAT_WS(N'; ', CASE WHEN m.Gender IS NOT NULL THEN N'gender: ' + m.Gender END,
                                          CASE WHEN m.Age IS NOT NULL THEN N'age: ' + CONVERT(nvarchar(3), m.Age) END,
                                          CASE WHEN m.Phone IS NOT NULL THEN N'phone: ' + m.Phone END,
                                          CASE WHEN m.Email IS NOT NULL THEN N'email: ' + m.Email END), N''), 2000)
        FROM YSA.Members m JOIN @New n ON m.ExternalSource = 'ROSTER' AND m.ExternalId = n.ExternalId;

        -- Active members the file does not have: only reported (never deactivated), so the bishopric can review them.
        INSERT INTO @Log (Action, TargetProxy, Label, Details)
        SELECT 'missing', m.Proxy, LEFT(m.GivenNames + N' ' + m.Surnames, 300), N'not in this file; left active'
        FROM YSA.Members m
        WHERE m.ExternalSource = 'ROSTER' AND m.IsActive = 1
          AND NOT EXISTS (SELECT 1 FROM @Roster r WHERE r.ExternalId = m.ExternalId);

        IF NOT EXISTS (SELECT 1 FROM @Log WHERE Action <> 'missing') DELETE FROM @Log;

        IF EXISTS (SELECT 1 FROM @Log)
        BEGIN
            DECLARE @RunGuid uniqueidentifier = NEWID();
            DECLARE @RunPart varchar(6) = 'P' + RIGHT('000' + CONVERT(varchar(3), ABS(CHECKSUM(@RunGuid)) % 1000), 3);
            DECLARE @RunId int;
            INSERT INTO YSA.SyncRuns (Proxy, PartKey, Source, RunBy, Notes)
            VALUES ('YSSR:' + @RunPart + ':' + LOWER(CONVERT(varchar(36), @RunGuid)), @RunPart, @Source, @RunBy, @Notes);
            SET @RunId = SCOPE_IDENTITY();
            INSERT INTO YSA.SyncChanges (SyncRunId, Entity, Action, TargetProxy, Label, Details)
            SELECT @RunId, 'member', Action, TargetProxy, Label, Details FROM @Log;
        END;
    END;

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
    [void]$cmd.Parameters.AddWithValue('@Source', $SyncSource)
    [void]$cmd.Parameters.AddWithValue('@Lcr', [int]($SyncSource -eq 'lcr-members'))
    [void]$cmd.Parameters.AddWithValue('@RunBy', "$env:USERDOMAIN\$env:USERNAME")
    $runNotes = if ($SyncNotes) { $SyncNotes } else { "$(Split-Path -Leaf $full) ($Environment)" }
    [void]$cmd.Parameters.AddWithValue('@Notes', $runNotes.Substring(0, [Math]::Min(1000, $runNotes.Length)))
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
    Write-Host ("  {0} contacts on existing members: {1} (empty phone, email, preferred name, birth date or address filled; nothing overwritten)" -f ($(if ($WhatIf) { 'Would fill' } else { 'Filled' })), $result.ContactsFilled) -ForegroundColor Green
}
if ($result.NotInRoster -gt 0) {
    Write-Host ("  {0} active roster member(s) are not in this file. They were left as they are; deactivate them in the page if they moved away." -f $result.NotInRoster) -ForegroundColor Yellow
}
if ($WhatIf) { Write-Host 'WhatIf: nothing changed.' -ForegroundColor Cyan }
elseif ($result.Inserted -gt 0 -or $result.Updated -gt 0 -or $result.ContactsFilled -gt 0) {
    Write-Host '  Each change is in the sync history: Llamamientos > Sincronizar con LCR > Historial in the app.' -ForegroundColor Cyan
}
exit 0
