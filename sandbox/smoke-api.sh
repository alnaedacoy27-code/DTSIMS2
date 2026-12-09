#!/usr/bin/env bash
# Calls the phone app's server (running against the sandbox database) the way the phone does,
# and checks each answer. Run setup.sh first; it starts the server on http://127.0.0.1:5159.
# Prints one line per check and ends with SMOKE OK or SMOKE FAILED.
set -u
API="${API:-http://127.0.0.1:5159}"
PASS=0; FAIL=0
ok()   { echo "  ok    $1"; PASS=$((PASS+1)); }
bad()  { echo "  FAIL  $1"; echo "        $2" | head -c 400; echo; FAIL=$((FAIL+1)); }
json() { python3 -c "import json,sys; d=json.load(sys.stdin); print(eval(sys.argv[1]))" "$1" 2>/dev/null; }

# call METHOD PATH [BODY]  -> sets CODE and BODY
call() {
  local args=(-s -o /tmp/smoke.out -w '%{http_code}' -X "$1" "$API$2" -H 'Content-Type: application/json')
  [ -n "${TOKEN:-}" ] && args+=(-H "Authorization: Bearer $TOKEN")
  [ $# -ge 3 ] && args+=(-d "$3")
  CODE=$(curl "${args[@]}"); BODY=$(cat /tmp/smoke.out)
}
expect() { # expect CODE LABEL
  if [ "$CODE" = "$1" ]; then ok "$2"; else bad "$2 (wanted $1, got $CODE)" "$BODY"; fi
}

echo "Phone app server smoke test against $API"

TOKEN=""
call GET /api/diagnostics/database;                     expect 200 "server reaches the database"

call POST /api/Auth/login '{"username":"sandbox_admin","password":"wrong"}'
expect 401 "wrong password is refused"
call POST /api/Auth/login '{"username":"sandbox_cashier","password":"Sandbox123!"}'
if [ "$CODE" != 200 ]; then ok "cashier cannot use the phone app (got $CODE)"; else bad "cashier cannot use the phone app" "$BODY"; fi
call POST /api/Auth/login '{"username":"sandbox_admin","password":"Sandbox123!"}'
expect 200 "admin signs in"
TOKEN=$(echo "$BODY" | json 'd["token"]')
[ -n "$TOKEN" ] || { echo "No token, stopping."; echo "SMOKE FAILED"; exit 1; }

call GET /api/Products;                                 expect 200 "product list"
N=$(echo "$BODY" | json 'len(d) if isinstance(d,list) else len(d.get("items",d.get("products",[])))')
[ "${N:-0}" -ge 6 ] && ok "product list has the 6 seeded products ($N)" || bad "product list has the seeded products" "$BODY"
call GET /api/Products/categories;                      expect 200 "category list"
call GET /api/Products/1;                               expect 200 "one product"
call GET /api/Suppliers;                                expect 200 "supplier list"
call GET /api/Deliveries;                               expect 200 "delivery list"
call GET /api/Deliveries/suppliers;                     expect 200 "suppliers for a delivery"
call GET /api/Dashboard/summary;                        expect 200 "dashboard summary"
call GET /api/Live/stamp;                               expect 200 "live refresh stamp"

# the full delivery flow on the seeded draft batch 2: add a line, send it, check the stock went up
before=$(mysql -N dtsims2_db -e "SELECT qty_on_hand FROM products WHERE id=6" 2>/dev/null || echo "")
call POST /api/Deliveries/2/items '{"productId":6,"quantity":30,"costMode":"piece","packSize":1,"enteredCost":25,"price":45,"costChangeConfirmed":true}'
expect 200 "add a line to the draft delivery"
call POST /api/Deliveries/2/send;                       expect 200 "send the delivery to inventory"
call POST /api/Deliveries/2/send;                       expect 409 "sending it twice is refused"
after=$(mysql -N dtsims2_db -e "SELECT qty_on_hand FROM products WHERE id=6" 2>/dev/null || echo "")
if [ -n "$before" ] && [ -n "$after" ]; then
  python3 -c "import sys; sys.exit(0 if abs(float('$after')-float('$before')-30)<0.001 else 1)" \
    && ok "stock of product 6 went up by 30 ($before -> $after)" || bad "stock went up by 30" "$before -> $after"
fi

call POST /api/Session/logout;                          expect 200 "sign out"
call GET /api/Products
if [ "$CODE" = 401 ]; then ok "token stops working after sign out"; else bad "token stops working after sign out (got $CODE)" "$BODY"; fi

echo "$PASS passed, $FAIL failed"
[ "$FAIL" -eq 0 ] && echo "SMOKE OK" || { echo "SMOKE FAILED"; exit 1; }
