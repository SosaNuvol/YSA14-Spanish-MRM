<#
.SYNOPSIS
    Updates YSA.Members from LCR custom reports saved as CSV (for example the sisters and the brothers reports), on Dev
    or Prod.

.DESCRIPTION
    The CSV files are member data: keep them OUTSIDE this repository (for example in Downloads or D:\CodeBaseYSA14) and
    never commit them. Each file is one LCR custom report table, with a header row and these columns (any order; the
    LCR labels "custom-reports.full.name", "record.individual.email" and so on are understood too):

        preferred name, full name, Gender, address street1, address street2, address city, address state,
        address postal code, address country, birth date ("21 Feb 2007"), individual email, individual phone

    LCR's "Count: N" line at the end of a report is skipped.

    LCR's custom reports have no member id, so each row is matched to a member already in YSA.Members
    (ExternalSource = 'ROSTER', active or not), in this order:
      1. the full name (given names + surnames), accents, case and spaces ignored;
      2. the preferred name, against the member's id (older imports made the id from the preferred name);
      3. the birth date and gender, when exactly one member not yet matched has them (catches a name changed in LCR or
         in the app).
    A row that matches nobody is a new member, with an id made from the full name.

    The rows then go to Import-Roster.ps1 -FillContacts, so its rules apply: names, gender and age are updated; phone,
    email, preferred name, birth date and address are filled only where the member has none (what the bishopric
    entered is never overwritten); members missing from the reports are only reported, never deactivated; everything
    runs in one transaction. With -WhatIf nothing changes.

    Each row's address is also kept as LCR's address (YSA.Members.LcrAddress*), apart from the member's current
    address, so the app can list the members whose current address is not the one LCR has (Miembros > Direcciones vs
    LCR). It needs migration 20261226_1900_AlterYSA_MembersLcrAddress.

    The roster JSON that is loaded (-OutFile) and a match report (lcr-match-report-<date>-<Environment>.csv: how each row was
    matched, with names) are written next to the first CSV, never inside this repository. Check the report's
    "BirthDate" and "New" rows before you run it on Prod. The console shows only counts.

.PARAMETER Path
    One or more CSV files saved from LCR custom reports.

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

.PARAMETER OutFile
    Where to write the roster JSON. Default: membership-roster-lcr-<yyyy-MM-dd>.json next to the first CSV.

.PARAMETER WhatIf
    Match and report what would be inserted, updated and filled, without changing anything.

.EXAMPLE
    .\Import-LcrReports.ps1 -Path $HOME\Downloads\LCR_Sisters_2026-12-26.csv, $HOME\Downloads\LCR_Brothers_2026-12-26.csv -Environment Dev -WhatIf

.EXAMPLE
    .\Import-LcrReports.ps1 -Path .\LCR_Sisters.csv, .\LCR_Brothers.csv -Environment Prod -ServerInstance SOLITMDB001 -CredentialName Prod -WhatIf
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string[]]$Path,

    [Parameter(Mandatory = $true)]
    [ValidateSet('Dev', 'Prod')]
    [string]$Environment,

    [string]$ServerInstance,

    [string]$Database = 'SOS_YSA14SP',

    [ValidatePattern('^[A-Za-z0-9_-]+$')]
    [string]$CredentialName,

    [string]$ConfirmTarget,

    [string]$OutFile,

    [switch]$WhatIf
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

if (-not $ServerInstance) {
    if ($Environment -eq 'Prod') { throw 'Prod needs -ServerInstance.' }
    $ServerInstance = 'DESKTOP-GAHBRKG'
}

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..\..')).Path.TrimEnd('\')
function Assert-OutsideRepo([string]$full, [string]$what) {
    if ($full.StartsWith($repoRoot + '\', [StringComparison]::OrdinalIgnoreCase)) {
        throw "The $what is inside the repository ($repoRoot). Keep it outside the repository; it is member data."
    }
}

# Lowercase, no accents, words joined by '-': "Abreu Sierra, Yanela" -> "abreu-sierra-yanela".
function ConvertTo-Slug([string]$text) {
    if ([string]::IsNullOrWhiteSpace($text)) { return '' }
    $d = $text.Normalize([Text.NormalizationForm]::FormD)
    $sb = New-Object System.Text.StringBuilder
    foreach ($ch in $d.ToCharArray()) {
        if ([Globalization.CharUnicodeInfo]::GetUnicodeCategory($ch) -ne [Globalization.UnicodeCategory]::NonSpacingMark) { [void]$sb.Append($ch) }
    }
    $t = $sb.ToString().ToLowerInvariant() -replace '[^a-z0-9]+', '-'
    return $t.Trim('-')
}

# "Surnames, Given Names" -> given, surnames.
function Split-LcrName([string]$name) {
    $i = $name.IndexOf(',')
    if ($i -lt 0) { return @('', $name.Trim()) }
    return @($name.Substring($i + 1).Trim(), $name.Substring(0, $i).Trim())
}

# A header as LCR labels it ("custom-reports.address.street1", "record.individual.email", "Birth Date") -> "address street1".
function ConvertTo-Column([string]$header) {
    $h = $header.Trim().ToLowerInvariant() -replace '^custom-reports\.', '' -replace '^record\.', '' -replace '\.with\.example$', ''
    return ($h -replace '[._]+', ' ').Trim()
}

function Get-Cell($row, [hashtable]$map, [string]$column) {
    if (-not $map.ContainsKey($column)) { return $null }
    $v = [string]$row.($map[$column])
    if ($null -eq $v) { return $null }
    $v = $v.Trim()
    if ($v -eq '') { return $null }
    return $v
}

# --- The reports ------------------------------------------------------------------------------------------------
$today = (Get-Date).Date
$lcr = New-Object System.Collections.Generic.List[object]
$problems = New-Object System.Collections.Generic.List[string]
$files = @()
foreach ($p in $Path) {
    $full = (Resolve-Path -LiteralPath $p).Path
    Assert-OutsideRepo $full 'report file'
    $files += $full
    $csv = @(Import-Csv -LiteralPath $full -Encoding UTF8)
    if ($csv.Count -eq 0) { throw "The report $([IO.Path]::GetFileName($full)) has no rows." }
    $map = @{}
    foreach ($h in $csv[0].PSObject.Properties.Name) { $map[(ConvertTo-Column $h)] = $h }
    foreach ($need in @('full name', 'preferred name')) {
        if (-not $map.ContainsKey($need)) { throw "The report $([IO.Path]::GetFileName($full)) has no '$need' column." }
    }
    $n = 0
    foreach ($r in $csv) {
        $n++
        $fullName = Get-Cell $r $map 'full name'
        $prefName = Get-Cell $r $map 'preferred name'
        if (-not $fullName -and $prefName -and $prefName -match '^Count:') { continue }
        if (-not $fullName) { if ($prefName -or (Get-Cell $r $map 'individual email')) { $problems.Add("$([IO.Path]::GetFileName($full)) row ${n}: no full name") }; continue }
        $fg, $fs = Split-LcrName $fullName
        if (-not $prefName) { $prefName = $fullName }
        $pg, $ps = Split-LcrName $prefName
        $birth = Get-Cell $r $map 'birth date'
        $birthDate = $null; $age = $null
        if ($birth) {
            $d = [datetime]::MinValue
            if ([datetime]::TryParseExact($birth, [string[]]@('d MMM yyyy', 'yyyy-MM-dd'), [Globalization.CultureInfo]::InvariantCulture, [Globalization.DateTimeStyles]::None, [ref]$d)) {
                $birthDate = $d.ToString('yyyy-MM-dd')
                $age = $today.Year - $d.Year
                if ($today -lt $d.AddYears($age)) { $age-- }
            } else { $problems.Add("$([IO.Path]::GetFileName($full)) row ${n}: birth date '$birth' is not like 21 Feb 2007") }
        }
        $address = [ordered]@{
            street1 = Get-Cell $r $map 'address street1'; street2 = Get-Cell $r $map 'address street2'
            city = Get-Cell $r $map 'address city'; state = Get-Cell $r $map 'address state'
            postalCode = Get-Cell $r $map 'address postal code'; country = Get-Cell $r $map 'address country'
        }
        $hasAddress = @($address.Values | Where-Object { $_ }).Count -gt 0
        $lcr.Add([pscustomobject]@{
            File = [IO.Path]::GetFileName($full); Given = $fg; Surname = $fs
            PrefGiven = $pg; PrefSurname = $ps
            Gender = Get-Cell $r $map 'gender'; Age = $age; BirthDate = $birthDate
            Phone = Get-Cell $r $map 'individual phone'; Email = Get-Cell $r $map 'individual email'
            Address = $(if ($hasAddress) { $address } else { $null })
            NameKey = ConvertTo-Slug "$fg $fs"; PrefKey = ConvertTo-Slug "$pg $ps"
            Id = $null; MatchedBy = $null; MemberName = $null
        })
    }
}
if ($problems.Count -gt 0) {
    Write-Host "The reports have $($problems.Count) problem(s); nothing was loaded:" -ForegroundColor Red
    $problems | Select-Object -First 50 | ForEach-Object { Write-Host "  - $_" -ForegroundColor Red }
    exit 1
}
if ($lcr.Count -eq 0) { throw 'The reports have no member rows.' }

# --- The members already in the database ------------------------------------------------------------------------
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

$members = New-Object System.Collections.Generic.List[object]
$cn = New-Object System.Data.SqlClient.SqlConnection $builder.ConnectionString
$cn.Open()
try {
    $cmd = $cn.CreateCommand()
    $cmd.CommandText = @'
SELECT ExternalId, GivenNames, Surnames, Gender, CONVERT(char(10), BirthDate, 23) AS BirthDate, IsActive
FROM YSA.Members WHERE ExternalSource = 'ROSTER' AND ExternalId IS NOT NULL;
'@
    $rd = $cmd.ExecuteReader()
    while ($rd.Read()) {
        $members.Add([pscustomobject]@{
            ExternalId = [string]$rd['ExternalId']; Name = "$($rd['GivenNames']) $($rd['Surnames'])"
            NameKey = ConvertTo-Slug "$($rd['GivenNames']) $($rd['Surnames'])"
            Gender = $(if ($rd['Gender'] -is [DBNull]) { $null } else { [string]$rd['Gender'] })
            BirthDate = $(if ($rd['BirthDate'] -is [DBNull]) { $null } else { [string]$rd['BirthDate'] })
            Taken = $false
        })
    }
    $rd.Close()
}
finally {
    $cn.Close()
}

# --- Matching ---------------------------------------------------------------------------------------------------
$byName = @{}; $byId = @{}
foreach ($m in $members) {
    if ($byName.ContainsKey($m.NameKey)) { $byName[$m.NameKey] = $null } else { $byName[$m.NameKey] = $m }  # $null: two members share it
    $byId[$m.ExternalId] = $m
}
function Use-Member($row, $m, [string]$how) {
    $row.Id = $m.ExternalId; $row.MatchedBy = $how; $row.MemberName = $m.Name; $m.Taken = $true
}
# Pass 1 and 2: names.
foreach ($row in $lcr) {
    $m = $null
    if ($byName.ContainsKey($row.NameKey) -and $byName[$row.NameKey] -and -not $byName[$row.NameKey].Taken) { Use-Member $row $byName[$row.NameKey] 'FullName'; continue }
    foreach ($key in @($row.PrefKey, $row.NameKey)) {
        if ($byId.ContainsKey($key) -and -not $byId[$key].Taken) { $m = $byId[$key]; break }
    }
    if ($m) { Use-Member $row $m 'Id' }
}
# Pass 3: birth date and gender, only when exactly one member not yet matched has them.
foreach ($row in @($lcr | Where-Object { -not $_.Id -and $_.BirthDate })) {
    $c = @($members | Where-Object { -not $_.Taken -and $_.BirthDate -eq $row.BirthDate -and $_.Gender -eq $row.Gender })
    $others = @($lcr | Where-Object { -not $_.Id -and $_.BirthDate -eq $row.BirthDate -and $_.Gender -eq $row.Gender })
    if ($c.Count -eq 1 -and $others.Count -eq 1) { Use-Member $row $c[0] 'BirthDate' }
}
# New members: an id from the full name, made unique.
$used = @{}
foreach ($m in $members) { $used[$m.ExternalId] = $true }
foreach ($row in $lcr) { if ($row.Id) { $used[$row.Id] = $true } }
foreach ($row in @($lcr | Where-Object { -not $_.Id })) {
    $id = $row.NameKey; $k = 2
    while ($used.ContainsKey($id)) { $id = "$($row.NameKey)-$k"; $k++ }
    $used[$id] = $true
    $row.Id = $id; $row.MatchedBy = 'New'
}

# --- The roster JSON and the match report, next to the first report ---------------------------------------------
$folder = Split-Path -Parent $files[0]
$stamp = $today.ToString('yyyy-MM-dd')
if (-not $OutFile) { $OutFile = Join-Path $folder "membership-roster-lcr-$stamp.json" }
$outFull = [IO.Path]::GetFullPath($OutFile)
Assert-OutsideRepo $outFull 'roster file (-OutFile)'
$reportFull = Join-Path (Split-Path -Parent $outFull) "lcr-match-report-$stamp-$Environment.csv"

$roster = foreach ($row in $lcr) {
    [ordered]@{
        id = $row.Id; given = $row.Given; surname = $row.Surname; gender = $row.Gender; age = $row.Age
        pref = $(if ($row.PrefGiven -and $row.PrefGiven -ne $row.Given) { $row.PrefGiven } else { $null })
        phone = $row.Phone; email = $row.Email; birthDate = $row.BirthDate; address = $row.Address
    }
}
$json = @($roster) | ConvertTo-Json -Depth 4
if (@($roster).Count -eq 1) { $json = "[$json]" }
[IO.File]::WriteAllText($outFull, $json, (New-Object System.Text.UTF8Encoding $false))
$lcr | Select-Object File, @{n = 'LcrName'; e = { "$($_.Given) $($_.Surname)" } }, MatchedBy, MemberName, Id |
    Export-Csv -LiteralPath $reportFull -NoTypeInformation -Encoding UTF8

$count = { param($how) @($lcr | Where-Object { $_.MatchedBy -eq $how }).Count }
Write-Host ''
Write-Host "=== LCR reports: $($lcr.Count) rows from $($files.Count) file(s) ===" -ForegroundColor Cyan
Write-Host ("  Matched by full name: {0}" -f (& $count 'FullName'))
Write-Host ("  Matched by id (preferred name): {0}" -f (& $count 'Id'))
Write-Host ("  Matched by birth date and gender: {0} (check them in the match report)" -f (& $count 'BirthDate')) -ForegroundColor $(if ((& $count 'BirthDate') -gt 0) { 'Yellow' } else { 'Gray' })
Write-Host ("  New members: {0} (check them in the match report)" -f (& $count 'New')) -ForegroundColor $(if ((& $count 'New') -gt 0) { 'Yellow' } else { 'Gray' })
Write-Host "  Match report: $reportFull"

# --- Load it ----------------------------------------------------------------------------------------------------
$import = @{ Path = $outFull; Environment = $Environment; ServerInstance = $ServerInstance; Database = $Database; FillContacts = $true }
if ($CredentialName) { $import.CredentialName = $CredentialName }
if ($ConfirmTarget) { $import.ConfirmTarget = $ConfirmTarget }
if ($WhatIf) { $import.WhatIf = $true }
# The sync history (Llamamientos > Sincronizar con LCR > Historial): this run is named lcr-members, with the files' names.
$import.SyncSource = 'lcr-members'
$import.SyncNotes = "LCR reports: $((@($files) | ForEach-Object { Split-Path -Leaf "$_" }) -join ', ') ($Environment)"
& (Join-Path $PSScriptRoot 'Import-Roster.ps1') @import
exit $LASTEXITCODE
