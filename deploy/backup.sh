#!/usr/bin/env bash
# Nightly backup (cron, set up by server-setup.sh) and before every update (deploy.sh).
# One encrypted archive per run in deploy/backups/archives:  <project>-YYYYmmdd-HHMMSS.tar.gpg
#   db.bak     full SQL Server backup of the gym database
#   data.tgz   uploaded photos, payment screenshots, Data Protection keys
#   env        deploy/.env (all the server's secrets, so a new server can be rebuilt from the archive)
# The archive is encrypted with BACKUP_PASSPHRASE. Keep that passphrase OUTSIDE the server too
# (the owner's password manager): without it the archives cannot be opened.
#   ./backup.sh               archive + copy to RCLONE_REMOTE + clean old archives
#   ./backup.sh --local-only  archive only (used by deploy.sh)
set -euo pipefail
cd "$(dirname "$(readlink -f "$0")")"
source ./lib.sh

local_only=0
[[ "${1:-}" == "--local-only" ]] && local_only=1

exec 9> .backup.lock
flock -n 9 || die "Another backup is running."

project="$(env_get COMPOSE_PROJECT_NAME)"; project="${project:-powerfitness}"
db_name="$(env_get DB_NAME)"; db_name="${db_name:-GymDb}"
passphrase="$(env_get BACKUP_PASSPHRASE)"
[[ -n "$passphrase" ]] || die "BACKUP_PASSPHRASE is empty in .env (deploy.sh fills it)."
[[ "$(health_of db)" == healthy ]] || die "The database container is not running."

stamp="$(date +%Y%m%d-%H%M%S)"
work="$(mktemp -d)"
trap 'rm -rf "$work"; rm -f backups/sql/backup-'"$stamp"'.bak' EXIT
mkdir -p backups/sql backups/archives

info "Database backup"
compose exec -T db bash -c 'SQLCMDPASSWORD="$MSSQL_SA_PASSWORD" /opt/mssql-tools18/bin/sqlcmd -C -S localhost -U sa -b -Q "$1"' _ \
  "BACKUP DATABASE [$db_name] TO DISK = N'/backups/backup-$stamp.bak' WITH INIT, CHECKSUM, STATS = 25; RESTORE VERIFYONLY FROM DISK = N'/backups/backup-$stamp.bak' WITH CHECKSUM;" \
  > "$work/sql.log" || { cat "$work/sql.log"; die "SQL backup failed."; }
mv "backups/sql/backup-$stamp.bak" "$work/db.bak"

info "Files backup"
compose exec -T api tar -C /data -czf - . > "$work/data.tgz"
cp "$ENV_FILE" "$work/env"

archive="backups/archives/$project-$stamp.tar.gpg"
tar -C "$work" -cf - db.bak data.tgz env \
  | gpg --batch --yes --quiet --pinentry-mode loopback --passphrase-fd 3 --symmetric --cipher-algo AES256 \
        -o "$archive" 3<<< "$passphrase"
chmod 600 "$archive"
ok "$(du -h "$archive" | cut -f1)  $archive"

keep_days="$(env_get BACKUP_KEEP_DAYS)"; keep_days="${keep_days:-14}"
find backups/archives -name "$project-*.tar.gpg" -mtime +"$keep_days" -delete

if (( ! local_only )); then
  remote="$(env_get RCLONE_REMOTE)"
  if [[ -n "$remote" ]]; then
    info "Copying to $remote"
    rclone copy "$archive" "$remote" --retries 5 --low-level-retries 10
    remote_keep="$(env_get BACKUP_REMOTE_KEEP_DAYS)"; remote_keep="${remote_keep:-90}"
    rclone delete "$remote" --min-age "${remote_keep}d" --include "$project-*.tar.gpg" || warn "Could not clean old copies on $remote"
    ok "Copied off the server"
  else
    warn "RCLONE_REMOTE is empty: this backup exists on this server only."
  fi
  ping_url="$(env_get BACKUP_PING_URL)"
  [[ -z "$ping_url" ]] || curl -fsS --max-time 10 --retry 3 "$ping_url" > /dev/null || warn "Ping failed"
fi
ok "Backup done"
