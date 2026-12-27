#!/usr/bin/env bash
# One-off: load developer database dumps into the TOEIC Space (main) MySQL instance.
#   import-dumps.sh <directory with identity|assessment|content|classroom|payment.sql.gz>
# Run BEFORE the services start (deploy.sh then applies the pending EF migrations on top).
set -Eeuo pipefail

DIR=${1:?usage: import-dumps.sh <dump directory>}
CONTAINER=toeicspace-main-mysql-1

for svc in IDENTITY ASSESSMENT CONTENT CLASSROOM PAYMENT NOTIFICATION; do
  name=$(echo "$svc" | tr 'A-Z' 'a-z')
  file=$DIR/$name.sql.gz
  [[ -f $file ]] || { echo "skip $name (no dump)"; continue; }
  db=$(docker exec "$CONTAINER" printenv "${svc}_DB_NAME")
  if gunzip -c "$file" | docker exec -i "$CONTAINER" sh -c \
      'MYSQL_PWD="$MYSQL_ROOT_PASSWORD" exec mysql -uroot --default-character-set=utf8mb4 "$0"' "$db"; then
    echo "imported $name -> $db"
  else
    echo "IMPORT FAILED $name" >&2
  fi
done

docker exec "$CONTAINER" sh -c 'MYSQL_PWD="$MYSQL_ROOT_PASSWORD" exec mysql -uroot -N -e "
  SELECT table_schema, COUNT(*), ROUND(SUM(data_length+index_length)/1048576,1)
  FROM information_schema.tables WHERE table_schema LIKE \"toeic%\" GROUP BY 1"'
