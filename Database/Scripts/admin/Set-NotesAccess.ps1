<#
.SYNOPSIS
    Gives (or takes away) access to the bishop's private notes (YSA.AppUsers.CanReadNotes) for one email.

.DESCRIPTION
    Only a SuperAdmin with CanReadNotes reads or writes YSA.MemberNotes. In the app, only someone who already has it can
    give it to someone else, so the first person gets it here. The email is typed on the command line and never goes
    into this repository (it is public).

    The email must already be on the access list (YSA.AppUsers) as an active SuperAdmin to be given access.

.PARAMETER Email
    The person's email, as they sign in.

.PARAMETER Revoke
    Take the access away instead of giving it.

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
    Show what would change, without changing anything.

.EXAMPLE
    .\Set-NotesAccess.ps1 -Email bishop@example.com -Environment Prod -ServerInstance SOLITMDB001 -CredentialName Prod -WhatIf
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$Email,

    [switch]$Revoke,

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
$Email = $Email.Trim().ToLowerInvariant()
if ($Email -notmatch '^[^@\s]+@[^@\s]+\.[^@\s]+$') { throw 'That is not an email address.' }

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

$want = -not $Revoke
Write-Host ''
Write-Host "=== Notes access: $Environment ($ServerInstance / $Database) ===" -ForegroundColor Cyan
if ($Environment -eq 'Prod' -and -not $WhatIf) {
    Write-Host "This changes who reads the bishop's private notes in PRODUCTION." -ForegroundColor Red
    $expected = "$ServerInstance/$Database"
    $typed = if ($ConfirmTarget) { $ConfirmTarget } else { Read-Host "Type '$expected' to continue" }
    if ($typed -ne $expected) { Write-Host 'Not confirmed. Nothing changed.' -ForegroundColor Yellow; exit 1 }
}

$sql = @'
SET XACT_ABORT ON;
IF COL_LENGTH(N'YSA.AppUsers', N'CanReadNotes') IS NULL
    THROW 50001, 'YSA.AppUsers.CanReadNotes does not exist. Run Deploy_20261208_1500_YSA_MemberNotes.ps1 first.', 1;
DECLARE @Role varchar(10), @Active bit, @Has bit;
SELECT @Role = [Role], @Active = [IsActive], @Has = [CanReadNotes] FROM [YSA].[AppUsers] WHERE [Email] = @Email;
DECLARE @Result varchar(20) =
    CASE WHEN @Role IS NULL THEN 'missing'
         WHEN @Want = 1 AND (@Role <> 'SuperAdmin' OR @Active = 0) THEN 'notsuper'
         WHEN @Has = @Want THEN 'unchanged'
         ELSE 'change' END;
IF @Result = 'change' AND @WhatIf = 0
    UPDATE [YSA].[AppUsers] SET [CanReadNotes] = @Want, [ModifiedDate] = SYSDATETIMEOFFSET() WHERE [Email] = @Email;
SELECT @Result AS Result, (SELECT COUNT(*) FROM [YSA].[AppUsers] WHERE [CanReadNotes] = 1 AND [IsActive] = 1) AS WithAccess;
'@

$cn = New-Object System.Data.SqlClient.SqlConnection $builder.ConnectionString
$cn.Open()
try {
    $cmd = $cn.CreateCommand()
    $cmd.CommandText = $sql
    [void]$cmd.Parameters.AddWithValue('@Email', $Email)
    [void]$cmd.Parameters.AddWithValue('@Want', [int]$want)
    [void]$cmd.Parameters.AddWithValue('@WhatIf', [int][bool]$WhatIf)
    $rd = $cmd.ExecuteReader()
    [void]$rd.Read()
    $result = [string]$rd['Result']
    $count = [int]$rd['WithAccess']
    $rd.Close()
}
finally {
    $cn.Close()
}

switch ($result) {
    'missing'   { Write-Host 'That email is not on the access list. Add it in the Accesos tab first.' -ForegroundColor Red; exit 1 }
    'notsuper'  { Write-Host 'Only an active SuperAdmin can read the notes. Make them SuperAdmin in the Accesos tab first.' -ForegroundColor Red; exit 1 }
    'unchanged' { Write-Host 'Nothing to change.' -ForegroundColor Green }
    'change'    {
        $verb = if ($want) { 'give' } else { 'take away' }
        if ($WhatIf) { Write-Host "WhatIf: would $verb notes access. Nothing changed." -ForegroundColor Cyan }
        else { Write-Host "Done: notes access $(if ($want) { 'given' } else { 'taken away' }). It applies within a minute." -ForegroundColor Green }
    }
}
Write-Host "  Active people with notes access now: $count"
exit 0
