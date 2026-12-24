#!/usr/bin/env bash
# Restores an archive made by backup.sh: the database, the uploaded files and the keys.
#   ./restore.sh backups/archives/powerfitness-20270115-033000.tar.gpg
# On a NEW server (no deploy/.env yet) it also restores .env from the archive, then starts everything.
# It asks for the backup passphrase when .env doesn't have it.
set -euo pipefail
cd "$(dirname "$(readlink -f "$0")")"
source ./lib.sh

archive="${1:-}"
[[ -f "$archive" ]] || die "Usage: ./restore.sh <archive.tar.gpg>  (list: ls backups/archives)"
archive="$(readlink -f "$archive")"

passphrase=""
[[ -f "$ENV_FILE" ]] && passphrase="$(env_get BACKUP_PASSPHRASE)"
if [[ -z "$passphrase" ]]; then
  read -r -s -p "Backup passphrase: " passphrase; echo
fi

work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
gpg --batch --quiet --pinentry-mode loopback --passphrase-fd 3 -d "$archive" 3<<< "$passphrase" \
  | tar -C "$work" -xf - || die "Could not open the archive (wrong passphrase?)."
ok "Archive opened"

if [[ ! -f "$ENV_FILE" ]]; then
  cp "$work/env" "$ENV_FILE"; chmod 600 "$ENV_FILE"
  ok "Restored deploy/.env from the archive"
fi
db_name="$(env_get DB_NAME)"; db_name="${db_name:-GymDb}"

echo
warn "This REPLACES the current database [$db_name] and all uploaded files with the archive's copy."
read -r -p "Type RESTORE to continue: " answer
[[ "$answer" == RESTORE ]] || die "Cancelled."

if [[ "$(health_of db)" == healthy ]]; then
  info "Safety backup of the current state first"
  ./backup.sh --local-only || warn "Safety backup failed - continuing"
fi

info "Stopping the website and the API"
compose stop web api > /dev/null 2>&1 || true
compose up -d db
wait_healthy db 180 || die "The database did not start."

info "Restoring the database"
mkdir -p backups/sql
cp "$work/db.bak" backups/sql/restore.bak
chown 10001:0 backups/sql/restore.bak 2> /dev/null || chmod 644 backups/sql/restore.bak
compose exec -T db bash -c 'SQLCMDPASSWORD="$MSSQL_SA_PASSWORD" /opt/mssql-tools18/bin/sqlcmd -C -S localhost -U sa -b -Q "$1"' _ \
  "IF DB_ID(N'$db_name') IS NOT NULL ALTER DATABASE [$db_name] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; RESTORE DATABASE [$db_name] FROM DISK = N'/backups/restore.bak' WITH REPLACE, CHECKSUM, STATS = 25; ALTER DATABASE [$db_name] SET MULTI_USER;"
rm -f backups/sql/restore.bak
ok "Database restored"

info "Restoring the files"
compose run --rm --no-deps -T --entrypoint sh api -c 'find /data -mindepth 1 -delete && tar -C /data -xzf -' < "$work/data.tgz"
ok "Files restored"

info "Starting everything (db-init re-links the API's database login)"
./deploy.sh --no-pull
