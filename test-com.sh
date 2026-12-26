#!/data/data/com.termux/files/usr/bin/bash
# SENTINEL one-command diagnostics + message API test for Termux / LG V20.
set -u
export PROOT_NO_SECCOMP=1

# Shared report: every run replaces diagnostics/latest.txt on GitHub.
SENTINEL_REPORT_LIB="$HOME/.cache/sentinel/sentinel-report.sh"
mkdir -p "$(dirname "$SENTINEL_REPORT_LIB")"
curl -fsSL --retry 3 "https://raw.githubusercontent.com/denisgoksel/Sentinel/main/sentinel-report.sh" -o "$SENTINEL_REPORT_LIB"
source "$SENTINEL_REPORT_LIB"
sentinel_report_start


BASE_URL="${SENTINEL_URL:-http://127.0.0.1:8080}"
STATE_FILE="$HOME/.sentinel-message-test.env"
TMP_FILE="$(mktemp)"
HEADERS_FILE="$(mktemp)"
trap 'rm -f "$TMP_FILE" "$HEADERS_FILE"' EXIT

PASS=0
FAIL=0
WARN=0
MODE="${1:---all}"

pass() { printf '  [PASS] %s\n' "$1"; PASS=$((PASS + 1)); }
fail() { printf '  [FAIL] %s\n' "$1"; FAIL=$((FAIL + 1)); }
warn() { printf '  [WARN] %s\n' "$1"; WARN=$((WARN + 1)); }

# Android kernels may deny reads from /proc/sys/kernel/random/uuid.
# Generate RFC 4122 version-4 UUIDs from /dev/urandom instead.
new_uuid() {
  local hex
  hex="$(od -An -N16 -tx1 /dev/urandom 2>/dev/null | tr -d ' \n')"
  if [ "${#hex}" -ne 32 ]; then
    echo "UUID üretilemedi: /dev/urandom veya od kullanilamiyor." >&2
    return 1
  fi
  printf '%s-%s-4%s-8%s-%s\n' \
    "${hex:0:8}" "${hex:8:4}" "${hex:13:3}" \
    "${hex:17:3}" "${hex:20:12}"
}

http_get() {
  local path="$1"
  local code
  code="$(curl -sS --max-time 8 -D "$HEADERS_FILE" -o "$TMP_FILE" -w '%{http_code}' "$BASE_URL$path" 2>/dev/null)" || code="000"
  printf '%s' "$code"
}

http_post() {
  local json="$1"
  local code
  code="$(curl -sS --max-time 8 -D "$HEADERS_FILE" -o "$TMP_FILE" -w '%{http_code}' \
    -X POST "$BASE_URL/api/messages" -H 'Content-Type: application/json' --data "$json" 2>/dev/null)" || code="000"
  printf '%s' "$code"
}

show_result() {
  printf 'HTTP %s\n' "$1"
  cat "$TMP_FILE" 2>/dev/null || true
  printf '\n'
}

echo "================================================"
echo " SENTINEL - LG V20 TEK KOMUT TESTI"
echo "================================================"
echo "Adres: $BASE_URL"
echo

if [ "$MODE" = "--help" ] || [ "$MODE" = "-h" ]; then
  echo "Kullanim:"
  echo "  bash test-com.sh                 Saglik + mesaj API testleri"
  echo "  bash test-com.sh --verify-persistence  Yeniden baslatma sonrasi kaydi kontrol et"
  echo "  bash test-com.sh --smoke          Yalnizca salt-okunur saglik testi"
  exit 0
fi

echo "[1] Termux process kontrolu"
PROCESS_LINES="$(ps -ef 2>/dev/null | awk 'index($0, "/opt/dotnet/dotnet /opt/sentinel/bin/Release/net10.0/Sentinel.Api.dll") && index($0, "/usr/bin/proot") == 0 && index($0, "awk") == 0 {print}')"
if [ -n "$PROCESS_LINES" ]; then
  printf '%s\n' "$PROCESS_LINES"
  pass ".NET uygulama sureci gorunuyor"
else
  warn ".NET sureci ps cikisinda bulunamadi; HTTP saglik kontrolu esas alinacak"
fi
echo

echo "[2] GET /health"
CODE="$(http_get "/health")"
if [ "$CODE" = "200" ] && grep -q '"status":"ok"' "$TMP_FILE" && grep -q '"application":"SENTINEL"' "$TMP_FILE"; then
  cat "$TMP_FILE"; echo
  pass "/health HTTP 200"
else
  show_result "$CODE"
  fail "/health basarisiz"
fi
echo

echo "[3] GET /api/node"
CODE="$(http_get "/api/node")"
if [ "$CODE" = "200" ] && grep -q '"name":"SENTINEL"' "$TMP_FILE" && grep -q '"status":"running"' "$TMP_FILE"; then
  cat "$TMP_FILE"; echo
  pass "/api/node HTTP 200"
else
  show_result "$CODE"
  fail "/api/node basarisiz"
fi
echo

echo "[4] Dashboard"
CODE="$(http_get "/")"
CONTENT_TYPE="$(awk 'tolower($1) == "content-type:" {sub(/\r$/, ""); print; exit}' "$HEADERS_FILE")"
if [ "$CODE" = "200" ] && printf '%s' "$CONTENT_TYPE" | grep -qi 'text/html' && grep -qi 'SENTINEL' "$TMP_FILE"; then
  pass "Dashboard HTML HTTP 200"
else
  show_result "$CODE"
  fail "Dashboard kontrolu basarisiz"
fi
echo

if [ "$MODE" = "--smoke" ]; then
  echo "Salt-okunur smoke test modu: mesaj yazma testleri atlandi."
elif [ "$MODE" = "--verify-persistence" ]; then
  echo "[5] SQLite yeniden baslatma sonrasi kalicilik"
  if [ ! -s "$STATE_FILE" ]; then
    fail "Test kaydi bulunamadi. Once 'bash test-com.sh' calistir."
  else
    . "$STATE_FILE"
    CODE="$(http_get "/api/messages?recipientId=$RECIPIENT")"
    if [ "$CODE" = "200" ] && grep -q "$MSG_ID" "$TMP_FILE" && grep -q 'SENTINEL LG V20 persistence test' "$TMP_FILE"; then
      cat "$TMP_FILE"; echo
      pass "Mesaj, sunucu yeniden baslatildiktan sonra SQLite'tan okundu"
    else
      show_result "$CODE"
      fail "Kayit yeniden baslatma sonrasi bulunamadi"
    fi
  fi
elif [ "$MODE" = "--all" ]; then
  echo "[5] Mesaj olusturma ve SQLite yazma"
  CONV="$(new_uuid)" || exit 1
  SENDER="$(new_uuid)" || exit 1
  RECIPIENT="$(new_uuid)" || exit 1
  MSG_ID="$(new_uuid)" || exit 1
  MESSAGE="SENTINEL LG V20 persistence test"
  umask 077
  printf 'CONV=%s\nSENDER=%s\nRECIPIENT=%s\nMSG_ID=%s\n' "$CONV" "$SENDER" "$RECIPIENT" "$MSG_ID" > "$STATE_FILE"

  JSON="{\"id\":\"$MSG_ID\",\"conversationId\":\"$CONV\",\"senderId\":\"$SENDER\",\"recipientId\":\"$RECIPIENT\",\"body\":\"$MESSAGE\"}"
  CODE="$(http_post "$JSON")"
  if [ "$CODE" = "201" ]; then
    show_result "$CODE"
    pass "Ilk mesaj 201 Created"
  else
    show_result "$CODE"
    fail "Ilk mesaj gonderilemedi"
  fi
  echo

  echo "[6] Alici mesajini okuyabiliyor mu?"
  CODE="$(http_get "/api/messages?recipientId=$RECIPIENT")"
  if [ "$CODE" = "200" ] && grep -q "$MSG_ID" "$TMP_FILE" && grep -q "$MESSAGE" "$TMP_FILE"; then
    cat "$TMP_FILE"; echo
    pass "GET mesaj listesi kaydi dondurdu"
  else
    show_result "$CODE"
    fail "Mesaj GET sonucunda bulunamadi"
  fi
  echo

  echo "[7] Ayni mesaji tekrar gonder (idempotency)"
  CODE="$(http_post "$JSON")"
  if [ "$CODE" = "200" ]; then
    show_result "$CODE"
    pass "Ayni mesaj tekrari 200 OK"
  else
    show_result "$CODE"
    fail "Ayni mesaj tekrari 200 donmedi"
  fi
  echo

  echo "[8] Ayni ID, farkli icerik (conflict)"
  CONFLICT_JSON="{\"id\":\"$MSG_ID\",\"conversationId\":\"$CONV\",\"senderId\":\"$SENDER\",\"recipientId\":\"$RECIPIENT\",\"body\":\"SENTINEL conflict test\"}"
  CODE="$(http_post "$CONFLICT_JSON")"
  if [ "$CODE" = "409" ]; then
    show_result "$CODE"
    pass "Farkli icerik 409 Conflict"
  else
    show_result "$CODE"
    fail "Farkli icerik icin 409 bekleniyordu"
  fi
  echo
  echo "Test kimlikleri korundu: $STATE_FILE"
  echo "Sunucuyu yeniden baslatinca kalicilik kontrolu icin:"
  echo "  sentinel stop"
  echo "  sentinel start"
  echo "  bash ~/test-com.sh --verify-persistence"
else
  echo "Bilinmeyen secenek: $MODE"
  echo "Yardim icin: bash test-com.sh --help"
  exit 2
fi

echo
echo "================================================"
printf 'SONUC: %s PASS | %s FAIL | %s WARN\n' "$PASS" "$FAIL" "$WARN"
if [ "$FAIL" -eq 0 ]; then
  echo "TEST: BASARILI"
  EXIT_CODE=0
else
  echo "TEST: BASARISIZ"
  EXIT_CODE=1
fi
echo "Tum ciktiyi ChatGPT'ye gonderebilirsin."
echo "================================================"
exit "$EXIT_CODE"
