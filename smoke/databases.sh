#!/usr/bin/env bash
# makes the databases OldTest (old tables and the test data) and NewTest (empty) in a SQL Server container
# needs SQL_CONTAINER, SQL_LOGIN and SQL_PASSWORD, and the old scripts that the migration tests download
set -euo pipefail
cd "$(dirname "$0")/.."

run() { # database, then SQL on standard input
  docker exec -i -e SQLCMDPASSWORD="$SQL_PASSWORD" "$SQL_CONTAINER" \
    sh -c 'f=$(mktemp) && cat > "$f" && /opt/mssql-tools18/bin/sqlcmd -S localhost -U "$1" -C -b -I -f 65001 -d "$2" -i "$f" > "$f.out" || { cat "$f.out"; exit 1; }; rm -f "$f" "$f.out"' \
    sh "$SQL_LOGIN" "$1"
}

folder=$(mktemp -d)
trap 'rm -rf "$folder"' EXIT
node seed/old-database.ts "$folder"

printf 'CREATE DATABASE OldTest;\nGO\nCREATE DATABASE NewTest;\nGO\n' | run master
run OldTest < migration-tests/old-schema/BugNet.Schema.SqlDataProvider.sql
run OldTest < migration-tests/old-schema/BugNet.Data.SqlDataProvider.sql
run OldTest < "$folder/old-database.sql"
