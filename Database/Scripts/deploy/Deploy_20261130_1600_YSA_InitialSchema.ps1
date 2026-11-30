<#
.SYNOPSIS
    Creates the YSA schema in SOS_YSA14SP (bishopric tool for the Orem YSA 14th Ward), first on local Dev and then
    on Prod.

.DESCRIPTION
    Runs only this change's migrations, each through Deploy_Migrations.ps1 with -MigrationFilter set to its exact
    file name and -StopOnError:

      00000000_0000_CreateSchemaVersionTable  (only if dbo.SchemaVersion does not exist yet)
      20261130_1600_CreateYSA_Schema          YSA schema, AppUsers, Organizations (seeded), Photos, Members
      20261130_1610_AddYSA_Boards             Callings, MissionaryCandidates, NewConverts
      20261130_1620_AddYSA_Agendas            Agendas, AgendaItems, AgendaActions
      20261130_1630_AddYSA_vwDirectory        YSA.vwDirectory

    Before running, it checks that the database exists and which migrations are already applied.
    After running, it checks that every migration is recorded, the ten tables and the view exist, and the ten
    organizations are seeded.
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
    .\Deploy_20261130_1600_YSA_InitialSchema.ps1 -Environment Dev -WhatIf
    .\Deploy_20261130_1600_YSA_InitialSchema.ps1 -Environment Dev

.EXAMPLE
    # 2. Prod: preview, then run
    .\Deploy_20261130_1600_YSA_InitialSchema.ps1 -Environment Prod -ServerInstance "SOLITMDB001" -CredentialName Prod -WhatIf
    .\Deploy_20261130_1600_YSA_InitialSchema.ps1 -Environment Prod -ServerInstance "SOLITMDB001" -CredentialName Prod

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
    [pscustomobject]@{ Name = '20261130_1600_CreateYSA_Schema';   Requires = @() }
    [pscustomobject]@{ Name = '20261130_1610_AddYSA_Boards';      Requires = @('20261130_1600_CreateYSA_Schema') }
    [pscustomobject]@{ Name = '20261130_1620_AddYSA_Agendas';     Requires = @('20261130_1600_CreateYSA_Schema') }
    [pscustomobject]@{ Name = '20261130_1630_AddYSA_vwDirectory'; Requires = @('20261130_1600_CreateYSA_Schema', '20261130_1610_AddYSA_Boards') }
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
Write-Host "=== YSA initial schema: $Environment ($ServerInstance / $Database) ===" -ForegroundColor Cyan

# --- Pre-checks -----------------------------------------------------------------------------------------------
$dbId = (Invoke-Query "SELECT DB_ID(N'$($Database.Replace("'", "''"))') AS Id;" 'master').Id
if ($dbId -is [DBNull]) {
    Write-Host "Stopping: database $Database does not exist on $ServerInstance. Create it first." -ForegroundColor Red
    exit 1
}

$needBootstrap = -not (Test-SchemaVersion)
if ($needBootstrap) { Write-Host "  [pending] $Bootstrap (dbo.SchemaVersion does not exist yet)" -ForegroundColor Yellow }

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
foreach ($name in @($Bootstrap) + $sequence) {
    if ($applied -contains $name) {
        Write-Host "  [ok]   recorded: $name" -ForegroundColor Green
    } else {
        Write-Host "  [FAIL] not recorded: $name" -ForegroundColor Red
        $ok = $false
    }
}

$tables = @('AppUsers', 'Organizations', 'Photos', 'Members', 'Callings', 'MissionaryCandidates', 'NewConverts',
            'Agendas', 'AgendaItems', 'AgendaActions')
$tableList = ($tables | ForEach-Object { "'$_'" }) -join ', '
$check = Invoke-Query @"
SELECT (SELECT COUNT(*) FROM sys.tables WHERE [schema_id] = SCHEMA_ID(N'YSA') AND [name] IN ($tableList)) AS TableCount,
       CASE WHEN OBJECT_ID(N'YSA.vwDirectory', N'V') IS NULL THEN 0 ELSE 1 END AS HasView,
       (SELECT COUNT(*) FROM [YSA].[Organizations]) AS Organizations;
"@
if ($check.TableCount -eq $tables.Count) {
    Write-Host "  [ok]   the $($tables.Count) YSA tables exist" -ForegroundColor Green
} else {
    Write-Host "  [FAIL] found $($check.TableCount) of the $($tables.Count) YSA tables" -ForegroundColor Red
    $ok = $false
}
if ($check.HasView -eq 1) {
    Write-Host '  [ok]   YSA.vwDirectory exists' -ForegroundColor Green
} else {
    Write-Host '  [FAIL] YSA.vwDirectory is missing' -ForegroundColor Red
    $ok = $false
}
if ($check.Organizations -ge 10) {
    Write-Host "  [ok]   $($check.Organizations) organizations seeded" -ForegroundColor Green
} else {
    Write-Host "  [FAIL] only $($check.Organizations) of 10 organizations" -ForegroundColor Red
    $ok = $false
}

Write-Host ''
if ($ok) {
    Write-Host "Done: $Environment is up to date." -ForegroundColor Green
    exit 0
}
Write-Host "Finished with problems on $Environment. Check the messages above before going on." -ForegroundColor Red
exit 1
