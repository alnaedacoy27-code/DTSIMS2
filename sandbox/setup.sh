#!/usr/bin/env bash
# One command to (re)create the DTSIMS2 test sandbox in a fresh Linux cloud container (Ubuntu 24.04):
#   MySQL 8 with the shop's database structure and made-up test data, the phone app's server running
#   against it on http://127.0.0.1:5159, and the tools for the desktop, server and Flutter tests.
#
#   sandbox/setup.sh               install what is missing, rebuild the database, start the server
#   sandbox/setup.sh --no-install  skip installing (tools already there)
#   sandbox/setup.sh --no-api      do not start the phone app's server
#
# Expects the phone app repo next to this one (../dtsim_mobile_app), or set MOBILE_REPO.
# Then run sandbox/run-tests.sh. Everything here is for testing only: the passwords below are not secrets.
set -euo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"
ROOT="$(cd "$HERE/.." && pwd)"
MOBILE_REPO="${MOBILE_REPO:-$(cd "$ROOT/.." && pwd)/dtsim_mobile_app}"
FLUTTER_VERSION="${FLUTTER_VERSION:-3.50.2}"
FLUTTER_HOME="${FLUTTER_HOME:-/opt/flutter}"
INSTALL=1; API=1
for a in "$@"; do
  case "$a" in
    --no-install) INSTALL=0 ;;
    --no-api) API=0 ;;
    *) echo "unknown option $a"; exit 2 ;;
  esac
done
SUDO=""; [ "$(id -u)" -eq 0 ] || SUDO="sudo"

if [ "$INSTALL" = 1 ]; then
  need=()
  command -v mysqld >/dev/null || need+=(mysql-server)
  dotnet --list-sdks 2>/dev/null | grep -q '^10\.' || need+=(dotnet-sdk-10.0)
  if [ ${#need[@]} -gt 0 ]; then
    echo "Installing ${need[*]}"
    $SUDO apt-get update -qq
    DEBIAN_FRONTEND=noninteractive $SUDO apt-get install -y -qq "${need[@]}" > /tmp/sandbox-apt.log
  fi
  if [ ! -x "$FLUTTER_HOME/bin/flutter" ]; then
    echo "Installing Flutter $FLUTTER_VERSION"
    curl -sSL -o /tmp/flutter.tar.xz \
      "https://storage.googleapis.com/flutter_infra_release/releases/stable/linux/flutter_linux_${FLUTTER_VERSION}-stable.tar.xz"
    $SUDO mkdir -p "$(dirname "$FLUTTER_HOME")"
    $SUDO tar xf /tmp/flutter.tar.xz -C "$(dirname "$FLUTTER_HOME")"
    rm -f /tmp/flutter.tar.xz
    git config --global --add safe.directory "$FLUTTER_HOME"
    "$FLUTTER_HOME/bin/flutter" --disable-analytics > /dev/null 2>&1 || true
  fi
fi

echo "Starting MySQL"
$SUDO service mysql start > /dev/null 2>&1 || true
for i in $(seq 1 30); do mysqladmin ping > /dev/null 2>&1 && break; sleep 1; done
mysqladmin ping > /dev/null

bash "$HERE/reset-db.sh"

if [ "$API" = 1 ]; then
  [ -d "$MOBILE_REPO/DarwinTradingMobileAPI" ] || { echo "Phone app repo not found at $MOBILE_REPO (set MOBILE_REPO)"; exit 1; }
  bash "$HERE/api.sh" restart
fi

cat <<EOF

Sandbox ready.
  Database   dtsims2_db on 127.0.0.1:3306   user dtsims_sandbox / sandbox-only   (root: sudo mysql)
  Accounts   sandbox_super, sandbox_admin, sandbox_cashier   password Sandbox123!
  Server     http://127.0.0.1:5159   (Swagger: /swagger)   log: /tmp/dtsims-api.log
  Tests      $HERE/run-tests.sh
EOF
