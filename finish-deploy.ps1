# Fast follow-up after a successful build/upload/migration: ONLY checks and finalizes Nginx routing.
# Run from project root after extracting this package. No .NET build, no Docker, no database changes.
[CmdletBinding()]
param(
    [string]$ServerIp = '46.209.222.131',
    [string]$SshUser = 'bpjadmin'
)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$scriptFile = Join-Path $PSScriptRoot 'deploy\finalize-deploy.sh'
if (-not (Test-Path -LiteralPath $scriptFile)) { throw "Missing $scriptFile" }
foreach ($cmd in @('ssh', 'scp')) {
    if (-not (Get-Command $cmd -ErrorAction SilentlyContinue)) { throw "Missing Windows command: $cmd" }
}
if ($ServerIp -notmatch '^[A-Za-z0-9.-]+$' -or $SshUser -notmatch '^[A-Za-z_][A-Za-z0-9_-]*$') {
    throw 'Invalid SSH username or server name.'
}
$target = "${SshUser}@${ServerIp}"
$remoteFile = '/tmp/pixelport-finalize-' + [guid]::NewGuid().ToString('N') + '.sh'
Write-Host '==> Upload small diagnostics/finalization script via SCP' -ForegroundColor Cyan
& scp -o StrictHostKeyChecking=accept-new $scriptFile "${target}:${remoteFile}"
if ($LASTEXITCODE -ne 0) { throw "SCP failed ($LASTEXITCODE)" }
Write-Host '==> Verify PixelPort and finish Nginx configuration' -ForegroundColor Cyan
& ssh -tt -o StrictHostKeyChecking=accept-new $target "sudo bash '$remoteFile'"
if ($LASTEXITCODE -ne 0) { throw "Server finalization failed ($LASTEXITCODE). Read the FAIL line above." }
$url = "http://${ServerIp}:8083/swagger/index.html"
Write-Host "==> Test public Swagger from Windows: $url" -ForegroundColor Cyan
try {
    $res = Invoke-WebRequest -UseBasicParsing -Uri $url -TimeoutSec 20
    if ($res.StatusCode -ne 200) { throw "HTTP $($res.StatusCode)" }
} catch {
    throw "Server local checks succeeded; external access failed ($($_.Exception.Message)). Verify firewall/proxy rules for 8083."
}
Write-Host "SUCCESS: $url" -ForegroundColor Green
