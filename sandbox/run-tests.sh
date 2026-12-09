#!/usr/bin/env bash
# Runs every check the sandbox can do, and prints a summary. Run setup.sh first.
#   sandbox/run-tests.sh          all checks
#   sandbox/run-tests.sh desktop  only the desktop checks   (also: server, flutter, smoke)
set -uo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"
ROOT="$(cd "$HERE/.." && pwd)"
MOBILE_REPO="${MOBILE_REPO:-$(cd "$ROOT/.." && pwd)/dtsim_mobile_app}"
export PATH="${FLUTTER_HOME:-/opt/flutter}/bin:$PATH"
ONLY="${1:-all}"
RESULTS=()
step() { # step NAME LOG COMMAND...
  local name="$1" log="$2"; shift 2
  echo "== $name"
  if "$@" > "$log" 2>&1; then RESULTS+=("PASS  $name"); tail -2 "$log"
  else RESULTS+=("FAIL  $name   (log: $log)"); tail -25 "$log"; fi
}
want() { [ "$ONLY" = all ] || [ "$ONLY" = "$1" ]; }

if want desktop; then
  step "Desktop: whole app compiles (net10 approximation)" /tmp/t-desktop-compile.log \
    dotnet build "$HERE/desktop-compile-check/DesktopCompileCheck.vbproj" -nologo
  step "Desktop: DTSIMS2.Tests" /tmp/t-desktop-tests.log \
    dotnet test "$HERE/desktop-logic-tests/DesktopLogic.Tests.vbproj" -nologo
  bash "$HERE/reset-db.sh" > /tmp/t-reset-desktop.log 2>&1 || tail /tmp/t-reset-desktop.log
  step "Desktop: purchase order flow against the sandbox database" /tmp/t-desktop-db.log     dotnet test "$HERE/desktop-db-tests/DesktopDb.Tests.vbproj" -nologo
fi
if want server; then
  step "Phone server: DarwinTradingMobileAPI.Tests" /tmp/t-api-tests.log \
    dotnet test "$MOBILE_REPO/DarwinTradingMobileAPI/DarwinTradingMobileAPI.Tests/DarwinTradingMobileAPI.Tests.csproj" -nologo
fi
if want flutter; then
  ( cd "$MOBILE_REPO/darwin_trading_mobile" && flutter pub get > /tmp/t-flutter-pub.log 2>&1 )
  step "Flutter: analyze" /tmp/t-flutter-analyze.log \
    bash -c "cd '$MOBILE_REPO/darwin_trading_mobile' && flutter analyze --no-fatal-infos"
  step "Flutter: test" /tmp/t-flutter-test.log \
    bash -c "cd '$MOBILE_REPO/darwin_trading_mobile' && flutter test"
fi
if want smoke; then
  bash "$HERE/reset-db.sh" > /tmp/t-reset.log 2>&1 || { tail /tmp/t-reset.log; }
  step "Phone server against the sandbox database (smoke)" /tmp/t-smoke.log bash "$HERE/smoke-api.sh"
fi

echo; echo "Summary"; printf '  %s\n' "${RESULTS[@]}"
printf '%s\n' "${RESULTS[@]}" | grep -q '^FAIL' && { echo "SANDBOX FAILED"; exit 1; }
echo "SANDBOX OK"
