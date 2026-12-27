#!/usr/bin/env bash
# Nightly logical backup of the six TOEIC Space (main) databases (cron: /etc/cron.d/toeicspace-main-backup).
# Output: /var/backups/toeicspace-main/<UTC timestamp>/<service>.sql.gz (+ a copy of .env, needed to restore),
# 14-day retention. Restore: see /opt/toeicspace-main/README.md.
set -Eeuo pipefail

CONTAINER=toeicspace-main-mysql-1
DEST_ROOT=/var/backups/toeicspace-main
RETENTION_DAYS=${RETENTION_DAYS:-14}
STAMP=$(date -u +%Y%m%dT%H%M%SZ)
DEST=$DEST_ROOT/$STAMP

umask 077
mkdir -p "$DEST"
chmod 700 "$DEST_ROOT"

status=0
for svc in IDENTITY ASSESSMENT CONTENT CLASSROOM PAYMENT NOTIFICATION; do
  name=$(echo "$svc" | tr 'A-Z' 'a-z')
  db=$(docker exec "$CONTAINER" printenv "${svc}_DB_NAME") || { echo "$name: $CONTAINER not running" >&2; status=1; continue; }
  if docker exec "$CONTAINER" sh -c 'MYSQL_PWD="$MYSQL_ROOT_PASSWORD" exec mysqldump -uroot \
        --single-transaction --quick --routines --triggers --events --set-gtid-purged=OFF \
        --no-tablespaces --hex-blob --default-character-set=utf8mb4 "$0"' "$db" \
      | gzip -6 > "$DEST/$name.sql.gz.part" && [[ ${PIPESTATUS[0]} -eq 0 ]]; then
    mv "$DEST/$name.sql.gz.part" "$DEST/$name.sql.gz"
    echo "$(date -u +%FT%TZ) $name: $(du -h "$DEST/$name.sql.gz" | cut -f1)"
  else
    echo "$(date -u +%FT%TZ) $name: dump FAILED" >&2; rm -f "$DEST/$name.sql.gz.part"; status=1
  fi
done
cp -p /opt/toeicspace-main/.env "$DEST/env.backup"

find "$DEST_ROOT" -mindepth 1 -maxdepth 1 -type d -mtime +"$RETENTION_DAYS" -exec rm -rf {} +
exit $status
