#!/data/data/com.termux/files/usr/bin/bash
set -u
export PROOT_NO_SECCOMP=1

BASE_URL="http://127.0.0.1:8080"
TMP_FILE="$(mktemp)"
HEADERS_FILE="$(mktemp)"
trap 'rm -f "$TMP_FILE" "$HEADERS_FILE"' EXIT

PASS=0
FAIL=0
WARN=0

pass() { printf '  [PASS] %s\n' "$1"; PASS=$((PASS + 1)); }
fail() { printf '  [FAIL] %s\n' "$1"; FAIL=$((FAIL + 1)); }
warn() { printf '  [WARN] %s\n' "$1"; WARN=$((WARN + 1)); }

request() {
  local path="$1"
  local headers_file="$2"
  local code
  code="$(curl -sS --max-time 4 -D "$headers_file" -o "$TMP_FILE" -w '%{http_code}' "$BASE_URL$path" 2>/dev/null)" || code="000"
  printf '%s' "$code"
}

echo "========================================"
echo " SENTINEL READ-ONLY SMOKE TEST"
echo "========================================"
echo "Adres: $BASE_URL"
echo "Not: Bu test servisi durdurmaz veya degistirmez."
echo

echo "[1] Termux process kontrolu"
PROCESS_LINES="$(ps -ef | awk 'index($0, "/opt/dotnet/dotnet /opt/sentinel/bin/Release/net10.0/Sentinel.Api.dll") && index($0, "/usr/bin/proot") == 0 && index($0, "awk") == 0 {print}')"
if [ -n "$PROCESS_LINES" ]; then
  printf '%s\n' "$PROCESS_LINES"
  pass ".NET uygulama sureci gorunuyor"
else
  warn ".NET sureci ps cikisinda bulunamadi; HTTP kontrolleri asil saglik gostergesidir"
fi
echo

echo "[2] GET /health"
CODE="$(request "/health" "$HEADERS_FILE")"
if [ "$CODE" = "200" ] && grep -q '"status":"ok"' "$TMP_FILE" && grep -q '"application":"SENTINEL"' "$TMP_FILE"; then
  cat "$TMP_FILE"
  pass "/health HTTP 200 ve beklenen JSON"
else
  echo "HTTP: $CODE"
  cat "$TMP_FILE" 2>/dev/null || true
  fail "/health yaniti beklenen bicimde degil"
fi
echo

echo "[3] GET /api/node"
CODE="$(request "/api/node" "$HEADERS_FILE")"
if [ "$CODE" = "200" ] && grep -q '"name":"SENTINEL"' "$TMP_FILE" && grep -q '"status":"running"' "$TMP_FILE"; then
  cat "$TMP_FILE"
  pass "/api/node HTTP 200 ve dugum bilgisi gecerli"
else
  echo "HTTP: $CODE"
  cat "$TMP_FILE" 2>/dev/null || true
  fail "/api/node yaniti beklenen bicimde degil"
fi
echo

echo "[4] GET / (dashboard)"
CODE="$(request "/" "$HEADERS_FILE")"
CONTENT_TYPE="$(awk 'BEGIN{IGNORECASE=1} /^Content-Type:/ {sub(/\r$/, ""); print; exit}' "$TMP_FILE.headers")"
if [ "$CODE" = "200" ] && printf '%s' "$CONTENT_TYPE" | grep -qi 'text/html' && grep -qi 'SENTINEL' "$TMP_FILE"; then
  echo "HTTP: $CODE"
  echo "$CONTENT_TYPE"
  pass "Ana sayfa HTML olarak sunuluyor ve SENTINEL isareti var"
else
  echo "HTTP: $CODE"
  echo "${CONTENT_TYPE:-Content-Type bulunamadi}"
  fail "Ana sayfa HTTP/Content-Type/HTML kontrolunden gecemedi"
fi
echo

echo "[5] Debian dagitimindaki arayuz dosyasi"
if proot-distro login debian -- test -s /opt/sentinel/wwwroot/index.html >/dev/null 2>&1; then
  pass "/opt/sentinel/wwwroot/index.html mevcut ve bos degil"
else
  fail "Debian icinde /opt/sentinel/wwwroot/index.html bulunamadi"
fi
echo

echo "[6] Launcher PID dosyasi (bilgi)"
if [ -s "$HOME/.sentinel-proot.pid" ]; then
  printf 'PID dosyasi: '
  cat "$HOME/.sentinel-proot.pid"
else
  echo "PID dosyasi yok veya bos (tek basina servis hatasi sayilmaz)."
fi
echo

echo "========================================"
printf 'SONUC: %s PASS | %s FAIL | %s WARN\n' "$PASS" "$FAIL" "$WARN"
if [ "$FAIL" -eq 0 ]; then
  echo "SMOKE TEST: BASARILI"
  EXIT_CODE=0
else
  echo "SMOKE TEST: BASARISIZ"
  EXIT_CODE=1
fi
echo "========================================"
echo "Ciktinin tamamini ChatGPT'ye gonder."
exit "$EXIT_CODE"
