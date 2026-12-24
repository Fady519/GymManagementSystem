#!/usr/bin/env bash
# Shared helpers for deploy.sh, backup.sh and restore.sh (sourced, not run).

ENV_FILE="${ENV_FILE:-.env}"

info() { printf '\033[1;34m==>\033[0m %s\n' "$*"; }
ok()   { printf '\033[1;32m OK\033[0m %s\n' "$*"; }
warn() { printf '\033[1;33m !!\033[0m %s\n' "$*" >&2; }
die()  { printf '\033[1;31mERR\033[0m %s\n' "$*" >&2; exit 1; }

# Value of KEY in .env (last one wins, surrounding quotes removed). Empty if missing.
env_get() {
  local line
  line="$(grep -E "^$1=" "$ENV_FILE" 2>/dev/null | tail -n 1 || true)"
  line="${line#*=}"
  line="${line%\"}"; line="${line#\"}"
  printf '%s' "$line"
}

# Sets KEY=VALUE in .env (replaces the line, or appends it). Values may contain / + = and spaces.
env_set() {
  local key="$1" value="$2" tmp
  tmp="$(mktemp)"
  awk -v k="$key" -v v="$value" 'BEGIN{done=0} $0 ~ "^"k"=" {print k"="v; done=1; next} {print} END{if(!done) print k"="v}' \
    "$ENV_FILE" > "$tmp"
  cat "$tmp" > "$ENV_FILE"   # keep the file's owner and 600 permissions
  rm -f "$tmp"
}

# Letters and digits only (safe in connection strings and SQL), with at least one upper, lower and digit.
random_password() {
  local len="${1:-32}" p=""
  while ! [[ "$p" =~ [A-Z] && "$p" =~ [a-z] && "$p" =~ [0-9] ]]; do
    p="$(openssl rand -base64 $((len * 2)) | tr -dc 'A-Za-z0-9' | head -c "$len")"
  done
  printf '%s' "$p"
}

# Long random secret (JWT signing key, backup passphrase).
random_secret() { openssl rand -base64 "${1:-48}" | tr -d '\n'; }

# Fills KEY with VALUE only when it is still empty in .env.
fill_secret() {
  if [[ -z "$(env_get "$1")" ]]; then
    env_set "$1" "$2"
    ok "generated $1"
  fi
}

compose() { docker compose --env-file "$ENV_FILE" "$@"; }

# Health status of a service's container: healthy | unhealthy | starting | none
health_of() {
  local id
  id="$(compose ps -q "$1" 2>/dev/null || true)"
  [[ -n "$id" ]] || { echo none; return; }
  docker inspect --format '{{if .State.Health}}{{.State.Health.Status}}{{else}}none{{end}}' "$id" 2>/dev/null || echo none
}

# Waits until a service reports healthy (default 240 s).
wait_healthy() {
  local service="$1" timeout="${2:-240}" waited=0 status
  while (( waited < timeout )); do
    status="$(health_of "$service")"
    [[ "$status" == healthy ]] && return 0
    [[ "$status" == unhealthy ]] && return 1
    sleep 5; waited=$((waited + 5))
  done
  return 1
}
