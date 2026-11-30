<#
.SYNOPSIS
  Copies the bishopric tool's data from Cloudflare D1 into a SQL Server database.

.DESCRIPTION
  Cloudflare D1 stays the live database for ysa14.nuvol9.com. This script mirrors it into
  SQL Server for backup and reporting:

    -Environment Dev   local D1 (npm run dev)   -> SOS_YSA14SP
    -Environment Prod  remote D1 (live site)    -> SOLITMDB001

  Each run rebuilds dbo.Ysa14Docs with exactly what D1 holds (inside one transaction),
  then refreshes reporting views (dbo.vw_Ysa14Members, dbo.vw_Ysa14Callings, dbo.vw_Ysa14Missionaries,
  dbo.vw_Ysa14Converts, dbo.vw_Ysa14Agendas). Photos stay in R2 and are not copied.

  Run it from the repository folder. It uses Windows authentication; nothing is stored in the repo.
  Needs SQL Server 2016 SP1 or later (JSON functions, CREATE OR ALTER).

.EXAMPLE
  .\scripts\backup-to-sqlserver.ps1 -Environment Prod
.EXAMPLE
  .\scripts\backup-to-sqlserver.ps1 -Environment Prod -CreateDatabase
#>
[CmdletBinding()]
param(
  [Parameter(Mandatory)][ValidateSet('Dev', 'Prod')][string]$Environment,
  [string]$Server = 'DESKTOP-GAHBRKG',
  [string]$Database,
  [string]$D1Name = 'ysa14-mrm',
  [switch]$CreateDatabase
)
$ErrorActionPreference = 'Stop'

if (-not $Database) { $Database = @{ Dev = 'SOS_YSA14SP'; Prod = 'SOLITMDB001' }[$Environment] }
$where = if ($Environment -eq 'Prod') { '--remote' } else { '--local' }

function Open-Sql([string]$db) {
  $cn = New-Object System.Data.SqlClient.SqlConnection "Server=$Server;Database=$db;Integrated Security=True;TrustServerCertificate=True"
  $cn.Open()
  return $cn
}
function Invoke-Sql($cn, [string]$sql, $tx = $null) {
  $cmd = $cn.CreateCommand(); $cmd.CommandText = $sql; $cmd.CommandTimeout = 120
  if ($tx) { $cmd.Transaction = $tx }
  [void]$cmd.ExecuteNonQuery()
}

# 1. Make sure the database exists.
$master = Open-Sql 'master'
try {
  $cmd = $master.CreateCommand(); $cmd.CommandText = 'SELECT DB_ID(@n)'
  [void]$cmd.Parameters.AddWithValue('@n', $Database)
  if ($cmd.ExecuteScalar() -is [DBNull]) {
    if (-not $CreateDatabase) { throw "Database $Database does not exist on $Server. Re-run with -CreateDatabase to create it." }
    Write-Host "Creating database $Database on $Server..."
    Invoke-Sql $master ("CREATE DATABASE [" + $Database.Replace(']', ']]') + "]")
  }
} finally { $master.Close() }

# 2. Read every document from D1.
Write-Host "Reading $Environment data from D1 ($D1Name $where)..."
# Windows PowerShell 5.1 turns native stderr (wrangler warnings) into errors under 'Stop', so relax it here.
$ErrorActionPreference = 'Continue'
# Call npx.cmd: in Windows PowerShell the npx.ps1 shim mangles this argument list.
$errFile = [System.IO.Path]::GetTempFileName()
$raw = & npx.cmd --yes wrangler d1 execute $D1Name $where --json --command "SELECT col, id, data, updated FROM docs" 2>$errFile
$exit = $LASTEXITCODE
$errText = Get-Content $errFile -Raw -ErrorAction SilentlyContinue
Remove-Item $errFile -ErrorAction SilentlyContinue
$ErrorActionPreference = 'Stop'
if ($exit -ne 0) { throw "wrangler d1 execute failed (exit $exit):`n$errText" }
$text = ($raw -join "`n")
$text = $text.Substring($text.IndexOf('['))
$rows = @((ConvertFrom-Json $text)[0].results)
Write-Host ("  {0} documents" -f $rows.Count)

# 3. Mirror into SQL Server.
$cn = Open-Sql $Database
try {
  $tx = $cn.BeginTransaction()
  try {
    # The copy is a full mirror, so the table is rebuilt on every run (this also applies schema changes).
    Invoke-Sql $cn @"
DROP TABLE IF EXISTS dbo.Ysa14Docs;
CREATE TABLE dbo.Ysa14Docs (
  Col        NVARCHAR(40)  NOT NULL,
  Id         NVARCHAR(200) NOT NULL,
  Data       NVARCHAR(MAX) NOT NULL,
  UpdatedMs  BIGINT        NOT NULL,
  UpdatedUtc AS DATEADD(MILLISECOND, CAST(UpdatedMs % 60000 AS INT), DATEADD(MINUTE, CAST(UpdatedMs / 60000 AS INT), CAST('1970-01-01' AS DATETIME2))),
  SyncedUtc  DATETIME2     NOT NULL,
  CONSTRAINT PK_Ysa14Docs PRIMARY KEY (Col, Id)
);
"@ $tx
    $now = [DateTime]::UtcNow
    foreach ($r in $rows) {
      $cmd = $cn.CreateCommand(); $cmd.Transaction = $tx
      $cmd.CommandText = 'INSERT INTO dbo.Ysa14Docs (Col, Id, Data, UpdatedMs, SyncedUtc) VALUES (@c, @i, @d, @u, @s)'
      [void]$cmd.Parameters.AddWithValue('@c', [string]$r.col)
      [void]$cmd.Parameters.AddWithValue('@i', [string]$r.id)
      [void]$cmd.Parameters.AddWithValue('@d', [string]$r.data)
      [void]$cmd.Parameters.AddWithValue('@u', [long]$r.updated)
      [void]$cmd.Parameters.AddWithValue('@s', $now)
      [void]$cmd.ExecuteNonQuery()
    }
    $tx.Commit()
  } catch { $tx.Rollback(); throw }

  # 4. Reporting views.
  $views = @(
@"
CREATE OR ALTER VIEW dbo.vw_Ysa14Members AS
SELECT Id,
  JSON_VALUE(Data,'$.given') AS Given, JSON_VALUE(Data,'$.surname') AS Surname,
  JSON_VALUE(Data,'$.pref') AS PreferredName, JSON_VALUE(Data,'$.gender') AS Gender,
  TRY_CAST(JSON_VALUE(Data,'$.age') AS INT) AS Age, JSON_VALUE(Data,'$.phone') AS Phone,
  JSON_VALUE(Data,'$.email') AS Email, JSON_VALUE(Data,'$.photo') AS PhotoId,
  JSON_VALUE(Data,'$.notes') AS Notes, UpdatedUtc, SyncedUtc
FROM dbo.Ysa14Docs WHERE Col = 'members'
"@,
@"
CREATE OR ALTER VIEW dbo.vw_Ysa14Callings AS
SELECT Id,
  JSON_VALUE(Data,'$.memberId') AS MemberId, JSON_VALUE(Data,'$.name') AS Name,
  JSON_VALUE(Data,'$.position') AS Position, JSON_VALUE(Data,'$.org') AS Org,
  ISNULL(JSON_VALUE(Data,'$.kind'),'call') AS Kind, JSON_VALUE(Data,'$.stage') AS Stage,
  CAST(CASE WHEN JSON_VALUE(Data,'$.done') = 'true' THEN 1 ELSE 0 END AS BIT) AS Done,
  CAST(CASE WHEN JSON_VALUE(Data,'$.released') = 'true' THEN 1 ELSE 0 END AS BIT) AS Released,
  TRY_CAST(JSON_VALUE(Data,'$.since') AS DATE) AS Since, TRY_CAST(JSON_VALUE(Data,'$.releasedAt') AS DATE) AS ReleasedAt,
  JSON_VALUE(Data,'$.extender') AS ExtendedBy, JSON_VALUE(Data,'$.notes') AS Notes, UpdatedUtc, SyncedUtc
FROM dbo.Ysa14Docs WHERE Col = 'callings'
"@,
@"
CREATE OR ALTER VIEW dbo.vw_Ysa14Missionaries AS
SELECT Id,
  JSON_VALUE(Data,'$.memberId') AS MemberId, JSON_VALUE(Data,'$.name') AS Name,
  JSON_VALUE(Data,'$.stage') AS Stage, JSON_VALUE(Data,'$.mission') AS Mission,
  JSON_VALUE(Data,'$.extender') AS Helper, TRY_CAST(JSON_VALUE(Data,'$.date') AS DATE) AS TargetDate,
  CAST(CASE WHEN JSON_VALUE(Data,'$.done') = 'true' THEN 1 ELSE 0 END AS BIT) AS Done,
  JSON_VALUE(Data,'$.notes') AS Notes, UpdatedUtc, SyncedUtc
FROM dbo.Ysa14Docs WHERE Col = 'missionaries'
"@,
@"
CREATE OR ALTER VIEW dbo.vw_Ysa14Converts AS
SELECT Id,
  JSON_VALUE(Data,'$.memberId') AS MemberId, JSON_VALUE(Data,'$.name') AS Name,
  JSON_VALUE(Data,'$.stage') AS Stage, TRY_CAST(JSON_VALUE(Data,'$.date') AS DATE) AS BaptismDate,
  JSON_VALUE(Data,'$.extender') AS Ministers,
  CAST(CASE WHEN JSON_VALUE(Data,'$.done') = 'true' THEN 1 ELSE 0 END AS BIT) AS Done,
  JSON_VALUE(Data,'$.notes') AS Notes, UpdatedUtc, SyncedUtc
FROM dbo.Ysa14Docs WHERE Col = 'converts'
"@,
@"
CREATE OR ALTER VIEW dbo.vw_Ysa14Agendas AS
SELECT Id,
  JSON_VALUE(Data,'$.type') AS MeetingType, TRY_CAST(JSON_VALUE(Data,'$.date') AS DATE) AS MeetingDate,
  JSON_VALUE(Data,'$.presiding') AS Presiding, JSON_VALUE(Data,'$.conducting') AS Conducting,
  JSON_QUERY(Data,'$.items') AS ItemsJson, JSON_QUERY(Data,'$.actions') AS ActionsJson, UpdatedUtc, SyncedUtc
FROM dbo.Ysa14Docs WHERE Col = 'agendas'
"@
  )
  foreach ($v in $views) { Invoke-Sql $cn $v }

  $cmd = $cn.CreateCommand(); $cmd.CommandText = 'SELECT Col, COUNT(*) AS N FROM dbo.Ysa14Docs GROUP BY Col ORDER BY Col'
  $rd = $cmd.ExecuteReader()
  Write-Host "Copied into $Server/$Database :"
  while ($rd.Read()) { Write-Host ("  {0,-13} {1}" -f $rd['Col'], $rd['N']) }
  $rd.Close()
} finally { $cn.Close() }
