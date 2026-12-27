#!/bin/bash
# First start only (empty data dir): one database and one least-privilege user per service.
set -euo pipefail

sql=""
for svc in IDENTITY ASSESSMENT CLASSROOM CONTENT PAYMENT NOTIFICATION; do
  name_var=${svc}_DB_NAME; user_var=${svc}_DB_USER; pass_var=${svc}_DB_PASSWORD
  name=${!name_var}; user=${!user_var}; pass=${!pass_var}
  [[ $name =~ ^[A-Za-z0-9_]+$ && $user =~ ^[A-Za-z0-9_]+$ && $pass =~ ^[A-Za-z0-9]+$ ]] \
    || { echo "init-databases: unsafe $svc database settings" >&2; exit 1; }
  sql+="CREATE DATABASE IF NOT EXISTS \`$name\` CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_ai_ci;"
  sql+="CREATE USER IF NOT EXISTS '$user'@'%' IDENTIFIED BY '$pass';"
  sql+="GRANT ALL PRIVILEGES ON \`$name\`.* TO '$user'@'%';"
done
MYSQL_PWD="$MYSQL_ROOT_PASSWORD" mysql --protocol=socket -uroot -e "$sql FLUSH PRIVILEGES;"
echo "init-databases: created six service databases"
