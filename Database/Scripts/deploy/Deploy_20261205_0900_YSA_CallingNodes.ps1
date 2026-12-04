<#
.SYNOPSIS
    Adds the calling catalog tree (YSA.CallingNodes, with EQ1/EQ2 and RS1/RS2) to SOS_YSA14SP, first on local Dev and then on Prod.

.DESCRIPTION
    Runs only 20261205_0900_AddYSA_CallingNodes through Deploy_Migrations.ps1 with -MigrationFilter set
    to its exact file name and -StopOnError. It adds one seeded table (YSA.CallingNodes), a NULL column
    YSA.Callings.CallingNodeId, makes YSA.Callings.OrganizationId NULL-able, and alters YSA.vwDirectory. Existing
    callings whose text names exactly one catalog calling get it; the rest are left for an admin to fix (shown as
    needing review). Callings keep their text.

    Before running, it checks that the database exists and that dbo.SchemaVersion exists (run
    Deploy_20261130_1600_YSA_InitialSchema.ps1 first). After running, it checks that the migration is recorded and
    the tree and the new column exist, and shows how many callings need review (a count only).
    Prod asks you to type the server and database name before anything runs.
.PARAMETER Environment
    Dev (local, Windows auth against DESKTOP-GAHBRKG by default) or Prod.

.PARAMETER ServerInstance
    SQL Server instance. Defaults to DESKTOP-GAHBRKG for Dev. Required for Prod.

.PARAMETER Database
    Target database. Default SOS_YSA14SP.

.PARAMETER Credential
    SQL login to use instead of Windows auth. Pass (Get-Credential) to be prompted; never put a password on the
    command line or in this file.

.PARAMETER CredentialName
    Load the SQL login saved with Save-DeployCredential.ps1 under this name (DPAPI, your Windows account only),
    instead of -Credential.

.PARAMETER ConfirmTarget
    For Prod, the 'server/database' text you would otherwise type at the prompt. It must match exactly; use it only
    when you have already decided to run against that database (for example when you ask Claude to run it).

.PARAMETER WhatIf
    Show the checks and what would run, without changing anything.

.EXAMPLE
    # 1. Local Dev
    .\Deploy_20261205_0900_YSA_CallingNodes.ps1 -Environment Dev -WhatIf
    .\Deploy_20261205_0900_YSA_CallingNodes.ps1 -Environment Dev

.EXAMPLE
    # 2. Prod: preview, then run
    .\Deploy_20261205_0900_YSA_CallingNodes.ps1 -Environment Prod -ServerInstance "SOLITMDB001" -CredentialName Prod -WhatIf
    .\Deploy_20261205_0900_YSA_CallingNodes.ps1 -Environment Prod -ServerInstance "SOLITMDB001" -CredentialName Prod

.NOTES
    Needs Invoke-Sqlcmd (SqlServer or SQLPS module), as Deploy_Migrations.ps1 does.
    The database itself must already exist; this script never creates or drops a database.
#>

[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [ValidateSet('Dev', 'Prod')]
    [string]$Environment,

    [Parameter(Mandatory = $false)]
    [string]$ServerInstance,

    [Parameter(Mandatory = $false)]
    [string]$Database = 'SOS_YSA14SP',

    [Parameter(Mandatory = $false)]
    [System.Management.Automation.PSCredential]$Credential,

    [Parameter(Mandatory = $false)]
    [ValidatePattern('^[A-Za-z0-9_-]+$')]
    [string]$CredentialName,

    [Parameter(Mandatory = $false)]
    [string]$ConfirmTarget,

    [Parameter(Mandatory = $false)]
    [switch]$WhatIf
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

if (-not $ServerInstance) {
    if ($Environment -eq 'Prod') { throw 'Prod needs -ServerInstance.' }
    $ServerInstance = 'DESKTOP-GAHBRKG'
}

if ($CredentialName) {
    if ($Credential) { throw 'Use -Credential or -CredentialName, not both.' }
    $savedPath = Join-Path $env:APPDATA "Solasta\DeployCredentials\$CredentialName.xml"
    if (-not (Test-Path $savedPath)) { throw "No saved login '$CredentialName'. Run .\Save-DeployCredential.ps1 -Name $CredentialName first." }
    $Credential = Import-Clixml -Path $savedPath
}

if (-not (Get-Command Invoke-Sqlcmd -ErrorAction SilentlyContinue)) {
    if (Get-Module -ListAvailable -Name SqlServer) { Import-Module SqlServer }
    else { Push-Location; Import-Module SQLPS -DisableNameChecking; Pop-Location }
}

$DeployScript  = Join-Path $PSScriptRoot 'Deploy_Migrations.ps1'
$MigrationsDir = Join-Path (Split-Path -Parent (Split-Path -Parent $PSScriptRoot)) 'Migrations'
$Bootstrap     = '00000000_0000_CreateSchemaVersionTable'

# The migrations to run, in order, each with the migrations it depends on.
$Plan = @(
    [pscustomobject]@{ Name = '20261205_0900_AddYSA_CallingNodes'; Requires = @('20261130_1600_CreateYSA_Schema') }
)
function Get-SqlParams([string]$Db = $Database) {
    $p = @{ ServerInstance = $ServerInstance; Database = $Db; QueryTimeout = 120 }
    if ($Credential) {
        $p['Username'] = $Credential.UserName
        $p['Password'] = $Credential.GetNetworkCredential().Password
    }
    return $p
}

function Invoke-Query([string]$Query, [string]$Db = $Database) {
    $sqlParams = Get-SqlParams $Db
    return Invoke-Sqlcmd @sqlParams -Query $Query
}

function Test-SchemaVersion {
    return [bool](Invoke-Query "SELECT CASE WHEN OBJECT_ID(N'dbo.SchemaVersion', N'U') IS NULL THEN 0 ELSE 1 END AS X;").X
}

function Get-Applied {
    if (-not (Test-SchemaVersion)) { return @() }
    return @(Invoke-Query 'SELECT [MigrationName] FROM [dbo].[SchemaVersion] WHERE [Success] = 1;' |
        ForEach-Object { $_.MigrationName })
}

Write-Host ''
Write-Host "=== Calling catalog: $Environment ($ServerInstance / $Database) ===" -ForegroundColor Cyan

# --- Pre-checks -----------------------------------------------------------------------------------------------
$dbId = (Invoke-Query "SELECT DB_ID(N'$($Database.Replace("'", "''"))') AS Id;" 'master').Id
if ($dbId -is [DBNull]) {
    Write-Host "Stopping: database $Database does not exist on $ServerInstance. Create it first." -ForegroundColor Red
    exit 1
}

if (-not (Test-SchemaVersion)) {
    Write-Host 'Stopping: dbo.SchemaVersion does not exist. Run Deploy_20261130_1600_YSA_InitialSchema.ps1 first.' -ForegroundColor Red
    exit 1
}
$needBootstrap = $false
$applied = Get-Applied
$pending = @()
$missing = @()
$sequence = @($Plan | ForEach-Object { $_.Name })
foreach ($step in $Plan) {
    if ($applied -contains $step.Name) {
        Write-Host "  [done]    $($step.Name)" -ForegroundColor DarkGray
        continue
    }
    $pending += $step
    Write-Host "  [pending] $($step.Name)" -ForegroundColor Yellow
    foreach ($req in $step.Requires) {
        if (($applied -notcontains $req) -and ($sequence -notcontains $req)) { $missing += "$($step.Name) needs $req" }
    }
}

if ($missing.Count -gt 0) {
    Write-Host ''
    Write-Host 'Stopping: prerequisites are not applied:' -ForegroundColor Red
    $missing | ForEach-Object { Write-Host "  - $_" -ForegroundColor Red }
    exit 1
}

if ($pending.Count -eq 0 -and -not $needBootstrap) {
    Write-Host 'Nothing to do: every migration is already applied.' -ForegroundColor Green
    exit 0
}

if ($WhatIf) {
    $n = $pending.Count + [int]$needBootstrap
    Write-Host ''
    Write-Host "WhatIf: would run $n migration(s) above, in that order. Nothing changed." -ForegroundColor Cyan
    exit 0
}

# --- Prod confirmation ----------------------------------------------------------------------------------------
if ($Environment -eq 'Prod') {
    Write-Host ''
    Write-Host 'This changes PRODUCTION. Run it in Dev first. Take a backup or snapshot of the database before you go on.' -ForegroundColor Red
    $expected = "$ServerInstance/$Database"
    if ($ConfirmTarget) {
        $typed = $ConfirmTarget
        Write-Host "Confirmed by -ConfirmTarget '$ConfirmTarget'." -ForegroundColor Yellow
    } else {
        $typed = Read-Host "Type '$expected' to continue"
    }
    if ($typed -ne $expected) {
        Write-Host 'Not confirmed. Nothing changed.' -ForegroundColor Yellow
        exit 1
    }
}

# --- Run ------------------------------------------------------------------------------------------------------
if ($needBootstrap) {
    Write-Host ''
    Write-Host "--> $Bootstrap" -ForegroundColor Cyan
    $sqlParams = Get-SqlParams
    Invoke-Sqlcmd @sqlParams -InputFile (Join-Path $MigrationsDir "$Bootstrap.sql") -ErrorAction Stop | Out-Null
}

$deployArgs = @{ ServerInstance = $ServerInstance; Database = $Database; StopOnError = $true }
if ($Credential) {
    $deployArgs['Username'] = $Credential.UserName
    $deployArgs['Password'] = $Credential.GetNetworkCredential().Password
}

foreach ($step in $pending) {
    Write-Host ''
    Write-Host "--> $($step.Name)" -ForegroundColor Cyan
    & $DeployScript @deployArgs -MigrationFilter "$($step.Name).sql"
    if ($LASTEXITCODE -ne 0) {
        Write-Host "Stopped: $($step.Name) failed. See the log in $PSScriptRoot\logs. Later steps were not run." -ForegroundColor Red
        exit 1
    }
}

# --- Post-checks ----------------------------------------------------------------------------------------------
Write-Host ''
Write-Host 'Checking the result...' -ForegroundColor Cyan
$applied = Get-Applied
$ok = $true
foreach ($name in $sequence) {
    if ($applied -contains $name) {
        Write-Host "  [ok]   recorded: $name" -ForegroundColor Green
    } else {
        Write-Host "  [FAIL] not recorded: $name" -ForegroundColor Red
        $ok = $false
    }
}

$check = Invoke-Query "SELECT CASE WHEN OBJECT_ID(N'YSA.CallingNodes', N'U') IS NOT NULL AND COL_LENGTH(N'YSA.Callings', N'CallingNodeId') IS NOT NULL AND COL_LENGTH(N'YSA.vwDirectory', N'CallingNodeCode') IS NOT NULL THEN 1 ELSE 0 END AS HasTable;"
if ($check.HasTable -eq 1) {
    Write-Host '  [ok]   YSA.CallingNodes, YSA.Callings.CallingNodeId and the directory column exist' -ForegroundColor Green
    $counts = Invoke-Query "SELECT (SELECT COUNT(*) FROM YSA.CallingNodes WHERE IsActive = 1 AND NodeType = 'calling') AS Positions, (SELECT COUNT(*) FROM YSA.Callings WHERE IsActive = 1 AND CallingNodeId IS NOT NULL) AS Matched, (SELECT COUNT(*) FROM YSA.Callings WHERE IsActive = 1 AND CallingNodeId IS NULL) AS Review;"
    Write-Host "  [info] catalog callings: $($counts.Positions); callings matched: $($counts.Matched); callings that need review: $($counts.Review)" -ForegroundColor Cyan
} else {
    Write-Host '  [FAIL] YSA.CallingNodes, YSA.Callings.CallingNodeId or the directory column is missing' -ForegroundColor Red
    $ok = $false
}
Write-Host ''
if ($ok) {
    Write-Host "Done: $Environment is up to date." -ForegroundColor Green
    exit 0
}
Write-Host "Finished with problems on $Environment. Check the messages above before going on." -ForegroundColor Red
exit 1
