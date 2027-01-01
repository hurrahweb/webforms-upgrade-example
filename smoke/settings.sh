#!/usr/bin/env bash
# sets the address and the mail server of NewTest for the checks in Chrome, and turns registration on
# needs SQL_CONTAINER, SQL_LOGIN and SQL_PASSWORD
set -euo pipefail
docker exec -i -e SQLCMDPASSWORD="$SQL_PASSWORD" "$SQL_CONTAINER" \
  /opt/mssql-tools18/bin/sqlcmd -S localhost -U "$SQL_LOGIN" -C -b -d NewTest -i /dev/stdin <<SQL
DELETE dbo.Settings WHERE Name IN ('DefaultUrl', 'SMTPServer', 'SMTPPort', 'SMTPUseSSL', 'SMTPAuthentication', 'HostEmailAddress', 'UserRegistration');
INSERT dbo.Settings (Name, Value) VALUES ('DefaultUrl', '${APP_URL:-http://127.0.0.1:5000}/'), ('SMTPServer', '127.0.0.1'), ('SMTPPort', '${MAIL_PORT:-2525}'),
    ('SMTPUseSSL', 'False'), ('SMTPAuthentication', 'False'), ('HostEmailAddress', 'tracker@example.com'), ('UserRegistration', '2');
SQL
