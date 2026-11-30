# PixelPort - Resolve silent exit code 1 after Nginx validation

## What happened
The prior deployment already passed `Swagger UI`, `Swagger OpenAPI JSON`, `Storefront`, and `nginx -t`. Its final commands had silent failures because of `curl ... | grep ... >/dev/null` under `set -euo pipefail`.

## Fastest fix: avoid rebuilding and uploading 45 MB
Extract this ZIP into the **PixelPort project root**. On Windows PowerShell run:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\finish-deploy.ps1
```

The script uploads a tiny Bash helper to `bpjadmin@46.209.222.131` via SCP, executes it via sudo and checks the public Swagger URL from Windows. It does **not** rebuild .NET, modify PostgreSQL, create backups, stop other applications, change port 5000, or use Docker. It checks Kestrel 5010, reloads Nginx 8083, then verifies Swagger and the storefront with detailed error messages.

## For future deployments
`deploy/remote-deploy.sh` is the corrected complete script. Replace the file with the same path in your project. Then `deploy.ps1` will use this improved version for future deployments.

## If `finish-deploy.ps1` fails
Its output now includes a specific `FAIL:` line: service/health, nginx test, nginx reload, HTTP status, missing Swagger path, or public firewall. Send the last 30 lines; no new `dotnet publish` is needed to diagnose the failure.

## Scope and validation
Bash `-n` passes. Windows PowerShell syntax and end-to-end SSH/HTTP are **not** independently executed in this environment. The deployment is not claimed complete until the Windows helper reports SUCCESS.
