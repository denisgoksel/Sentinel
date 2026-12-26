#!/data/data/com.termux/files/usr/bin/bash
# SENTINEL reusable task runner — read-only LG V20 acceptance smoke test.
# Current task: dashboard, emergency guides, Wikipedia/Kiwix proxy and service checks.
set -Eeuo pipefail
export PROOT_NO_SECCOMP=1

SENTINEL_REPORT_LIB="$HOME/.cache/sentinel/sentinel-report.sh"
mkdir -p "$(dirname "$SENTINEL_REPORT_LIB")"
curl -fsSL --retry 3 "https://raw.githubusercontent.com/denisgoksel/Sentinel/main/sentinel-report.sh" -o "$SENTINEL_REPORT_LIB"
source "$SENTINEL_REPORT_LIB"
sentinel_report_start

echo "=== SENTINEL LG V20 KABUL / SMOKE TESTI ==="
echo "Tarih: $(date '+%Y-%m-%d %H:%M:%S %Z')"
echo
echo "[1] Termux servis durumu:"
sentinel status || true

echo
echo "[2] Debian HTTP kontrolleri:"
proot-distro login debian -- bash -s <<'DEBIAN'
set -u
BASE="http://127.0.0.1:8080"
PASS=0
FAIL=0
check() {
  name="$1"; url="$2"; expected="$3"
  tmp="$(mktemp)"
  code="$(curl -sS --max-time 20 -o "$tmp" -w '%{http_code}' "$url" 2>/dev/null || true)"
  if [ "$code" = "$expected" ]; then
    printf 'PASS | %-34s HTTP %s\n' "$name" "$code"
    PASS=$((PASS+1))
  else
    printf 'FAIL | %-34s HTTP %s (beklenen %s)\n' "$name" "${code:-baglanti-yok}" "$expected"
    FAIL=$((FAIL+1))
  fi
  case "$name" in
    "Emergency JSON")
      python3 - "$tmp" <<'PY'
import json,sys
from pathlib import Path
try:
 d=json.loads(Path(sys.argv[1]).read_text(encoding="utf-8"))
 guides=d.get("guides",[])
 ids=[g.get("id") for g in guides]
 assert len(guides)>=38, f"guide count={len(guides)}"
 assert all(ids) and len(ids)==len(set(ids)), "missing/duplicate guide IDs"
 print(f"       JSON OK: {len(guides)} rehber, benzersiz ID")
except Exception as e:
 print("       JSON FAIL:",e)
 raise SystemExit(1)
PY
      ;;
    "Wiki search proxy")
      if grep -qi '<item\|<entry' "$tmp"; then echo "       XML arama sonucu bulundu."
      else echo "       UYARI: HTTP 200 ama XML'de item/entry yok; yaniti elle incelemek gerekebilir."; fi
      ;;
  esac
  rm -f "$tmp"
}
check "Health" "$BASE/health" 200
check "Dashboard" "$BASE/" 200
check "Emergency page" "$BASE/emergency.html" 200
check "Emergency JSON" "$BASE/data/emergency-guides.json" 200
check "Wiki page" "$BASE/wiki.html" 200
check "Wiki search proxy" "$BASE/api/wiki/search?q=Turkiye" 200
check "Emergency API categories" "$BASE/api/emergency/guides/categories" 200

echo
echo "[3] Kiwix dogrudan erisim:"
if curl -fsS --max-time 8 http://127.0.0.1:8081/ >/dev/null; then
 echo "PASS | Kiwix HTTP 8081"
 PASS=$((PASS+1))
else
 echo "FAIL | Kiwix HTTP 8081"
 FAIL=$((FAIL+1))
fi

echo
echo "[4] Kritik dosyalar ve surecler:"
test -s /opt/sentinel/wwwroot/index.html && echo "PASS | dashboard dosyasi" || { echo "FAIL | dashboard dosyasi"; FAIL=$((FAIL+1)); }
test -s /opt/sentinel/wwwroot/emergency.html && echo "PASS | emergency.html" || { echo "FAIL | emergency.html"; FAIL=$((FAIL+1)); }
test -s /opt/sentinel/wwwroot/wiki.html && echo "PASS | wiki.html" || { echo "FAIL | wiki.html"; FAIL=$((FAIL+1)); }
ps -ef | grep -E '[S]entinel.Api.dll|[k]iwix-serve' || true

echo
echo "OZET: PASS=$PASS FAIL=$FAIL"
[ "$FAIL" -eq 0 ] || exit 1
DEBIAN

echo
echo "=== CİHAZ TESTI TAMAMLANDI ==="
echo "Bu betik salt-okunur kontroller yapti; servis, veritabani ve dosyalar degistirilmedi."
