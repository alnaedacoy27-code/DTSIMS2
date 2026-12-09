#!/usr/bin/env bash
# Starts, stops or restarts the phone app's server against the sandbox database.
#   sandbox/api.sh start | stop | restart | status
# Plain http on 127.0.0.1:5159, "Development" mode (Swagger on). The shop's installed server uses HTTPS
# with its own certificate (MobileServerSetup); that part can only be checked on the PC.
set -euo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"
ROOT="$(cd "$HERE/.." && pwd)"
MOBILE_REPO="${MOBILE_REPO:-$(cd "$ROOT/.." && pwd)/dtsim_mobile_app}"
PROJ="$MOBILE_REPO/DarwinTradingMobileAPI/DarwinTradingMobileAPI"
PORT="${API_PORT:-5159}"
LOG=/tmp/dtsims-api.log
PIDFILE=/tmp/dtsims-api.pid

stop() {
  if [ -f "$PIDFILE" ]; then kill "$(cat "$PIDFILE")" 2>/dev/null || true; rm -f "$PIDFILE"; fi
  pkill -f "DarwinTradingMobileAPI" 2>/dev/null || true
  sleep 1
}
start() {
  echo "Building the phone app's server"
  dotnet build "$PROJ" -v q -nologo > /tmp/dtsims-api-build.log 2>&1 || { tail -20 /tmp/dtsims-api-build.log; exit 1; }
  echo "Starting it on http://127.0.0.1:$PORT"
  ( cd "$PROJ"
    ASPNETCORE_ENVIRONMENT=Development \
    ASPNETCORE_URLS="http://127.0.0.1:$PORT" \
    ConnectionStrings__Dtsims2="Server=127.0.0.1;Port=3306;Database=${DB_NAME:-dtsims2_db};User ID=${DB_USER:-dtsims_sandbox};Password=${DB_PASS:-sandbox-only};" \
    Jwt__Key="sandbox-only-signing-key-0123456789abcdef" \
    Jwt__Issuer="DarwinTradingMobileAPI" \
    Jwt__Audience="DarwinTradingMobileApp" \
    nohup dotnet run --no-build --no-launch-profile > "$LOG" 2>&1 &
    echo $! > "$PIDFILE" )
  for i in $(seq 1 60); do
    [ "$(curl -s -o /dev/null -w '%{http_code}' "http://127.0.0.1:$PORT/api/diagnostics/database")" = 200 ] && { echo "Server is up"; return 0; }
    sleep 1
  done
  echo "Server did not answer; last lines of $LOG:"; tail -20 "$LOG"; exit 1
}
case "${1:-status}" in
  start) start ;;
  stop) stop ;;
  restart) stop; start ;;
  status) curl -s "http://127.0.0.1:$PORT/api/diagnostics/database" || echo "not running"; echo ;;
  *) echo "use start | stop | restart | status"; exit 2 ;;
esac
