#!/bin/bash
# Runs inside the "db-init" container (see docker-compose.yml): creates the database and the API's login.
set -euo pipefail
export SQLCMDPASSWORD="$MSSQL_SA_PASSWORD"
/opt/mssql-tools18/bin/sqlcmd -C -S db -U sa -b \
  -v DbName="$DB_NAME" AppUser="$DB_APP_USER" AppPassword="$DB_APP_PASSWORD" \
  -i /init/db-init.sql
echo "db-init: database [$DB_NAME] and login [$DB_APP_USER] are ready"
