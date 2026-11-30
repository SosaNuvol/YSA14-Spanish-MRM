<#
.SYNOPSIS
    Sets one setting of the production YSA14 API as an environment variable of its IIS app pool on QUADITMAPP001.

.DESCRIPTION
    -Name ConnectionStrings__DefaultConnection   the SOLITMDB001 / SOS_YSA14SP connection string (default)
    -Name Access__TeamDomain                     the Zero Trust team domain, https://<team>.cloudflareaccess.com
    -Name Access__Audience                       the Cloudflare Access application's AUD tag

    Run this yourself: it prompts for the value without echoing it, and the value never touches this repository,
    a log, or the deployment package. Rerun it after rotating the password.
    The value is kept in the server's applicationHost.config, which only administrators can read.

    Never set Access__DevEmail on the server: the API refuses to start when it is set outside Development.
#>
[CmdletBinding()]
param(
    [ValidateSet('ConnectionStrings__DefaultConnection', 'Access__TeamDomain', 'Access__Audience')]
    [string]$Name = 'ConnectionStrings__DefaultConnection',
    [string]$Server = 'QUADITMAPP001',
    [string]$AppPool = 'api-ysa14.nuvol9.com',
    [pscredential]$Credential
)
$ErrorActionPreference = 'Stop'

$prompt = @{
    'ConnectionStrings__DefaultConnection' = 'Production connection string for SOS_YSA14SP'
    'Access__TeamDomain'                   = 'Cloudflare Zero Trust team domain (https://<team>.cloudflareaccess.com)'
    'Access__Audience'                     = 'Cloudflare Access application AUD tag'
}[$Name]
$secure = Read-Host $prompt -AsSecureString
$plain = [Runtime.InteropServices.Marshal]::PtrToStringBSTR([Runtime.InteropServices.Marshal]::SecureStringToBSTR($secure))
if ([string]::IsNullOrWhiteSpace($plain)) { throw 'Nothing entered.' }

$sessionArgs = @{ ComputerName = $Server }
if ($Credential) { $sessionArgs.Credential = $Credential }
Invoke-Command @sessionArgs -ArgumentList $AppPool, $Name, $plain -ScriptBlock {
    param($AppPool, $Name, $Value)
    Import-Module WebAdministration
    $filter = "system.applicationHost/applicationPools/add[@name='$AppPool']/environmentVariables"
    # The configuration API stores the value as-is, so ; = and quotes in it need no escaping.
    Remove-WebConfigurationProperty -PSPath 'MACHINE/WEBROOT/APPHOST' -Filter $filter -Name '.' -AtElement @{ name = $Name } -ErrorAction SilentlyContinue
    Add-WebConfigurationProperty -PSPath 'MACHINE/WEBROOT/APPHOST' -Filter $filter -Name '.' -Value @{ name = $Name; value = $Value }
    Restart-WebAppPool $AppPool
    "$Name set on app pool '$AppPool' and the pool was recycled."
}
$plain = $null
