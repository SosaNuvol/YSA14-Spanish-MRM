<#
.SYNOPSIS
    Builds the YSA14 API and deploys it to the production IIS site on QUADITMAPP001
    (api-ysa14.nuvol9.com, http://localhost:7170 on the server, reached through a Cloudflare Tunnel, published through Cloudflare).

.DESCRIPTION
    1. Runs the unit tests (skip with -SkipTests) and publishes a Release build locally.
    2. Copies it to the server over PowerShell remoting (WinRM).
    3. Takes the site offline with app_offline.htm, backs up the current files,
       replaces them (App_Data and logs are kept), and brings the site back.
       Makes sure the logs folder exists and that the app pool identity can write to it
       (NLog writes the application log and the DSM logs there; see nlog.config).
    4. Warms the site up and checks that GET /api/health answers 200.

    Secrets are never part of the deployment. The connection string lives in the app pool's
    environment (see Set-Ysa14ApiProdSecret.ps1).

.EXAMPLE
    .\deploy\Publish-Ysa14ApiProd.ps1
.EXAMPLE
    .\deploy\Publish-Ysa14ApiProd.ps1 -Rollback      # restore the most recent backup
#>
[CmdletBinding()]
param(
    [string]$Server = 'QUADITMAPP001',
    [string]$SiteName = 'api-ysa14.nuvol9.com',
    [string]$AppPool = 'api-ysa14.nuvol9.com',
    [string]$SitePath = 'D:\Inetpub\api-ysa14.nuvol9.com',
    [string]$BackupRoot = 'D:\Inetpub\_backups\api-ysa14.nuvol9.com',
    [int]$LocalPort = 7170,
    [int]$KeepBackups = 5,
    [switch]$SkipTests,
    [switch]$Rollback,
    [pscredential]$Credential
)
$ErrorActionPreference = 'Stop'
$repo = Split-Path $PSScriptRoot -Parent
$project = Join-Path $repo 'Source\Ysa14\Ysa14.WebApi.Host\Ysa14.WebApi.Host.csproj'
$tests = Join-Path $repo 'Source\Ysa14\Ysa14.Tests\Ysa14.Tests.csproj'
$work = Join-Path $repo 'Deployments\prod'   # gitignored (Deployments/)

$sessionArgs = @{ ComputerName = $Server }
if ($Credential) { $sessionArgs.Credential = $Credential }
$session = New-PSSession @sessionArgs

try {
    if (-not $Rollback) {
        $commit = (git -C $repo rev-parse --short HEAD).Trim()
        $dirty = [bool](git -C $repo status --porcelain --untracked-files=no)
        if ($dirty) { Write-Warning "Working tree has uncommitted changes; deploying them as $commit+dirty." }

        if (-not $SkipTests) {
            Write-Host 'Running the tests (integration tests skip unless YSA14_TEST_DB points at Dev)...'
            dotnet test $tests --nologo -v q --artifacts-path (Join-Path $work 'artifacts')
            if ($LASTEXITCODE -ne 0) { throw 'Unit tests failed; nothing was deployed.' }
        }

        Write-Host 'Publishing Release build...'
        $publishDir = Join-Path $work 'publish'
        Remove-Item $publishDir -Recurse -Force -ErrorAction SilentlyContinue
        dotnet publish $project -c Release -o $publishDir --artifacts-path (Join-Path $work 'artifacts') `
            -p:EnvironmentName=Production --nologo
        if ($LASTEXITCODE -ne 0) { throw 'dotnet publish failed; nothing was deployed.' }
        # Development settings are never needed on the server.
        Remove-Item (Join-Path $publishDir 'appsettings.Development.json') -ErrorAction SilentlyContinue
        Set-Content (Join-Path $publishDir 'deploy-version.txt') "$commit$(if ($dirty) { '+dirty' }) $(Get-Date -Format o)"

        $zip = Join-Path $work 'ysa14-api.zip'
        Remove-Item $zip -ErrorAction SilentlyContinue
        Compress-Archive -Path (Join-Path $publishDir '*') -DestinationPath $zip
        $remoteZip = Invoke-Command -Session $session { Join-Path $env:TEMP 'ysa14-api.zip' }
        Write-Host "Copying $([math]::Round((Get-Item $zip).Length / 1MB, 1)) MB to $Server..."
        Copy-Item $zip -Destination $remoteZip -ToSession $session -Force
    }

    Invoke-Command -Session $session -ArgumentList $SitePath, $BackupRoot, $KeepBackups, $Rollback.IsPresent, $remoteZip, $AppPool -ScriptBlock {
        param($SitePath, $BackupRoot, $KeepBackups, $Rollback, $RemoteZip, $AppPool)
        $ErrorActionPreference = 'Stop'
        $preserve = 'App_Data', 'logs', 'app_offline.htm'
        $offline = Join-Path $SitePath 'app_offline.htm'

        if ($Rollback) {
            $latest = Get-ChildItem $BackupRoot -Directory | Sort-Object Name -Descending | Select-Object -First 1
            if (-not $latest) { throw "No backups in $BackupRoot." }
        }

        Set-Content $offline '<html><body>YSA14 API is being updated. Try again in a minute.</body></html>'
        Start-Sleep -Seconds 3   # let the ASP.NET Core Module stop the app and release its DLLs
        try {
            if ($Rollback) {
                Get-ChildItem $SitePath -Exclude $preserve | Remove-Item -Recurse -Force
                Copy-Item (Join-Path $latest.FullName '*') $SitePath -Recurse -Force
                Write-Output "Restored backup $($latest.Name)."
            }
            else {
                $backup = Join-Path $BackupRoot (Get-Date -Format 'yyyyMMdd-HHmmss')
                $current = Get-ChildItem $SitePath -Exclude $preserve
                if ($current) {
                    New-Item -ItemType Directory -Force $backup | Out-Null
                    $current | Copy-Item -Destination $backup -Recurse -Force
                }
                $current | Remove-Item -Recurse -Force
                Expand-Archive $RemoteZip -DestinationPath $SitePath -Force
                Remove-Item $RemoteZip -Force
                Get-ChildItem $BackupRoot -Directory -ErrorAction SilentlyContinue | Sort-Object Name -Descending |
                    Select-Object -Skip $KeepBackups | Remove-Item -Recurse -Force
                Write-Output "Deployed $(Get-Content (Join-Path $SitePath 'deploy-version.txt'))."
            }

            # NLog writes to <site>\logs (logs\dsm for the DSM files). The folder survives deployments, and the
            # app pool identity needs Modify on it or the app runs without writing any log.
            # Done before app_offline.htm is removed, so the first request already finds it writable.
            $logs = Join-Path $SitePath 'logs'
            New-Item -ItemType Directory -Force $logs | Out-Null
            Import-Module WebAdministration
            $processModel = Get-ItemProperty "IIS:\AppPools\$AppPool" -Name processModel
            $identity = switch ($processModel.identityType) {
                'SpecificUser'   { $processModel.userName }
                'NetworkService' { 'NT AUTHORITY\NETWORK SERVICE' }
                'LocalService'   { 'NT AUTHORITY\LOCAL SERVICE' }
                'LocalSystem'    { 'NT AUTHORITY\SYSTEM' }
                default          { "IIS AppPool\$AppPool" }
            }
            icacls $logs /grant "${identity}:(OI)(CI)M" /Q | Out-Null
            if ($LASTEXITCODE -ne 0) { throw "Could not give $identity write access to $logs." }
            Write-Output "Logs: $logs (writable by $identity)."
        }
        finally {
            Remove-Item $offline -ErrorAction SilentlyContinue
        }
    }

    Write-Host 'Warming up...'
    $status = Invoke-Command -Session $session -ArgumentList $LocalPort -ScriptBlock {
        param($Port)
        for ($i = 0; $i -lt 12; $i++) {
            try { return (Invoke-WebRequest "http://localhost:$Port/api/health" -UseBasicParsing -TimeoutSec 20).StatusCode }
            catch {
                $code = [int]$_.Exception.Response.StatusCode
                if ($code -and $code -lt 500) { return $code }
                Start-Sleep -Seconds 5
            }
        }
        return 0
    }
    if ($status -eq 200) { Write-Host "Site is up (HTTP $status from /api/health)." -ForegroundColor Green }
    else {
        Write-Warning "Site did not answer normally (HTTP $status). Check Event Viewer > Application on $Server (source 'IIS AspNetCore Module V2' and '.NET Runtime'). Roll back with -Rollback."
        exit 1
    }
}
finally {
    Remove-PSSession $session
}
