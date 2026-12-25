#!/usr/bin/env bash
# Import the gym's members (and their memberships and payments) from Excel or CSV.
# The files live in deploy/import/ (never in git: they hold real people's data).
#   ./import.sh --template                     import/members-template.xlsx, with this gym's plans
#   ./import.sh members.xlsx                   check only: nothing is saved, writes import/members-report.csv
#   ./import.sh members.xlsx --commit          backup, then import (refused if any row has a problem)
#   ./import.sh members.xlsx --commit --skip-errors   import the members without problems only
# Safe to run again: a phone number that is already a member is skipped.
set -euo pipefail
cd "$(dirname "$(readlink -f "$0")")"
source ./lib.sh

[[ -f "$ENV_FILE" ]] || die "No .env here: run ./deploy.sh first."
mkdir -p import
chmod 700 import

# The API image runs as an unprivileged user; this one-off command runs as root so it can write the report
# into import/ whoever owns it. It still only reaches the database and this folder.
run_api() { docker compose --env-file "$ENV_FILE" run --rm -T -u 0 -v "$PWD/import:/import" api "$@"; }

if [[ "${1:-}" == "--template" ]]; then
  run_api --import-template /import/members-template.xlsx
  ok "Template: $PWD/import/members-template.xlsx"
  exit 0
fi

[[ $# -ge 1 ]] || die "Usage: ./import.sh <file.xlsx|file.csv> [--commit] [--skip-errors]   or   ./import.sh --template"
src="$1"; shift
name="$(basename "$src")"
case "${name,,}" in *.xlsx|*.csv) ;; *) die "Only .xlsx or .csv files (save an .xls as .xlsx from Excel first)." ;; esac
if [[ -f "import/$name" && "$(readlink -f "import/$name")" == "$(readlink -f "$src" 2>/dev/null || true)" ]]; then
  :
elif [[ -f "$src" ]]; then
  cp "$src" "import/$name"
elif [[ -f "import/$src" ]]; then
  name="$src"
else
  die "File not found: $src (put it in $PWD/import/)"
fi

commit=0
for a in "$@"; do [[ "$a" == "--commit" ]] && commit=1; done

if (( commit )); then
  info "Checking the file first (nothing saved yet)..."
  set +e; run_api --import-members "/import/$name"; code=$?; set -e
  if (( code == 1 )); then die "The check failed (see above)."; fi
  if (( code == 2 )) && [[ " $* " != *" --skip-errors "* ]]; then
    die "Some rows have problems: fix them (import/${name%.*}-report.csv) or add --skip-errors."
  fi
  read -r -p "Type IMPORT to save these members to the live database: " answer
  [[ "$answer" == "IMPORT" ]] || die "Cancelled. Nothing was saved."
  info "Backup before the import..."
  ./backup.sh --local-only
fi

set +e; run_api --import-members "/import/$name" "$@"; code=$?; set -e
if (( code == 0 )); then ok "Done. Report: $PWD/import/${name%.*}-report.csv"; else warn "Finished with code $code. Report: $PWD/import/${name%.*}-report.csv"; fi
exit "$code"
