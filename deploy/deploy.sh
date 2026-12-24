#!/usr/bin/env bash
# First installation AND every update of the gym's server.
#   ./deploy.sh              pull the latest code, back up, build, start, check
#   ./deploy.sh --no-pull    same, with the code already on the server
#   ./deploy.sh --rollback   start the previous version again (no build; see deploy/README.md first)
set -euo pipefail
cd "$(dirname "$(readlink -f "$0")")"
source ./lib.sh

pull=1; rollback=0
for arg in "$@"; do
  case "$arg" in
    --no-pull) pull=0 ;;
    --rollback) rollback=1; pull=0 ;;
    *) die "unknown option $arg" ;;
  esac
done

command -v docker > /dev/null || die "Docker is not installed. Run server-setup.sh first."

# ---- 1. Settings ----
if [[ ! -f "$ENV_FILE" ]]; then
  cp .env.example "$ENV_FILE"; chmod 600 "$ENV_FILE"
  info "Created deploy/.env. Fill in SITE_DOMAIN, GYM_NAME and SUPERADMIN_EMAIL, then run ./deploy.sh again."
  exit 1
fi
chmod 600 "$ENV_FILE"

domain="$(env_get SITE_DOMAIN)"
[[ -n "$domain" && "$domain" != "gym.example.com" ]] || die "Set SITE_DOMAIN in deploy/.env first."

fill_secret SQL_SA_PASSWORD "$(random_password 32)"
fill_secret DB_APP_PASSWORD "$(random_password 32)"
fill_secret JWT_KEY "$(random_secret 64)"
fill_secret BACKUP_PASSPHRASE "$(random_secret 32)"

# The owner's first login: generated once, printed once, then removed from .env (see the end).
new_admin_password=""
if [[ -n "$(env_get SUPERADMIN_EMAIL)" && ! -f .superadmin-created && -z "$(env_get SUPERADMIN_PASSWORD)" ]]; then
  new_admin_password="$(random_password 16)"
  env_set SUPERADMIN_PASSWORD "$new_admin_password"
fi

mkdir -p backups/sql backups/archives
chown 10001:0 backups/sql 2> /dev/null || chmod 777 backups/sql   # SQL Server runs as user 10001

# ---- 2. Code version ----
history_file=.deploy-history
if (( rollback )); then
  if [[ ! -f "$history_file" ]] || (( $(wc -l < "$history_file") < 2 )); then
    die "No previous version to roll back to."
  fi
  APP_VERSION="$(tail -n 2 "$history_file" | head -n 1)"
  warn "Rolling back to $APP_VERSION. Database changes made by the newer version stay (restore a backup if needed)."
else
  if (( pull )) && git -C .. rev-parse --git-dir > /dev/null 2>&1; then
    info "Getting the latest code"
    git -C .. pull --ff-only
  fi
  APP_VERSION="$(git -C .. rev-parse --short HEAD 2> /dev/null || date +%Y%m%d%H%M)"
fi
export APP_VERSION
info "Version $APP_VERSION"

# ---- 3. Backup before touching anything (skipped on the very first install) ----
if [[ "$(health_of db)" == healthy ]]; then
  info "Backing up before the update"
  ./backup.sh --local-only
fi

# ---- 4. Build and start ----
if (( ! rollback )); then
  info "Building (the first build takes a few minutes)"
  compose build --pull
fi
info "Starting"
compose up -d --remove-orphans

info "Waiting for the API (it applies database updates on start)"
if ! wait_healthy api 300; then
  compose logs --tail 80 api
  die "The API did not become healthy. The log is above; the previous data is in backups/archives."
fi
ok "API healthy"
wait_healthy web 120 || { compose logs --tail 60 web; die "The website did not become healthy."; }
ok "Website healthy"

(( rollback )) || echo "$APP_VERSION" >> "$history_file"

# ---- 5. First SuperAdmin ----
if [[ -n "$new_admin_password" ]]; then
  if grep -q "SuperAdmin .* created" <<< "$(compose logs api 2>&1)"; then
    touch .superadmin-created
    env_set SUPERADMIN_PASSWORD ""
    echo
    ok "Owner account created - write this down now, it is shown only once:"
    echo "     https://$domain/login"
    echo "     $(env_get SUPERADMIN_EMAIL)  /  $new_admin_password"
    echo "     Change it after the first login."
    echo
  else
    warn "The SuperAdmin was not created (see: docker compose logs api | grep -i superadmin)."
  fi
fi

# ---- 6. From the outside ----
if curl -fsS --max-time 15 "https://$domain/health" > /dev/null 2>&1; then
  ok "https://$domain is live"
else
  warn "https://$domain/health did not answer yet. If the domain was just pointed here, wait a few minutes for DNS and the certificate."
fi

docker image prune -f > /dev/null 2>&1 || true
ok "Done"
