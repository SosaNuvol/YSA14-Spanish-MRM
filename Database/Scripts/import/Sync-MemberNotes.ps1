<#
.SYNOPSIS
    Syncs the bishop's Markdown notes (one file per member per interview day) into the app, one way, on Dev or Prod.
    Safe to run again and again.

.DESCRIPTION
    The notes are member data: they live OUTSIDE this repository, in a folder laid out like this:

        <NotesRoot>\YYYYMM\YYYYMMDD\<Member's full name>.md      (a month folder may start with _, e.g. _202612;
                                                                 files in a subfolder of a day count for that day)

    A file looks like this (headings in English or Spanish):

        # Member's full name
        ## Notes / Notas            -> the bishop's private notes
        ## Goals / Metas            -> also added to the member's Goals
        ## Follow Up / Seguimiento  -> also added to the member's Follow up (the bishop and the counselors)
        ## Confessions / ...        -> the bishop's private notes

    What each file becomes in YSA.MemberNotes:
      - one dated note (Kind 'note') on the member's timeline, dated by its day folder: the whole file without its
        first # heading (the name). Only the bishop (CanReadNotes) sees it, confessions included;
      - every list item under a Goals/Metas heading (or a "Goals:" line) is added to the member's Goals (Kind 'goals',
        one per member) unless the Goals already have it. Items that start with AR (your own action items), text that
        is not a list item and ``` blocks stay only in the dated note. Anything private under Goals is shared, so keep
        it in another section. Goals are never removed or reworded by the sync. The member reads their
        Goals when they sign in, and so do the counselors.
      - every line under a Follow Up / Seguimiento heading is added to the member's Follow up (Kind 'followup', one
        per member) unless it already has it: what the bishopric still has to do with the member, so the counselors
        can take the follow-up appointments. The bishop and the counselors see it; secretaries and the member never.
        Keep confessions and other details only the bishop should see out of it.
      - -BackfillProfile (one time) also reads that section from files that are already synced and unchanged.
      - every line under a Personal Information / Personal Info / Contact Info / Informacion personal heading is added
        to the member's Informacion personal (Kind 'profile', one per member, only the bishop) unless it already has it.

    The dated note remembers its file (SourceFile, relative to NotesRoot), the file's hash (SourceHash) and the hash
    of what the sync wrote (SyncedBodyHash), so a later run:
      - adds the notes of new files;
      - updates a note whose file changed, but only while nobody edited that note in the app since the last sync;
        if both changed, the note is left as it is and reported as a conflict;
      - adds a file's goals only when the file is new or changed, so a goal you take out in the app only comes back
        if you edit that file again;
      - leaves unchanged notes alone, and only reports a note whose file is gone (never deletes it);
      - never reads or changes notes written in the app (SourceFile is NULL for them).
    Nothing in the app is written back to the files.

    Which member a file belongs to comes from its file name, matched against the active members in YSA.Members
    (accents, case and extra spaces ignored), in this order:
      1. the alias file (see -AliasFile): a name and the member's proxy (YSME:...), or SKIP for a file that is not
         about one member (bishopric meeting, ward council, interview lists...);
      2. the full name: given names + surnames, or preferred name + surnames;
      3. the first given name or preferred name + the first surname;
      4. every word of the file name is in one member's names, and only one member's.
    A name that fits more than one member, or none, is not synced; it is listed in the report with the candidates, so
    you can add it to the alias file and run again.

    Everything is written in one transaction. The console shows only counts. The per-file report (-ReportPath) has
    names, so it is written next to the notes, never inside this repository.

.PARAMETER NotesRoot
    The notes folder. Default D:\CodeBaseYSA14. Refused if it is inside this repository.

.PARAMETER AliasFile
    CSV with columns Name,Member. Name is either a name as written in file names (without .md: every file with that
    name) or one file's path relative to NotesRoot (ending in .md: only that file). Member is the member's proxy
    (YSME:..., from the report or the app) or SKIP. Default <NotesRoot>\_mapping\member-aliases.csv. Optional.

.PARAMETER ReportPath
    Where to write the per-file report (CSV). Default <NotesRoot>\_mapping\sync-report-<Environment>.csv.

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
    Match the files and report what would be added, updated and skipped, without changing anything.

.EXAMPLE
    .\Sync-MemberNotes.ps1 -Environment Dev -WhatIf
    .\Sync-MemberNotes.ps1 -Environment Dev

.EXAMPLE
    .\Sync-MemberNotes.ps1 -Environment Prod -ServerInstance SOLITMDB001 -CredentialName Prod -WhatIf

.NOTES
    Needs 20261223_0300_AddYSA_MemberNotesSource (YSA.MemberNotes.SourceFile, SourceHash, SyncedBodyHash).
#>
[CmdletBinding()]
param(
    [string]$NotesRoot = 'D:\CodeBaseYSA14',

    [string]$AliasFile,

    [string]$ReportPath,

    [Parameter(Mandatory = $true)]
    [ValidateSet('Dev', 'Prod')]
    [string]$Environment,

    [string]$ServerInstance,

    [string]$Database = 'SOS_YSA14SP',

    [ValidatePattern('^[A-Za-z0-9_-]+$')]
    [string]$CredentialName,

    [string]$ConfirmTarget,

    # One time: also read Personal Information from files already synced and unchanged (adds only).
    [switch]$BackfillProfile,
    [switch]$WhatIf
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

if (-not $ServerInstance) {
    if ($Environment -eq 'Prod') { throw 'Prod needs -ServerInstance.' }
    $ServerInstance = 'DESKTOP-GAHBRKG'
}

$BodyMax = 20000   # MemberNotesFacade.BodyMax: the app refuses to save a longer note.
# A goals heading (## Goals, ## Metas, ## Mets, ## Tareas, ## Long Term Goals...), never one that starts with AR (the
# bishop's own action items), and a line that is only "Goals:" / "Metas:" (bold or not, even as a list item "* Goals:")
# outside a heading.
$GoalWords = '(?:metas?|mets|goals?|objetivos?|tareas?|(?:long|short)[\s-]*term\s+goals?)'
$GoalHeading = '^\s*#{1,6}\s*(?:\*\*|__)?\s*' + $GoalWords + '\b'
$GoalLabel = '^\s*(?:(?:[-*+\u2022]|\d+[.)])\s+)?(?:\*\*|__)?\s*' + $GoalWords + '\s*:?\s*(?:\*\*|__)?\s*:?\s*$'
$FollowUpHeading = '^\s*#{1,6}\s*(?:\*\*|__)?\s*(?:follow[\s-]*ups?|seguimientos?)\b'
$ProfileHeading = '^\s*#{1,6}\s*(?:\*\*|__)?\s*(?:personal\s+info(?:rmation)?|contact\s+info(?:rmation)?|informaci[o\u00f3]n\s+personal|datos\s+personales)\b'
$ListItem = '^\s*(?:[-*+\u2022]|\d+[.)])\s+\S'
$ActionItem = '^\s*(?:[-*+\u2022]|\d+[.)])\s+(?:\[[ xX]\]\s+)?(?:\*\*|__)?AR\b'

# --- Helpers ----------------------------------------------------------------------------------------------------
function Test-Inside([string]$path, [string]$folder) {
    return $path.Equals($folder, [StringComparison]::OrdinalIgnoreCase) -or
           $path.StartsWith($folder + '\', [StringComparison]::OrdinalIgnoreCase)
}

# Lower case, no accents, only letters and digits separated by single spaces.
function ConvertTo-NameKey([string]$text) {
    if ([string]::IsNullOrWhiteSpace($text)) { return '' }
    $d = $text.Normalize([Text.NormalizationForm]::FormD)
    $sb = New-Object Text.StringBuilder
    foreach ($c in $d.ToCharArray()) {
        if ([Globalization.CharUnicodeInfo]::GetUnicodeCategory($c) -eq [Globalization.UnicodeCategory]::NonSpacingMark) { continue }
        if ([char]::IsLetterOrDigit($c)) { [void]$sb.Append([char]::ToLowerInvariant($c)) } else { [void]$sb.Append(' ') }
    }
    return (($sb.ToString() -split '\s+') | Where-Object { $_ }) -join ' '
}

# A name as written in a file name, with joined words split where a capital follows a small letter:
# "IsaacAntonioCabeza" -> "Isaac Antonio Cabeza". Only names with no space at all; the others stay as they are.
function ConvertTo-FileNameKey([string]$name) {
    if ($name.Trim() -match '\s') { return ConvertTo-NameKey $name }   # McDonald in "Ana McDonald" stays whole
    return ConvertTo-NameKey ([regex]::Replace($name, '(?<=\p{Ll})(?=\p{Lu})', ' '))
}

# SHA2_256 of the text as SQL Server's HASHBYTES('SHA2_256', <nvarchar>) computes it (UTF-16 little endian).
$sha = [Security.Cryptography.SHA256]::Create()
function Get-TextHash([string]$text) { return , $sha.ComputeHash([Text.Encoding]::Unicode.GetBytes($text)) }
function Test-SameBytes([byte[]]$a, [byte[]]$b) {
    if ($null -eq $a -or $null -eq $b) { return $false }
    return [Convert]::ToBase64String($a) -eq [Convert]::ToBase64String($b)
}

# The note's body: the file without its first # heading (the member's name).
function Get-NoteBody([string]$text) {
    $lines = [Collections.Generic.List[string]]($text -split "`n")
    for ($i = 0; $i -lt $lines.Count; $i++) {
        if ($lines[$i].Trim() -eq '') { continue }
        if ($lines[$i] -match '^\s*#\s+\S') { $lines.RemoveAt($i) }
        break
    }
    return ($lines -join "`n").Trim()
}

# The goal lines: the list items (- , * , 1. ...) under a goals heading, until the next heading of the same or higher
# level, or under a "Goals:" line, until the next heading or the first line after the list that is not an item.
# Lines that are not list items (a poem, a paragraph), list items that start with AR (the bishop's own action items)
# and anything inside a ``` block are left out: only the dated note keeps them.
function Get-GoalLines([string]$text) {
    $goals = New-Object System.Collections.Generic.List[string]
    $level = 0          # > 0: inside a goals heading of that level; -1: under a "Goals:" line
    $items = 0
    $fence = $false
    foreach ($line in $text -split "`n") {
        if ($line -match '^\s*(```|~~~)') { $fence = -not $fence; continue }
        if ($fence) { continue }
        if ($line -match '^\s*(#{1,6})\s') {
            $l = $Matches[1].Length
            if ($level -eq -1 -or ($level -gt 0 -and $l -le $level)) { $level = 0 }
            if ($line -match $GoalHeading) { $level = $l; $items = 0 }
            continue
        }
        if ($line -match $GoalLabel) { $level = -1; $items = 0; continue }
        if ($level -eq 0 -or $line.Trim() -eq '') { continue }
        if ($line -match $ListItem) {
            $items++
            if ($line -cnotmatch $ActionItem) { $goals.Add($line.TrimEnd()) }
        }
        elseif ($level -eq -1 -and $items -gt 0) { $level = 0 }
    }
    return , $goals
}

# The follow-up lines: every non-empty line under a Follow Up / Seguimiento heading, until the next heading of the
# same or higher level (``` blocks left out).
function Get-FollowUpLines([string]$text, [string]$heading = $FollowUpHeading) {
    $lines = New-Object System.Collections.Generic.List[string]
    $level = 0
    $fence = $false
    foreach ($line in $text -split "`n") {
        if ($line -match '^\s*(```|~~~)') { $fence = -not $fence; continue }
        if ($fence) { continue }
        if ($line -match '^\s*(#{1,6})\s') {
            $l = $Matches[1].Length
            if ($level -gt 0 -and $l -le $level) { $level = 0 }
            if ($line -match $heading) { $level = $l }
            continue
        }
        if ($level -gt 0 -and $line.Trim() -ne '') { $lines.Add($line.TrimEnd()) }
    }
    return , $lines
}

# A goal line as the app compares them: no list mark, no bold, no final ; or ., accents and case ignored.
function ConvertTo-GoalKey([string]$line) {
    $l = $line -replace '^\s*(?:[-*+\u2022]|\d+[.)])\s+(?:\[[ xX]\]\s+)?', ''
    $l = $l.Replace('**', '').Replace('__', '').Trim().TrimEnd(';', '.').Trim()
    return ConvertTo-NameKey $l
}

function New-NoteProxy {
    $g = [guid]::NewGuid()
    $part = 'P{0:D3}' -f ([math]::Abs([long][BitConverter]::ToInt32($g.ToByteArray(), 0)) % 1000)
    return @{ Proxy = "YSMN:${part}:$g"; PartKey = $part }
}

function NormalizeEmail([string]$email) {
    if ([string]::IsNullOrWhiteSpace($email) -or -not $email.Contains('@')) { return $null }
    return $email.Trim().ToLowerInvariant()
}

# --- The notes folder -------------------------------------------------------------------------------------------
$root = (Resolve-Path -LiteralPath $NotesRoot).Path.TrimEnd('\')
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..\..')).Path.TrimEnd('\')
if (Test-Inside $root $repoRoot) { throw "The notes folder is inside this repository ($repoRoot). The notes are member data." }
if (-not $AliasFile) { $AliasFile = Join-Path $root '_mapping\member-aliases.csv' }
if (-not $ReportPath) { $ReportPath = Join-Path $root "_mapping\sync-report-$Environment.csv" }
$reportFull = [IO.Path]::GetFullPath($ReportPath)
if (Test-Inside $reportFull $repoRoot) { throw 'The report has member names: write it outside this repository.' }

$files = New-Object System.Collections.Generic.List[object]
foreach ($month in Get-ChildItem -LiteralPath $root -Directory | Where-Object { $_.Name -match '^_?\d{6}$' }) {
    $yyyymm = $month.Name.TrimStart('_')
    foreach ($day in Get-ChildItem -LiteralPath $month.FullName -Directory | Where-Object { $_.Name -match '^\d{8}$' }) {
        $date = [datetime]::MinValue
        if (-not $day.Name.StartsWith($yyyymm) -or
            -not [datetime]::TryParseExact($day.Name, 'yyyyMMdd', [Globalization.CultureInfo]::InvariantCulture, 'None', [ref]$date)) {
            Write-Host "  Skipped folder $($month.Name)\$($day.Name): not a date in that month." -ForegroundColor Yellow
            continue
        }
        foreach ($f in Get-ChildItem -LiteralPath $day.FullName -File -Filter '*.md' -Recurse) {   # subfolders of a day too
            $text = [IO.File]::ReadAllText($f.FullName, [Text.Encoding]::UTF8).Replace("`r`n", "`n").Trim()
            $files.Add([pscustomobject]@{ File = $f.FullName.Substring($root.Length + 1); Name = $f.BaseName;
                                         Key = (ConvertTo-FileNameKey $f.BaseName); Date = $date; Text = $text })
        }
    }
}
if ($files.Count -eq 0) { throw "No notes found under $root (YYYYMM\YYYYMMDD\*.md)." }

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
Write-Host "=== Notes sync: $Environment ($ServerInstance / $Database), $($files.Count) files from $root ===" -ForegroundColor Cyan

$cn = New-Object System.Data.SqlClient.SqlConnection $builder.ConnectionString
$cn.Open()
function Read-Rows([string]$query) {
    $c = $cn.CreateCommand(); $c.CommandText = $query; $c.CommandTimeout = 120
    $t = New-Object System.Data.DataTable
    $t.Load($c.ExecuteReader())
    return , $t
}
try {
    $check = Read-Rows "SELECT CASE WHEN COL_LENGTH(N'YSA.MemberNotes', N'SyncedBodyHash') IS NULL THEN 0 ELSE 1 END AS Ok;"
    if ([int]$check.Rows[0].Ok -ne 1) {
        throw 'YSA.MemberNotes has no SourceFile/SourceHash/SyncedBodyHash yet. Run ..\deploy\Deploy_20261223_0300_YSA_MemberNotesSource.ps1 first.'
    }

    # --- Members and matching -----------------------------------------------------------------------------------
    $members = New-Object System.Collections.Generic.List[object]
    foreach ($r in (Read-Rows 'SELECT MemberID, Proxy, GivenNames, Surnames, PreferredName, Email FROM YSA.Members WHERE IsActive = 1 AND IsDeleted = 0;').Rows) {
        $members.Add([pscustomobject]@{ Id = [int]$r.MemberID; Proxy = [string]$r.Proxy; Given = [string]$r.GivenNames; Surnames = [string]$r.Surnames;
                                        Pref = if ($r.PreferredName -is [DBNull]) { '' } else { [string]$r.PreferredName };
                                        Email = if ($r.Email -is [DBNull]) { $null } else { NormalizeEmail ([string]$r.Email) } })
    }
    $byProxy = @{}; $byId = @{}
    foreach ($m in $members) { $byProxy[$m.Proxy] = $m; $byId[$m.Id] = $m }

    $full = @{}; $short = @{}
    function Add-Key($table, [string]$key, $m) {
        if (-not $key) { return }
        if (-not $table.ContainsKey($key)) { $table[$key] = New-Object System.Collections.Generic.List[object] }
        if (-not ($table[$key] | Where-Object { $_.Id -eq $m.Id })) { $table[$key].Add($m) }
    }
    foreach ($m in $members) {
        $g = ConvertTo-NameKey $m.Given; $s = ConvertTo-NameKey $m.Surnames; $p = ConvertTo-NameKey $m.Pref
        $m | Add-Member -NotePropertyName Words -NotePropertyValue (@("$g $s $p" -split ' ' | Where-Object { $_ }))
        Add-Key $full "$g $s" $m
        if ($p) { Add-Key $full "$p $s" $m }
        $s1 = ($s -split ' ')[0]
        Add-Key $short "$(($g -split ' ')[0]) $s1" $m
        if ($p) { Add-Key $short "$p $s1" $m }
    }

    # Aliases by name (every file with that name) and by file (a Name ending in .md: that one file, e.g.
    # 202610\20261025\Name.md, for a file named for one person but about another).
    $aliases = @{}; $fileAliases = @{}
    if (Test-Path -LiteralPath $AliasFile) {
        foreach ($a in Import-Csv -LiteralPath $AliasFile -Encoding UTF8) {
            $name = ([string]$a.Name).Trim()
            $v = ([string]$a.Member).Trim()
            $target = if ($v -ieq 'SKIP') { 'SKIP' } elseif ($byProxy.ContainsKey($v)) { $byProxy[$v] } else { $null }
            if ($null -eq $target) { Write-Host "  An alias points to a member that is not active ($v); ignored." -ForegroundColor Yellow; continue }
            if ($name -match '\.md$') { $fileAliases[$name.Replace('/', '\').ToLowerInvariant()] = $target; continue }
            $k = ConvertTo-FileNameKey $name
            if ($k) { $aliases[$k] = $target }
        }
    }

    $report = New-Object System.Collections.Generic.List[object]
    foreach ($f in $files) {
        $match = $null; $how = ''; $candidates = @()
        $fk = $f.File.ToLowerInvariant()
        $alias = if ($fileAliases.ContainsKey($fk)) { $fileAliases[$fk] } elseif ($aliases.ContainsKey($f.Key)) { $aliases[$f.Key] } else { $null }
        if ($null -ne $alias) {
            if ($alias -eq 'SKIP') { $how = 'skip' } else { $match = $alias; $how = 'alias' }
        }
        if (-not $how) {
            foreach ($step in @(@($full, 'full name'), @($short, 'first name + first surname'))) {
                if ($step[0].ContainsKey($f.Key)) {
                    # .ToArray(), not @(): Windows PowerShell 5.1 fails on @() around a List[object] here.
                    $c = $step[0][$f.Key].ToArray()
                    if ($c.Count -eq 1) { $match = $c[0]; $how = $step[1] } else { $candidates = $c; $how = 'ambiguous' }
                    break
                }
            }
        }
        if (-not $how) {
            $words = @($f.Key -split ' ' | Where-Object { $_ })
            if ($words.Count -ge 2) {
                $c = @($members | Where-Object { $mw = $_.Words; -not ($words | Where-Object { $mw -notcontains $_ }) })
                if ($c.Count -eq 1) { $match = $c[0]; $how = 'all words' }
                elseif ($c.Count -gt 1) { $candidates = $c; $how = 'ambiguous' }
            }
            if (-not $how) { $how = 'no match' }
        }
        $f | Add-Member -NotePropertyName Member -NotePropertyValue $match
        $report.Add([pscustomobject]@{ File = $f.File; Date = $f.Date.ToString('yyyy-MM-dd'); Name = $f.Name; Match = $how;
                                       Member = if ($match) { "$($match.Given) $($match.Surnames)" } else { '' };
                                       MemberProxy = if ($match) { $match.Proxy } else { '' };
                                       Candidates = ($candidates | ForEach-Object { "$($_.Given) $($_.Surnames) ($($_.Proxy))" }) -join '; ';
                                       Result = ''; Goals = ''; FollowUp = ''; Profile = '' })
    }
    $reportByFile = @{}
    foreach ($r in $report) { $reportByFile[$r.File] = $r }

    # --- Compare with what the app has ----------------------------------------------------------------------------
    $synced = @{}
    foreach ($r in (Read-Rows @'
SELECT SourceFile, MemberId, NoteDate, SourceHash, SyncedBodyHash,
       CASE WHEN Body IS NULL THEN NULL ELSE HASHBYTES('SHA2_256', Body) END AS BodyHash
FROM YSA.MemberNotes WHERE SourceFile IS NOT NULL AND IsActive = 1;
'@).Rows) {
        $synced[[string]$r.SourceFile] = [pscustomobject]@{ MemberId = [int]$r.MemberId; NoteDate = [datetime]$r.NoteDate;
            SourceHash = if ($r.SourceHash -is [DBNull]) { $null } else { [byte[]]$r.SourceHash };
            SyncedBodyHash = if ($r.SyncedBodyHash -is [DBNull]) { $null } else { [byte[]]$r.SyncedBodyHash };
            BodyHash = if ($r.BodyHash -is [DBNull]) { $null } else { [byte[]]$r.BodyHash } }
    }
    # The one-per-member rows the sync adds lines to: goals, and follow ups once their migration is applied.
    $check = Read-Rows "SELECT CASE WHEN EXISTS (SELECT 1 FROM sys.indexes WHERE [object_id] = OBJECT_ID(N'YSA.MemberNotes') AND [name] = N'UX_MemberNotes_FollowUp') THEN 1 ELSE 0 END AS Ok;"
    $hasFollowUps = [int]$check.Rows[0].Ok -eq 1
    $now = @{ goals = @{}; followup = @{}; profile = @{} }
    foreach ($r in (Read-Rows "SELECT Kind, MemberId, Proxy, Body FROM YSA.MemberNotes WHERE Kind IN ('goals', 'followup', 'profile') AND IsActive = 1;").Rows) {
        $now[[string]$r.Kind][[int]$r.MemberId] = [pscustomobject]@{ Proxy = [string]$r.Proxy; Body = if ($r.Body -is [DBNull]) { '' } else { [string]$r.Body } }
    }

    $notes = New-Object System.Collections.Generic.List[object]       # writes to the dated notes
    $newLines = @{ goals = @{}; followup = @{}; profile = @{} }                       # kind -> memberId -> lines to add, in date order
    $followUpSkipped = 0
    $tooLong = 0
    foreach ($f in ($files | Where-Object { $_.Member } | Sort-Object Date, File)) {
        $body = Get-NoteBody $f.Text
        if ($body.Length -gt $BodyMax) { $reportByFile[$f.File].Result = 'too long (not synced)'; $tooLong++; continue }
        $fileHash = Get-TextHash $f.Text
        $bodyHash = Get-TextHash $body
        $row = $synced[$f.File]
        $result =
            if ($null -eq $row) { 'added' }
            elseif (Test-SameBytes $row.SourceHash $fileHash) {
                if ($row.MemberId -eq $f.Member.Id -and $row.NoteDate -eq $f.Date) { 'unchanged' } else { 'moved' }
            }
            elseif (Test-SameBytes $row.BodyHash $row.SyncedBodyHash) { 'updated' }
            else { 'conflict' }
        $reportByFile[$f.File].Result = $result
        if ($result -ne 'unchanged') {
            $px = New-NoteProxy
            $notes.Add([ordered]@{ op = $result; file = $f.File; memberId = $f.Member.Id; noteDate = $f.Date.ToString('yyyy-MM-dd');
                                   body = $body; sourceHash = [Convert]::ToBase64String($fileHash);
                                   bodyHash = [Convert]::ToBase64String($bodyHash); proxy = $px.Proxy; partKey = $px.PartKey })
        }
        # @(...): an if expression unrolls a one-item array to a string and an empty one to $null.
        $kinds = @(if ($result -in @('added', 'updated', 'conflict')) { 'goals', 'followup', 'profile' }
                   elseif ($BackfillProfile) { 'profile' })
        if ($kinds.Count -gt 0) {
            foreach ($kind in $kinds) {
                $lines = switch ($kind) { 'goals' { Get-GoalLines $f.Text } 'followup' { Get-FollowUpLines $f.Text } default { Get-FollowUpLines $f.Text $ProfileHeading } }
                if ($lines.Count -eq 0) { continue }
                if ($kind -eq 'followup' -and -not $hasFollowUps) { $followUpSkipped += $lines.Count; continue }
                $byMember = $newLines[$kind]
                if (-not $byMember.ContainsKey($f.Member.Id)) { $byMember[$f.Member.Id] = New-Object System.Collections.Generic.List[object] }
                foreach ($l in $lines) { $byMember[$f.Member.Id].Add([pscustomobject]@{ Line = $l; File = $f.File }) }
            }
        }
    }

    # The member's Goals and Follow up: what they have, plus each new line they do not have yet.
    $goalWrites = New-Object System.Collections.Generic.List[object]
    $added = @{ goals = 0; followup = 0; profile = 0 }
    $memberCount = @{ goals = 0; followup = 0; profile = 0 }
    foreach ($kind in @('goals', 'followup', 'profile')) {
        $col = switch ($kind) { 'goals' { 'Goals' } 'followup' { 'FollowUp' } default { 'Profile' } }
        foreach ($mid in $newLines[$kind].Keys) {
            $cur = $now[$kind][$mid]
            $body = if ($cur) { $cur.Body.Replace("`r`n", "`n").TrimEnd() } else { '' }
            $have = @{}
            foreach ($l in $body -split "`n") { $k = ConvertTo-GoalKey $l; if ($k) { $have[$k] = $true } }
            $add = New-Object System.Collections.Generic.List[string]
            foreach ($g in $newLines[$kind][$mid]) {
                $k = ConvertTo-GoalKey $g.Line
                if (-not $k -or $have.ContainsKey($k)) { continue }
                $have[$k] = $true
                $add.Add($g.Line.Trim())
                $reportByFile[$g.File].$col = [string]([int]('0' + $reportByFile[$g.File].$col) + 1)
            }
            if ($add.Count -eq 0) { continue }
            $newBody = (@($body) + $add | Where-Object { $_ -ne '' }) -join "`n"
            if ($newBody.Length -gt $BodyMax) {
                Write-Host "  A member's $kind would pass $BodyMax characters; their new lines were not added (see the report)." -ForegroundColor Yellow
                foreach ($g in $newLines[$kind][$mid]) { $reportByFile[$g.File].$col = 'too long (not added)' }
                continue
            }
            $added[$kind] += $add.Count
            $memberCount[$kind]++
            $px = New-NoteProxy
            $goalWrites.Add([ordered]@{ kind = $kind; memberId = $mid; exists = [bool]$cur; body = $newBody;
                                        shareEmail = if ($kind -eq 'goals') { $byId[$mid].Email } else { $null };
                                        proxy = $px.Proxy; partKey = $px.PartKey; expected = if ($cur) { $cur.Body } else { $null } })
        }
    }

    # --- Write ----------------------------------------------------------------------------------------------------
    if (-not $WhatIf -and ($notes.Count -gt 0 -or $goalWrites.Count -gt 0)) {
        if ($Environment -eq 'Prod') {
            Write-Host 'This changes PRODUCTION notes. Run it in Dev first, and with -WhatIf.' -ForegroundColor Red
            $expected = "$ServerInstance/$Database"
            $typed = if ($ConfirmTarget) { $ConfirmTarget } else { Read-Host "Type '$expected' to continue" }
            if ($typed -ne $expected) { Write-Host 'Not confirmed. Nothing changed.' -ForegroundColor Yellow; exit 1 }
        }

        $sql = @'
SET XACT_ABORT ON;
SELECT op, [file], memberId, noteDate, body, CAST(N'' AS xml).value('xs:base64Binary(sql:column("sourceHash"))', 'varbinary(32)') AS SourceHash,
       CAST(N'' AS xml).value('xs:base64Binary(sql:column("bodyHash"))', 'varbinary(32)') AS BodyHash, proxy, partKey
INTO #Notes
FROM OPENJSON(@notes) WITH (op varchar(10), [file] nvarchar(400), memberId int, noteDate date, body nvarchar(max),
                            sourceHash varchar(60), bodyHash varchar(60), proxy varchar(100), partKey varchar(6));
SELECT kind, memberId, [exists], body, shareEmail, proxy, partKey, expected
INTO #Goals
FROM OPENJSON(@goals) WITH (kind varchar(12), memberId int, [exists] bit, body nvarchar(max), shareEmail nvarchar(254), proxy varchar(100),
                            partKey varchar(6), expected nvarchar(max));

BEGIN TRANSACTION;

-- Goals or a follow up changed in the app while this ran: stop, nothing is written.
IF EXISTS (SELECT 1 FROM #Goals g LEFT JOIN YSA.MemberNotes n ON n.Kind = g.kind AND n.IsActive = 1 AND n.MemberId = g.memberId
           WHERE (g.[exists] = 1 AND (n.MemberNoteID IS NULL OR ISNULL(n.Body, N'') <> ISNULL(g.expected, N'')))
              OR (g.[exists] = 0 AND n.MemberNoteID IS NOT NULL))
    THROW 50010, 'Goals or a follow up changed in the app while the sync ran. Nothing was written; run it again.', 1;

INSERT INTO YSA.MemberNotes (MemberId, AppointmentId, Proxy, PartKey, Kind, NoteDate, Body, SourceFile, SourceHash, SyncedBodyHash)
SELECT memberId, NULL, proxy, partKey, 'note', noteDate, body, [file], SourceHash, BodyHash FROM #Notes WHERE op = 'added';

UPDATE n SET n.Body = s.body, n.MemberId = s.memberId, n.NoteDate = s.noteDate, n.SourceHash = s.SourceHash,
             n.SyncedBodyHash = s.BodyHash, n.ModifiedDate = SYSDATETIMEOFFSET()
FROM YSA.MemberNotes n JOIN #Notes s ON n.SourceFile = s.[file] AND n.IsActive = 1 AND s.op = 'updated';

-- Same file text, another member (an alias added) or day: only those change.
-- A conflict keeps the body edited in the app; the file's new text is remembered so it is not reported again.
UPDATE n SET n.MemberId = s.memberId, n.NoteDate = s.noteDate,
             n.SourceHash = CASE WHEN s.op = 'conflict' THEN s.SourceHash ELSE n.SourceHash END, n.ModifiedDate = SYSDATETIMEOFFSET()
FROM YSA.MemberNotes n JOIN #Notes s ON n.SourceFile = s.[file] AND n.IsActive = 1 AND s.op IN ('moved', 'conflict');

UPDATE n SET n.Body = g.body, n.ShareEmail = g.shareEmail, n.ModifiedDate = SYSDATETIMEOFFSET()
FROM YSA.MemberNotes n JOIN #Goals g ON n.Kind = g.kind AND n.IsActive = 1 AND n.MemberId = g.memberId AND g.[exists] = 1;

INSERT INTO YSA.MemberNotes (MemberId, AppointmentId, Proxy, PartKey, Kind, NoteDate, Body, ShareEmail)
SELECT memberId, NULL, proxy, partKey, kind, CAST(SYSDATETIME() AS date), body, shareEmail FROM #Goals WHERE [exists] = 0;

COMMIT TRANSACTION;
'@
        $cmd = $cn.CreateCommand()
        $cmd.CommandText = $sql
        $cmd.CommandTimeout = 300
        $notesJson = if ($notes.Count -eq 0) { '[]' } else { ConvertTo-Json -InputObject $notes.ToArray() -Depth 3 -Compress }
        $goalsJson = if ($goalWrites.Count -eq 0) { '[]' } else { ConvertTo-Json -InputObject $goalWrites.ToArray() -Depth 3 -Compress }
        [void]$cmd.Parameters.Add('@notes', [System.Data.SqlDbType]::NVarChar, -1); $cmd.Parameters['@notes'].Value = $notesJson
        [void]$cmd.Parameters.Add('@goals', [System.Data.SqlDbType]::NVarChar, -1); $cmd.Parameters['@goals'].Value = $goalsJson
        [void]$cmd.ExecuteNonQuery()
    }
}
finally {
    $cn.Close()
}

# --- Report -----------------------------------------------------------------------------------------------------
$seen = @{}
foreach ($f in $files) { $seen[$f.File] = $true }
$gone = @($synced.Keys | Where-Object { -not $seen.ContainsKey($_) -or -not $reportByFile[$_].MemberProxy })
foreach ($r in $report) { if (-not $r.Result) { $r.Result = if ($r.Match -eq 'skip') { 'skipped' } else { 'not synced' } } }
foreach ($g in $gone) {
    if ($reportByFile.ContainsKey($g)) { $reportByFile[$g].Result = 'not matched now (note kept)' }
    else { $report.Add([pscustomobject]@{ File = $g; Date = ''; Name = ''; Match = ''; Member = ''; MemberProxy = ''; Candidates = '';
                                          Result = 'file gone (note kept)'; Goals = ''; FollowUp = ''; Profile = '' }) }
}
$reportDir = Split-Path -Parent $reportFull
if (-not (Test-Path -LiteralPath $reportDir)) { New-Item -ItemType Directory -Path $reportDir | Out-Null }
$report | Export-Csv -LiteralPath $reportFull -NoTypeInformation -Encoding UTF8

$would = if ($WhatIf) { 'would be ' } else { '' }
Write-Host ''
Write-Host 'Matching (files):' -ForegroundColor Cyan
$report | Where-Object { $_.Match } | Group-Object Match | Sort-Object Name | ForEach-Object { Write-Host ("  {0,-30} {1}" -f $_.Name, $_.Count) }
Write-Host 'Dated notes:' -ForegroundColor Cyan
foreach ($k in @('added', 'updated', 'moved', 'unchanged', 'conflict')) {
    $n = @($report | Where-Object { $_.Result -eq $k }).Count
    $label = if ($k -in @('added', 'updated', 'moved')) { "$would$k" } else { $k }
    $color = if ($k -eq 'conflict' -and $n -gt 0) { 'Yellow' } else { 'Green' }
    Write-Host ("  {0,-30} {1}" -f $label, $n) -ForegroundColor $color
}
Write-Host ("  {0,-30} {1} on {2} member(s)" -f "goal lines ${would}added", $added.goals, $memberCount.goals) -ForegroundColor Green
Write-Host ("  {0,-30} {1} on {2} member(s)" -f "follow-up lines ${would}added", $added.followup, $memberCount.followup) -ForegroundColor Green
Write-Host ("  {0,-30} {1} on {2} member(s)" -f "personal info lines ${would}added", $added.profile, $memberCount.profile) -ForegroundColor Green
if ($followUpSkipped -gt 0) { Write-Host ("  {0} follow-up line(s) skipped: run Deploy_20261223_1500_YSA_MemberFollowUps.ps1 first." -f $followUpSkipped) -ForegroundColor Yellow }
$notSynced = @($report | Where-Object { $_.Result -eq 'not synced' }).Count
if ($notSynced -gt 0) { Write-Host ("  {0,-30} {1}  (ambiguous or no match: add them to {2})" -f 'not synced', $notSynced, $AliasFile) -ForegroundColor Yellow }
if ($tooLong -gt 0) { Write-Host ("  {0,-30} {1}" -f "longer than $BodyMax characters", $tooLong) -ForegroundColor Yellow }
if ($gone.Count -gt 0) { Write-Host ("  {0,-30} {1}  (kept in the app)" -f 'file gone or unmatched', $gone.Count) -ForegroundColor Yellow }
Write-Host "Report: $reportFull"
if ($WhatIf) { Write-Host 'WhatIf: nothing changed.' -ForegroundColor Cyan }
exit 0
