# One-command PixelPort deployment from Windows to Ubuntu, using existing Nginx :8083.
# No Docker, backups, EF CLI, frontend build, or .NET installation on Ubuntu required.
# Requirement: Windows .NET 8 SDK, OpenSSH ssh/scp, tar; server: native PostgreSQL + Nginx.
[CmdletBinding()]
param(
    [string]$ServerIp = '46.209.222.131',
    [string]$SshUser = 'bpjadmin'
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

function Require-Command([string]$Name) {
    if (-not (Get-Command $Name -ErrorAction SilentlyContinue)) {
        throw "Missing Windows command: $Name"
    }
}
function Invoke-Native([string]$Label, [scriptblock]$Action) {
    Write-Host "==> $Label" -ForegroundColor Cyan
    & $Action
    if ($LASTEXITCODE -ne 0) {
        throw "$Label failed (exit $LASTEXITCODE)."
    }
}
foreach ($name in @('dotnet', 'ssh', 'scp', 'tar')) { Require-Command $name }
if ($ServerIp -notmatch '^[A-Za-z0-9.-]+$' -or $SshUser -notmatch '^[A-Za-z_][A-Za-z0-9_-]*$') {
    throw 'Invalid SSH server or username.'
}

$root = $PSScriptRoot
$api = Join-Path $root 'src\PixelPort.Api\PixelPort.Api.csproj'
$serverScript = Join-Path $root 'deploy\remote-deploy.sh'
if (-not (Test-Path -LiteralPath $api) -or -not (Test-Path -LiteralPath $serverScript)) {
    throw 'Run the deploy.ps1 from the extracted PixelPort project (deploy/remote-deploy.sh must exist).'
}

$dotnetSdks = @(& dotnet --list-sdks)
if ($LASTEXITCODE -ne 0 -or -not ($dotnetSdks | Where-Object { $_ -match '^(8|9|10)\.' })) {
    throw 'Install .NET SDK 8 or newer on Windows before deploying this .NET 8 project.'
}

$target = "${SshUser}@${ServerIp}"
$work = Join-Path ([IO.Path]::GetTempPath()) ('pixelport-' + [guid]::NewGuid().ToString('N'))
$remoteStage = '/tmp/pixelport-deploy-' + [guid]::NewGuid().ToString('N')
$app = Join-Path $work 'app'
New-Item -ItemType Directory -Path $app -Force | Out-Null

try {
    Invoke-Native 'Publish .NET 8 backend and static storefront for Ubuntu Linux x64' {
        dotnet publish $api -c Release -r linux-x64 --self-contained true -p:UseAppHost=true -o $app
    }
    if (-not (Test-Path (Join-Path $app 'PixelPort.Api')) -or
        -not (Test-Path (Join-Path $app 'wwwroot\index.html'))) {
        throw 'Expected Linux executable or storefront wwwroot files are missing from publish output.'
    }

    Copy-Item -LiteralPath $serverScript -Destination (Join-Path $work 'remote-deploy.sh')
    $archive = Join-Path $work 'pixelport.tar.gz'
    Invoke-Native 'Package published application' {
        tar -czf $archive -C $work app remote-deploy.sh
    }

    Invoke-Native 'Prepare temporary upload folder on Ubuntu' {
        ssh -o StrictHostKeyChecking=accept-new $target "umask 077; mkdir '$remoteStage'"
    }
    Invoke-Native 'Upload with SCP' {
        scp -o StrictHostKeyChecking=accept-new $archive "${target}:${remoteStage}/pixelport.tar.gz"
    }
    Invoke-Native 'Build database, run EF migrations, start systemd, route Nginx 8083' {
        ssh -tt -o StrictHostKeyChecking=accept-new $target "tar -xzf '$remoteStage/pixelport.tar.gz' -C '$remoteStage' && sudo bash '$remoteStage/remote-deploy.sh' '$remoteStage'"
    }

    $url = "http://${ServerIp}:8083/swagger/index.html"
    Write-Host "==> Check public Swagger: $url" -ForegroundColor Cyan
    try {
        $response = Invoke-WebRequest -Uri $url -UseBasicParsing -TimeoutSec 25
        if ($response.StatusCode -ne 200) { throw "HTTP $($response.StatusCode)" }
    }
    catch {
        throw "Backend passed local checks, but Windows could not reach $url. Check public firewall/routing: $($_.Exception.Message)"
    }
    Write-Host "DEPLOYED: $url" -ForegroundColor Green
}
finally {
    if (Test-Path -LiteralPath $work) {
        Remove-Item -LiteralPath $work -Recurse -Force -ErrorAction SilentlyContinue
    }
}
