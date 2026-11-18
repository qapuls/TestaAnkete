#!/usr/bin/env bash
# ExamDesk server installer for Ubuntu Server 22.04 / 24.04 (x64).
#
#   sudo bash install.sh                         # school network / ZeroTier: own HTTPS certificate on port 443
#   sudo bash install.sh --zerotier <networkId>  # also joins the ZeroTier network and accepts students only through it
#   sudo bash install.sh --domain exam.school.lv --email it@school.lv   # public domain with a Let's Encrypt certificate
#
# Running it again updates the program and keeps the database, passwords and keys.
set -euo pipefail

APP_DIR=/opt/examdesk
ETC_DIR=/etc/examdesk
ENV_FILE=$ETC_DIR/examdesk.env
TLS_DIR=$ETC_DIR/tls
BACKUP_DIR=/var/backups/examdesk
PORT=443
DOMAIN=""
EMAIL=""
ZT_NETWORK=""
SRC_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"

while [[ $# -gt 0 ]]; do
  case "$1" in
    --domain) DOMAIN="$2"; shift 2 ;;
    --email) EMAIL="$2"; shift 2 ;;
    --zerotier) ZT_NETWORK="$2"; shift 2 ;;
    --port) PORT="$2"; shift 2 ;;
    -h|--help) sed -n '2,9p' "$0"; exit 0 ;;
    *) echo "Unknown option: $1"; exit 1 ;;
  esac
done

say()  { printf '\n\033[1;34m==> %s\033[0m\n' "$*"; }
fail() { printf '\n\033[1;31mERROR: %s\033[0m\n' "$*"; exit 1; }

[[ $EUID -eq 0 ]] || fail "Run with sudo: sudo bash install.sh"
[[ -x "$SRC_DIR/app/ExamDesk.Server" ]] || [[ -f "$SRC_DIR/app/ExamDesk.Server" ]] || fail "app/ExamDesk.Server not found next to install.sh"
. /etc/os-release
[[ "${ID:-}" == "ubuntu" ]] || echo "Warning: tested on Ubuntu; this is ${PRETTY_NAME:-unknown}."

UPGRADE=0
[[ -f $ENV_FILE ]] && UPGRADE=1

# Random secret that also satisfies the ExamDesk password policy (upper, lower, digit, special, >= 12 chars).
random_password() {
  local core
  core=$(openssl rand -base64 33 | tr -dc 'A-Za-z0-9' | cut -c1-16)
  printf 'Ex#7%s' "$core"
}

say "System packages"
export DEBIAN_FRONTEND=noninteractive
apt-get update -qq
apt-get install -y -qq postgresql openssl curl ufw libicu-dev unattended-upgrades fail2ban >/dev/null
# Security updates are installed automatically.
dpkg-reconfigure -f noninteractive unattended-upgrades >/dev/null 2>&1 || true

say "Service account and folders"
id examdesk >/dev/null 2>&1 || useradd --system --home-dir /var/lib/examdesk --shell /usr/sbin/nologin examdesk
install -d -m 755 -o root -g root "$APP_DIR"
install -d -m 750 -o root -g examdesk "$ETC_DIR"
install -d -m 750 -o root -g examdesk "$TLS_DIR"
install -d -m 700 -o root -g root "$BACKUP_DIR"

say "Program files"
systemctl stop examdesk 2>/dev/null || true
rm -rf "$APP_DIR.new"
cp -a "$SRC_DIR/app" "$APP_DIR.new"
rm -rf "$APP_DIR.old"
[[ -d $APP_DIR ]] && mv "$APP_DIR" "$APP_DIR.old"
mv "$APP_DIR.new" "$APP_DIR"
chown -R root:root "$APP_DIR"
chmod -R a+rX,go-w "$APP_DIR"
chmod 755 "$APP_DIR/ExamDesk.Server"
install -m 750 -o root -g root "$SRC_DIR/examdesk-ctl" /usr/local/sbin/examdesk-ctl

if [[ $UPGRADE -eq 0 ]]; then
  say "PostgreSQL database"
  DB_PASSWORD=$(openssl rand -hex 24)
  sudo -u postgres psql -q -v ON_ERROR_STOP=1 <<SQL
DO \$\$ BEGIN
  IF NOT EXISTS (SELECT FROM pg_roles WHERE rolname = 'examdesk') THEN CREATE ROLE examdesk LOGIN; END IF;
END \$\$;
ALTER ROLE examdesk WITH LOGIN PASSWORD '$DB_PASSWORD' NOSUPERUSER NOCREATEDB NOCREATEROLE;
SQL
  if ! sudo -u postgres psql -tAc "SELECT 1 FROM pg_database WHERE datname = 'examdesk'" | grep -q 1; then
    sudo -u postgres createdb -O examdesk -E UTF8 examdesk
  fi
  # Nobody else may connect to this database; PostgreSQL itself listens only on localhost (Ubuntu default).
  sudo -u postgres psql -q -c "REVOKE ALL ON DATABASE examdesk FROM PUBLIC;"

  say "Secrets"
  DATA_KEY=$(openssl rand -base64 32)
  ADMIN_PASSWORD=$(random_password)
  umask 077
  openssl rand -base64 48 > "$ETC_DIR/backup.key"
  chmod 600 "$ETC_DIR/backup.key"
  cat > "$ENV_FILE" <<ENV
ASPNETCORE_ENVIRONMENT=Production
DOTNET_PRINT_TELEMETRY_MESSAGE=false
ConnectionStrings__ExamDesk=Host=127.0.0.1;Port=5432;Database=examdesk;Username=examdesk;Password=$DB_PASSWORD;Maximum Pool Size=200
Security__DataKey=$DATA_KEY
Bootstrap__AdminUsername=admin
Bootstrap__AdminPassword=$ADMIN_PASSWORD
ENV
  chmod 600 "$ENV_FILE"
  umask 022
else
  say "Update: database, passwords and keys are kept"
fi

# HTTPS endpoint: own certificate (school network / ZeroTier) or Let's Encrypt behind nginx (public domain)
sed -i '/^Kestrel__Endpoints__Https__/d' "$ENV_FILE"
if [[ -z $DOMAIN ]]; then
  if [[ ! -f $TLS_DIR/cert.pem ]]; then
    say "Own HTTPS certificate"
    SAN="DNS:$(hostname),DNS:localhost,IP:127.0.0.1"
    for ip in $(hostname -I); do [[ $ip == *:* ]] || SAN="$SAN,IP:$ip"; done
    openssl req -x509 -newkey ec -pkeyopt ec_paramgen_curve:P-256 -sha256 -days 3650 -nodes \
      -keyout "$TLS_DIR/key.pem" -out "$TLS_DIR/cert.pem" -subj "/CN=ExamDesk $(hostname)" \
      -addext "subjectAltName=$SAN" -addext "keyUsage=digitalSignature" -addext "extendedKeyUsage=serverAuth" 2>/dev/null
  fi
  chown root:examdesk "$TLS_DIR/cert.pem" "$TLS_DIR/key.pem"
  chmod 644 "$TLS_DIR/cert.pem"; chmod 640 "$TLS_DIR/key.pem"
  cat >> "$ENV_FILE" <<ENV
Kestrel__Endpoints__Https__Url=https://0.0.0.0:$PORT
Kestrel__Endpoints__Https__Certificate__Path=$TLS_DIR/cert.pem
Kestrel__Endpoints__Https__Certificate__KeyPath=$TLS_DIR/key.pem
ENV
fi

say "systemd service and daily encrypted backup"
install -m 644 "$SRC_DIR/examdesk.service" /etc/systemd/system/examdesk.service
install -m 644 "$SRC_DIR/examdesk-backup.service" /etc/systemd/system/examdesk-backup.service
install -m 644 "$SRC_DIR/examdesk-backup.timer" /etc/systemd/system/examdesk-backup.timer
systemctl daemon-reload
systemctl enable --now examdesk >/dev/null
systemctl enable --now examdesk-backup.timer >/dev/null

say "Waiting for the server to start"
ok=0
for _ in $(seq 1 30); do
  if curl -fsk "https://127.0.0.1:$PORT/api/v1/health" >/dev/null 2>&1 || curl -fs -H 'X-Forwarded-Proto: https' http://127.0.0.1:5080/api/v1/health >/dev/null 2>&1; then ok=1; break; fi
  sleep 1
done
[[ $ok -eq 1 ]] || fail "The server did not start. See: journalctl -u examdesk -n 50"
# The first administrator now exists; the temporary password is not needed in the file any more.
sed -i '/^Bootstrap__AdminPassword=/d' "$ENV_FILE"

if [[ -n $DOMAIN ]]; then
  say "nginx + Let's Encrypt for $DOMAIN"
  apt-get install -y -qq nginx certbot python3-certbot-nginx >/dev/null
  cat > /etc/nginx/sites-available/examdesk <<NGINX
server {
    listen 80;
    server_name $DOMAIN;
    client_max_body_size 30m;
    location / {
        proxy_pass http://127.0.0.1:5080;
        proxy_set_header Host \$host;
        proxy_set_header X-Forwarded-For \$proxy_add_x_forwarded_for;
        proxy_set_header X-Forwarded-Proto \$scheme;
    }
}
NGINX
  ln -sf /etc/nginx/sites-available/examdesk /etc/nginx/sites-enabled/examdesk
  rm -f /etc/nginx/sites-enabled/default
  nginx -t && systemctl reload nginx
  certbot --nginx -d "$DOMAIN" --redirect --non-interactive --agree-tos ${EMAIL:+-m "$EMAIL"} ${EMAIL:---register-unsafely-without-email}
fi

ZT_IF=""
if [[ -n $ZT_NETWORK ]]; then
  say "ZeroTier network $ZT_NETWORK"
  if ! command -v zerotier-cli >/dev/null; then
    # Official ZeroTier installer (adds their signed apt repository).
    curl -fsSL https://install.zerotier.com | bash
  fi
  zerotier-cli join "$ZT_NETWORK" >/dev/null
  echo "Authorize this server in ZeroTier Central (my.zerotier.com), node ID: $(zerotier-cli info | awk '{print $3}')"
  for _ in $(seq 1 90); do
    ZT_IF=$(ip -o link show | awk -F': ' '$2 ~ /^zt/ && !f {print $2; f=1}')
    [[ -n $ZT_IF ]] && ip -4 -o addr show dev "$ZT_IF" | grep inet >/dev/null && break
    sleep 2
  done
fi

say "Firewall"
ufw default deny incoming >/dev/null
ufw default allow outgoing >/dev/null
ufw allow OpenSSH >/dev/null
if [[ -n $DOMAIN ]]; then
  ufw allow 80,443/tcp >/dev/null
elif [[ -n $ZT_IF ]]; then
  ufw allow in on "$ZT_IF" to any port "$PORT" proto tcp >/dev/null     # students reach the server only through ZeroTier
else
  ufw allow "$PORT"/tcp >/dev/null
fi
[[ -n $ZT_NETWORK ]] && ufw allow 9993/udp >/dev/null
ufw --force enable >/dev/null

echo
echo "================================================================"
echo " ExamDesk server is running."
echo "================================================================"
if [[ -n $DOMAIN ]]; then
  echo " Address in the ExamDesk app:   https://$DOMAIN"
else
  echo " Address in the ExamDesk app:   https://<server IP>:$PORT  (port 443 can be left out)"
  for ip in $(hostname -I); do [[ $ip == *:* ]] || echo "                                https://$ip"; done
  echo
  echo " Certificate fingerprint (compare it in the app when connecting the first time):"
  echo "   $(openssl x509 -in "$TLS_DIR/cert.pem" -noout -fingerprint -sha256 | cut -d= -f2)"
fi
if [[ $UPGRADE -eq 0 ]]; then
  echo
  echo " First administrator:  admin"
  echo " Temporary password:   $ADMIN_PASSWORD"
  echo " (shown only now; the password must be changed at the first sign-in)"
  echo
  echo " KEEP A COPY of these two files somewhere safe (not on this server):"
  echo "   $ENV_FILE   - database password and the key for encrypted fields"
  echo "   $ETC_DIR/backup.key  - key needed to restore the encrypted backups"
fi
echo
echo " Useful commands:  sudo examdesk-ctl status | fingerprint | backup | list-backups | restore <file> | logs"
echo "================================================================"
