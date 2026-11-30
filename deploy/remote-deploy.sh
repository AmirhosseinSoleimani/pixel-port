#!/usr/bin/env bash
# Ubuntu 22.04 host. Deploy PixelPort to Kestrel 5010 and route existing public 8083 via Nginx.
set -euo pipefail
umask 077

STAGE="${1:-}"
case "$STAGE" in /tmp/pixelport-deploy-[a-f0-9]*) ;; *) echo 'Invalid deployment staging path.' >&2; exit 1;; esac
[[ "$(id -u)" -eq 0 ]] || { echo 'Run this step with sudo.' >&2; exit 1; }
[[ -f "$STAGE/app/PixelPort.Api" ]] || { echo 'Linux publish output not found.' >&2; exit 1; }
trap 'rm -rf -- "$STAGE"' EXIT

APP_ROOT=/opt/pixelport
CURRENT="$APP_ROOT/current"
NEW_DIR="$APP_ROOT/new"
DATA_ROOT=/var/lib/pixelport
ENV_ROOT=/etc/pixelport
ENV_FILE="$ENV_ROOT/pixelport.env"
SERVICE=pixelport.service
OLD_NGINX_LINK=/etc/nginx/sites-enabled/unified-user-system
NEW_NGINX_LINK=/etc/nginx/sites-enabled/pixelport-8083
NEW_NGINX_SITE=/etc/nginx/sites-available/pixelport-8083

for tool in psql pg_isready runuser openssl nginx ss curl systemctl useradd; do
    command -v "$tool" >/dev/null 2>&1 || { echo "Missing server command: $tool" >&2; exit 1; }
done
systemctl is-active --quiet nginx || { echo 'Nginx is not running.' >&2; exit 1; }
pg_isready -h 127.0.0.1 -p 5432 -q || { echo 'Native PostgreSQL is not available on 127.0.0.1:5432.' >&2; exit 1; }
runuser -u postgres -- psql -X -Atqc 'SELECT 1' postgres >/dev/null || {
    echo 'Local PostgreSQL admin access is unavailable.' >&2; exit 1;
}

# Do not override an unrelated process on our private Kestrel port.
if ss -H -ltnp '( sport = :5010 )' | grep -q .; then
    systemctl is-active --quiet "$SERVICE" || { echo 'Port 5010 belongs to another service.' >&2; exit 1; }
    main_pid="$(systemctl show -p MainPID --value "$SERVICE")"
    [[ "$main_pid" =~ ^[1-9][0-9]*$ ]] || { echo 'Cannot verify PixelPort service PID.' >&2; exit 1; }
    ss -H -ltnp '( sport = :5010 )' | grep -q "pid=${main_pid}," || {
        echo 'Port 5010 is not owned by PixelPort; refusing to replace it.' >&2; exit 1;
    }
fi

# Nginx 8083 can be reassigned only from the known unified-user-system site.
if [[ -e "$OLD_NGINX_LINK" || -L "$OLD_NGINX_LINK" ]]; then
    [[ -L "$OLD_NGINX_LINK" ]] || { echo 'Existing 8083 site is not a symlink; refusing to modify it.' >&2; exit 1; }
    [[ "$(readlink -f "$OLD_NGINX_LINK")" == /etc/nginx/sites-available/unified-user-system ]] || {
        echo 'Unexpected Nginx symlink for the current 8083 site.' >&2; exit 1;
    }
    grep -Eq 'listen[[:space:]]+8083' "$OLD_NGINX_LINK" || {
        echo 'Existing unified-user-system site no longer listens on 8083.' >&2; exit 1;
    }
fi
for site in /etc/nginx/sites-enabled/*; do
    [[ -e "$site" ]] || continue
    [[ "$site" == "$OLD_NGINX_LINK" || "$site" == "$NEW_NGINX_LINK" ]] && continue
    if grep -Eq 'listen[[:space:]]+(\[::\]:)?8083([[:space:];]|$)' "$site"; then
        echo "Another Nginx site is using 8083: $site" >&2; exit 1
    fi
done

# Native PostgreSQL with one dedicated database/role; never touch PetLife databases.
install -d -m 700 "$ENV_ROOT"
if [[ -f "$ENV_FILE" ]]; then
    DB_CONN="$(sed -n 's/^ConnectionStrings__Default="\(.*\)"$/\1/p' "$ENV_FILE")"
    [[ "$DB_CONN" == *'Database=pixelport_store;'* && "$DB_CONN" == *'Username=pixelport_app;'* ]] || {
        echo 'Existing PixelPort environment file does not match the expected dedicated database.' >&2; exit 1;
    }
    echo 'Using existing PixelPort database credentials.'
else
    role_exists="$(runuser -u postgres -- psql -X -Atqc "SELECT 1 FROM pg_roles WHERE rolname='pixelport_app'" postgres)"
    db_exists="$(runuser -u postgres -- psql -X -Atqc "SELECT 1 FROM pg_database WHERE datname='pixelport_store'" postgres)"
    if [[ -n "$role_exists" || -n "$db_exists" ]]; then
        echo 'PixelPort PostgreSQL role or database already exists without its private environment file. Refusing to reset credentials.' >&2
        exit 1
    fi
    DB_PASSWORD="$(openssl rand -hex 24)"
    runuser -u postgres -- psql -X -v ON_ERROR_STOP=1 -c "CREATE ROLE pixelport_app LOGIN PASSWORD '${DB_PASSWORD}'" postgres >/dev/null
    runuser -u postgres -- psql -X -v ON_ERROR_STOP=1 -c 'CREATE DATABASE pixelport_store OWNER pixelport_app' postgres >/dev/null
    DB_CONN="Host=127.0.0.1;Port=5432;Database=pixelport_store;Username=pixelport_app;Password=${DB_PASSWORD};Pooling=true"
    cat > "$ENV_FILE" <<ENV
ASPNETCORE_ENVIRONMENT=Production
ASPNETCORE_URLS=http://127.0.0.1:5010
ConnectionStrings__Default="${DB_CONN}"
Demo__SeedCatalog=true
Demo__ExplicitlyAllowInsecureAuth=false
ENV
    chown root:root "$ENV_FILE"
    chmod 600 "$ENV_FILE"
    echo 'Created independent native PostgreSQL database pixelport_store.'
fi

# Stable writable upload storage across deployments, with a non-root app identity.
if ! id pixelport >/dev/null 2>&1; then
    useradd --system --user-group --home-dir "$DATA_ROOT" --shell /usr/sbin/nologin pixelport
fi
install -d -o pixelport -g pixelport -m 750 "$DATA_ROOT/uploads"
install -d -m 755 "$APP_ROOT"
[[ ! -L "$CURRENT" && ! -L "$NEW_DIR" ]] || { echo 'Unexpected symlink in app directory.' >&2; exit 1; }
[[ ! -e "$NEW_DIR" ]] || { echo 'Prior incomplete /opt/pixelport/new directory found. Inspect before retrying.' >&2; exit 1; }

# No backup: stop only PixelPort itself, replace only its dedicated app directory.
# The old unified-user-system process on 5000 is NOT stopped or deleted.
if systemctl is-active --quiet "$SERVICE"; then systemctl stop "$SERVICE"; fi
mv -- "$STAGE/app" "$NEW_DIR"
chmod 755 "$NEW_DIR/PixelPort.Api"
# Persist customer uploads instead of deleting them on the next deploy.
if [[ -d "$CURRENT/wwwroot/uploads" && ! -L "$CURRENT/wwwroot/uploads" ]]; then
    cp -an "$CURRENT/wwwroot/uploads/." "$DATA_ROOT/uploads/"
    chown -R pixelport:pixelport "$DATA_ROOT/uploads"
fi
rm -rf -- "$NEW_DIR/wwwroot/uploads"
ln -s "$DATA_ROOT/uploads" "$NEW_DIR/wwwroot/uploads"
chown -R root:root "$NEW_DIR"
chmod -R a+rX "$NEW_DIR"
if [[ -d "$CURRENT" ]]; then rm -rf -- "$CURRENT"; fi
mv -- "$NEW_DIR" "$CURRENT"

cat > /etc/systemd/system/pixelport.service <<'UNIT'
[Unit]
Description=PixelPort .NET 8 Store
After=network-online.target postgresql.service
Wants=network-online.target

[Service]
Type=simple
User=pixelport
Group=pixelport
WorkingDirectory=/opt/pixelport/current
EnvironmentFile=/etc/pixelport/pixelport.env
ExecStart=/opt/pixelport/current/PixelPort.Api
Restart=on-failure
RestartSec=3
NoNewPrivileges=true

[Install]
WantedBy=multi-user.target
UNIT
chmod 644 /etc/systemd/system/pixelport.service
systemctl daemon-reload
systemctl enable pixelport.service >/dev/null
systemctl restart pixelport.service

echo 'Waiting for EF Core migration, catalog seed, and Kestrel ...'
if ! curl --fail --silent --show-error --retry 20 --retry-delay 2 --retry-connrefused \
        --max-time 5 http://127.0.0.1:5010/api/health | grep -q '"status":"ok"'; then
    echo 'PixelPort backend failed the database health check.' >&2
    journalctl -u pixelport.service -n 50 --no-pager >&2
    exit 1
fi
# Include the service error log if Swagger generation or storefront checks fail.
check_pixelport_url() {
    local description="$1" url="$2" expected="${3:-}" host="${4:-}" body
    local -a curl_args=()
    if [[ -n "$host" ]]; then curl_args=(-H "Host: $host"); fi
    if ! body="$(curl --fail --silent --show-error --max-time 10 "${curl_args[@]}" "$url")"; then
        echo "FAIL: $description ($url)" >&2
        journalctl -u pixelport.service -n 80 --no-pager >&2
        exit 1
    fi
    if [[ -n "$expected" ]] && ! grep -Fqi -- "$expected" <<< "$body"; then
        echo "FAIL: $description returned HTTP 200 but expected content was missing ($url)." >&2
        journalctl -u pixelport.service -n 80 --no-pager >&2
        exit 1
    fi
    echo "PASS: $description"
}
check_pixelport_url 'Swagger UI' 'http://127.0.0.1:5010/swagger/index.html'
check_pixelport_url 'Swagger OpenAPI JSON' 'http://127.0.0.1:5010/swagger/v1/swagger.json' 'api/products'
check_pixelport_url 'Storefront' 'http://127.0.0.1:5010/' 'pixelport'

cat > "$NEW_NGINX_SITE" <<'NGINX'
server {
    listen 8083;
    listen [::]:8083;
    server_name 46.209.222.131;
    client_max_body_size 10M;

    location / {
        proxy_pass http://127.0.0.1:5010;
        proxy_http_version 1.1;
        proxy_set_header Host $host;
        proxy_set_header X-Real-IP $remote_addr;
        proxy_set_header X-Forwarded-For $proxy_add_x_forwarded_for;
        proxy_set_header X-Forwarded-Proto $scheme;
        proxy_connect_timeout 10s;
        proxy_read_timeout 120s;
    }
}
NGINX
chmod 644 "$NEW_NGINX_SITE"

old_enabled=false
if [[ -L "$OLD_NGINX_LINK" ]]; then
    old_enabled=true
    rm -- "$OLD_NGINX_LINK"
fi
ln -sfn "$NEW_NGINX_SITE" "$NEW_NGINX_LINK"
if ! nginx -t; then
    rm -f -- "$NEW_NGINX_LINK"
    if [[ "$old_enabled" == true ]]; then
        ln -s /etc/nginx/sites-available/unified-user-system "$OLD_NGINX_LINK"
    fi
    nginx -t || true
    echo 'Nginx configuration failed validation; restored the previous active site link.' >&2
    exit 1
fi
if ! systemctl reload nginx; then
    echo 'FAIL: Nginx reload. PixelPort API is running, but Nginx did not reload.' >&2
    systemctl status nginx --no-pager --full || true
    journalctl -u nginx -n 30 --no-pager >&2 || true
    exit 1
fi
echo 'PASS: Nginx reload'
# Use the same explicit, case-insensitive HTTP/content checks through Nginx.
# The previous curl|grep pipeline exited silently with status 1.
check_pixelport_url 'Public-route Swagger UI' 'http://127.0.0.1:8083/swagger/index.html' '' '46.209.222.131'
check_pixelport_url 'Public-route Swagger OpenAPI JSON' 'http://127.0.0.1:8083/swagger/v1/swagger.json' 'api/products' '46.209.222.131'
check_pixelport_url 'Public-route Storefront' 'http://127.0.0.1:8083/' 'pixelport' '46.209.222.131'
printf '\nSUCCESS: http://46.209.222.131:8083/swagger/index.html\n'
