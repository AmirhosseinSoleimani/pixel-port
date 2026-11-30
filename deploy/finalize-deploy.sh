#!/usr/bin/env bash
# Diagnose/finalize existing PixelPort deployment without .NET publish, DB changes or Docker.
set -Eeuo pipefail
umask 077
[[ "$(id -u)" -eq 0 ]] || { echo 'ERROR: run with sudo.' >&2; exit 1; }
SERVICE=pixelport.service
SITE=/etc/nginx/sites-available/pixelport-8083
NEW_LINK=/etc/nginx/sites-enabled/pixelport-8083
OLD_LINK=/etc/nginx/sites-enabled/unified-user-system
HOST=46.209.222.131
TEMP_DIR="$(mktemp -d /tmp/pixelport-verify-XXXXXXXX)"
cleanup() {
    rm -rf -- "$TEMP_DIR"
    # The Windows helper uploads only this temporary script, not application files.
    case "$0" in /tmp/pixelport-finalize-*.sh) rm -f -- "$0";; esac
}
trap cleanup EXIT

check_url() {
    local label="$1" url="$2" expected="${3:-}" is_nginx="${4:-false}"
    local response="$TEMP_DIR/response" code
    local -a args=()
    [[ "$is_nginx" != true ]] || args=(-H "Host: $HOST")
    if ! code="$(curl --silent --show-error --retry 3 --retry-delay 1 --retry-connrefused \
        --connect-timeout 3 --max-time 15 -o "$response" -w '%{http_code}' "${args[@]}" "$url")"; then
        echo "FAIL: $label could not connect: $url" >&2
        return 1
    fi
    if [[ "$code" != 200 ]]; then
        echo "FAIL: $label returned HTTP $code ($url)" >&2
        head -c 600 "$response" >&2 || true
        printf '\n' >&2
        return 1
    fi
    if [[ -n "$expected" ]] && ! grep -Fqi -- "$expected" "$response"; then
        echo "FAIL: $label is HTTP 200, but expected text '$expected' was not found." >&2
        echo 'First 500 bytes of response:' >&2
        head -c 500 "$response" >&2 || true
        printf '\n' >&2
        return 1
    fi
    echo "PASS: $label (HTTP $code)"
}

echo '==> PixelPort service'
if ! systemctl is-active --quiet "$SERVICE"; then
    echo 'FAIL: PixelPort service is not active.' >&2
    systemctl status "$SERVICE" --full --no-pager >&2 || true
    journalctl -u "$SERVICE" -n 50 --no-pager >&2 || true
    exit 1
fi
echo 'PASS: pixelport.service is active'
check_url 'Kestrel health / PostgreSQL' 'http://127.0.0.1:5010/api/health' '"status":"ok"' || {
    journalctl -u "$SERVICE" -n 40 --no-pager >&2 || true
    exit 1
}
check_url 'Kestrel Swagger JSON' 'http://127.0.0.1:5010/swagger/v1/swagger.json' 'api/products' || {
    journalctl -u "$SERVICE" -n 40 --no-pager >&2 || true
    exit 1
}

[[ -f "$SITE" ]] || { echo "FAIL: expected Nginx site is missing: $SITE" >&2; exit 1; }
old_enabled=false
new_created=false
for other_site in /etc/nginx/sites-enabled/*; do
    [[ -e "$other_site" ]] || continue
    [[ "$other_site" == "$OLD_LINK" || "$other_site" == "$NEW_LINK" ]] && continue
    if grep -Eq 'listen[[:space:]]+(\[::\]:)?8083([[:space:];]|$)' "$other_site"; then
        echo "FAIL: another enabled site already owns 8083: $other_site" >&2
        exit 1
    fi
done
if [[ -e "$OLD_LINK" || -L "$OLD_LINK" ]]; then
    [[ -L "$OLD_LINK" ]] && [[ "$(readlink -f "$OLD_LINK")" == '/etc/nginx/sites-available/unified-user-system' ]] || {
        echo 'FAIL: old Nginx site is not the known unified-user-system symlink; refusing to change it.' >&2; exit 1;
    }
    echo '==> Switch the known old 8083 symlink to PixelPort'
    old_enabled=true
    rm -- "$OLD_LINK"
fi
if [[ -L "$NEW_LINK" ]]; then
    [[ "$(readlink -f "$NEW_LINK")" == "$SITE" ]] || {
        echo 'FAIL: Nginx PixelPort symlink points to an unexpected site.' >&2; exit 1;
    }
elif [[ -e "$NEW_LINK" ]]; then
    echo 'FAIL: Nginx PixelPort enabled path exists but is not a symlink.' >&2
    exit 1
else
    ln -s "$SITE" "$NEW_LINK"
    new_created=true
fi

if ! nginx -t; then
    if [[ "$new_created" == true ]]; then rm -f -- "$NEW_LINK"; fi
    if [[ "$old_enabled" == true ]]; then
        ln -s /etc/nginx/sites-available/unified-user-system "$OLD_LINK"
    fi
    echo 'FAIL: nginx -t rejected the active configuration. The prior 8083 link was restored when applicable.' >&2
    exit 1
fi
echo 'PASS: nginx -t'
if ! systemctl reload nginx; then
    echo 'FAIL: systemctl reload nginx.' >&2
    systemctl status nginx --full --no-pager >&2 || true
    journalctl -u nginx -n 40 --no-pager >&2 || true
    exit 1
fi
echo 'PASS: nginx reload'
if ! check_url 'Nginx Swagger UI' 'http://127.0.0.1:8083/swagger/index.html' '' true; then
    echo 'Inspect: sudo nginx -T and sudo ss -lntp for port 8083.' >&2
    exit 1
fi
if ! check_url 'Nginx Swagger JSON' 'http://127.0.0.1:8083/swagger/v1/swagger.json' 'api/products' true; then
    echo 'Inspect: sudo nginx -T and sudo ss -lntp for port 8083.' >&2
    exit 1
fi
check_url 'Nginx storefront' 'http://127.0.0.1:8083/' 'pixelport' true
printf '\nSUCCESS (server checks): http://%s:8083/swagger/index.html\n' "$HOST"
