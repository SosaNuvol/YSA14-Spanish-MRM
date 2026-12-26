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
    Everything runs in one transaction: either the whole roster loads or nothing changes.

    Each sync that changes the database is recorded in YSA.RosterSyncs and YSA.RosterSyncChanges (in the same
    transaction): who was added, which fields were updated (old and new value), which empty fields were filled, and
    which active members are not in the file. The bishopric sees it in the app's Sincronizaciones tab. -WhatIf records
    nothing. On a database without those tables (migration 20261226_1600_AddYSA_RosterSyncs not deployed yet) the
    sync still runs and only says that the history was not saved.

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
    What the history calls the source of the rows: ROSTER (default) or LCR (Import-LcrReports.ps1 passes it).

.PARAMETER SourceFiles
    The report files' names for the history. Default: this roster file's name.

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

    [ValidateSet('ROSTER', 'LCR')]
    [string]$SyncSource = 'ROSTER',

    [string]$SourceFiles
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

DECLARE @Inserted int, @Updated int, @Unchanged int, @NotInRoster int, @ContactsFilled int = 0, @SyncId int = NULL;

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

    -- The history (YSA.RosterSyncChanges), taken before anything is written: what each member had and gets.
    DECLARE @Changes TABLE (ExternalId nvarchar(100), ChangeType varchar(10), FieldName varchar(30) NULL,
                            OldValue nvarchar(800) NULL, NewValue nvarchar(800) NULL);
    INSERT INTO @Changes (ExternalId, ChangeType, FieldName, OldValue, NewValue)
    SELECT r.ExternalId, 'updated', v.FieldName, v.OldValue, v.NewValue
    FROM @Roster r
    JOIN YSA.Members m ON m.ExternalSource = 'ROSTER' AND m.ExternalId = r.ExternalId
    CROSS APPLY (VALUES ('GivenNames', m.GivenNames, r.GivenNames, CASE WHEN m.GivenNames <> r.GivenNames THEN 1 ELSE 0 END),
                        ('Surnames', m.Surnames, r.Surnames, CASE WHEN m.Surnames <> r.Surnames THEN 1 ELSE 0 END),
                        ('Gender', m.Gender, r.Gender, CASE WHEN ISNULL(m.Gender, N'') <> ISNULL(r.Gender, N'') THEN 1 ELSE 0 END),
                        ('Age', CONVERT(nvarchar(10), m.Age), CONVERT(nvarchar(10), r.Age), CASE WHEN ISNULL(m.Age, 255) <> ISNULL(r.Age, 255) THEN 1 ELSE 0 END)
                ) v (FieldName, OldValue, NewValue, Changed)
    WHERE v.Changed = 1;

    IF @Fill = 1
        INSERT INTO @Changes (ExternalId, ChangeType, FieldName, OldValue, NewValue)
        SELECT r.ExternalId, 'filled', v.FieldName, NULL, v.NewValue
        FROM @Roster r
        JOIN YSA.Members m ON m.ExternalSource = 'ROSTER' AND m.ExternalId = r.ExternalId
        CROSS APPLY (VALUES
            ('Phone', r.Phone, CASE WHEN NULLIF(m.Phone, N'') IS NULL AND r.Phone IS NOT NULL THEN 1 ELSE 0 END),
            ('Email', r.Email, CASE WHEN NULLIF(m.Email, N'') IS NULL AND r.Email IS NOT NULL THEN 1 ELSE 0 END),
            ('PreferredName', r.PreferredName, CASE WHEN NULLIF(m.PreferredName, N'') IS NULL AND r.PreferredName IS NOT NULL THEN 1 ELSE 0 END),
            ('BirthDate', CONVERT(nvarchar(10), r.BirthDate, 23), CASE WHEN m.BirthDate IS NULL AND r.BirthDate IS NOT NULL THEN 1 ELSE 0 END),
            ('Address', STUFF(CONCAT(N', ' + r.Street1, N', ' + r.Street2, N', ' + r.City, N', ' + r.State,
                                     N', ' + r.PostalCode, N', ' + r.Country), 1, 2, N''),
             CASE WHEN r.HasAddress = 1 AND COALESCE(m.AddressStreet1, m.AddressStreet2, m.AddressCity, m.AddressState,
                                                     m.AddressPostalCode, m.AddressCountry) IS NULL THEN 1 ELSE 0 END)
        ) v (FieldName, NewValue, Changed)
        WHERE v.Changed = 1;

    INSERT INTO @Changes (ExternalId, ChangeType)
    SELECT r.ExternalId, 'added' FROM @Roster r
    WHERE NOT EXISTS (SELECT 1 FROM YSA.Members m WHERE m.ExternalSource = 'ROSTER' AND m.ExternalId = r.ExternalId);

    INSERT INTO @Changes (ExternalId, ChangeType)
    SELECT m.ExternalId, 'missing' FROM YSA.Members m
    WHERE m.ExternalSource = 'ROSTER' AND m.IsActive = 1
      AND NOT EXISTS (SELECT 1 FROM @Roster r WHERE r.ExternalId = m.ExternalId);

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

    -- Record the sync (YSRS proxy) and its changes, when the history tables exist.
    IF OBJECT_ID(N'YSA.RosterSyncChanges', N'U') IS NOT NULL
    BEGIN
        DECLARE @SyncGuid uniqueidentifier = NEWID();
        DECLARE @SyncPart varchar(6) = 'P' + RIGHT('000' + CONVERT(varchar(3), ABS(CHECKSUM(@SyncGuid)) % 1000), 3);
        INSERT INTO YSA.RosterSyncs (Proxy, PartKey, Source, Files, RunBy, RowsInFile, Inserted, Updated, ContactsFilled,
                                     Unchanged, NotInFile)
        VALUES ('YSRS:' + @SyncPart + ':' + LOWER(CONVERT(varchar(36), @SyncGuid)), @SyncPart, @Source, @Files, @RunBy,
                (SELECT COUNT(*) FROM @Roster), @Inserted, @Updated, @ContactsFilled, @Unchanged, @NotInRoster);
        SET @SyncId = SCOPE_IDENTITY();
        INSERT INTO YSA.RosterSyncChanges (RosterSyncId, MemberId, ChangeType, FieldName, OldValue, NewValue)
        SELECT @SyncId, m.MemberID, c.ChangeType, c.FieldName, c.OldValue, c.NewValue
        FROM @Changes c
        JOIN YSA.Members m ON m.ExternalSource = 'ROSTER' AND m.ExternalId = c.ExternalId;
    END;

    COMMIT TRANSACTION;
END;

SELECT @Inserted AS Inserted, @Updated AS Updated, @Unchanged AS Unchanged, @NotInRoster AS NotInRoster,
       @ContactsFilled AS ContactsFilled, @SyncId AS SyncId;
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
    $filesLabel = if ($SourceFiles) { $SourceFiles } else { [IO.Path]::GetFileName($full) }
    if ($filesLabel.Length -gt 500) { $filesLabel = $filesLabel.Substring(0, 500) }
    [void]$cmd.Parameters.AddWithValue('@Files', $filesLabel)
    [void]$cmd.Parameters.AddWithValue('@RunBy', "$env:USERDOMAIN\$env:USERNAME")
    $rd = $cmd.ExecuteReader()
    [void]$rd.Read()
    $result = [pscustomobject]@{ Inserted = $rd['Inserted']; Updated = $rd['Updated']; Unchanged = $rd['Unchanged']; NotInRoster = $rd['NotInRoster']; ContactsFilled = $rd['ContactsFilled']; SyncId = $rd['SyncId'] }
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
elseif ($result.SyncId -is [DBNull]) {
    Write-Host '  The changes were not saved to the sync history: YSA.RosterSyncs is missing (deploy 20261226_1600_AddYSA_RosterSyncs).' -ForegroundColor Yellow
}
else { Write-Host ("  Sync history saved (sync {0}); the bishopric sees it in the app's Sincronizaciones tab." -f $result.SyncId) -ForegroundColor Green }
exit 0
