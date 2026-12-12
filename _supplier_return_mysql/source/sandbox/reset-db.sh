#!/usr/bin/env bash
# Builds the sandbox database dtsims2_db from scratch (everything in it is thrown away first).
#
#   ./reset-db.sh                         table structure + made-up test data (the default; safe to share)
#   ./reset-db.sh --from-backup FILE.sql  a DTSIMS2 backup file instead of the test data (real records:
#                                         keep it inside this sandbox, never commit or publish it)
#
# Order: v10 structure -> the repo's own upgrade scripts (Database/12_*.sql, 13_*.sql) -> live-refresh
# triggers -> test data. So a new Database/NN_*.sql script is picked up here by itself.
set -euo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"
ROOT="$(cd "$HERE/.." && pwd)"
DB="${DB_NAME:-dtsims2_db}"
DB_USER="${DB_USER:-dtsims_sandbox}"
DB_PASS="${DB_PASS:-sandbox-only}"
BACKUP=""
if [ "${1:-}" = "--from-backup" ]; then BACKUP="${2:?give the backup file}"; fi

MYSQL=(mysql --default-character-set=utf8mb4)
"${MYSQL[@]}" -e "DROP DATABASE IF EXISTS \`$DB\`; CREATE DATABASE \`$DB\` CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_ai_ci;"

if [ -n "$BACKUP" ]; then
  echo "Loading backup $BACKUP (real records: keep them in this sandbox)"
  "${MYSQL[@]}" "$DB" < "$BACKUP"
else
  echo "Loading table structure (v10)"
  "${MYSQL[@]}" "$DB" < "$HERE/db/00_schema_v10.sql"
fi

# the upgrade scripts the shop runs by hand, newer than the starting version, in order
start=$("${MYSQL[@]}" -N "$DB" -e "SELECT MAX(version) FROM schema_version")
for f in "$ROOT"/Database/[0-9][0-9]_*.sql; do
  n=$(grep -oE "INSERT IGNORE INTO \`?schema_version\`? \([^)]*\) VALUES \(([0-9]+)" "$f" | grep -oE '[0-9]+$' | tail -1 || true)
  [ -n "$n" ] && [ "$n" -gt "$start" ] || continue
  echo "Applying $(basename "$f") (version $n)"
  "${MYSQL[@]}" "$DB" < "$f" > /dev/null
done

if [ -z "$BACKUP" ]; then
  echo "Adding live-refresh triggers and made-up test data"
  "${MYSQL[@]}" "$DB" < "$HERE/db/30_triggers.sql"
  "${MYSQL[@]}" "$DB" < "$HERE/db/40_seed.sql"
fi

"${MYSQL[@]}" -e "CREATE USER IF NOT EXISTS '$DB_USER'@'localhost' IDENTIFIED BY '$DB_PASS';
  CREATE USER IF NOT EXISTS '$DB_USER'@'127.0.0.1' IDENTIFIED BY '$DB_PASS';
  GRANT SELECT, INSERT, UPDATE, DELETE, CREATE, ALTER, INDEX, DROP, REFERENCES, LOCK TABLES ON \`$DB\`.* TO '$DB_USER'@'localhost';
  GRANT SELECT, INSERT, UPDATE, DELETE, CREATE, ALTER, INDEX, DROP, REFERENCES, LOCK TABLES ON \`$DB\`.* TO '$DB_USER'@'127.0.0.1';
  FLUSH PRIVILEGES;"

want=$(grep -oE 'RequiredSchemaVersion As Integer = [0-9]+' "$ROOT/Modules/Db.vb" | grep -oE '[0-9]+$')
now=$("${MYSQL[@]}" -N "$DB" -e "SELECT MAX(version) FROM schema_version")
echo "Database $DB is at schema version $now (the desktop app needs $want)"
[ "$now" = "$want" ] || { echo "WARNING: versions differ: a Database/NN_*.sql script may be missing"; exit 1; }
