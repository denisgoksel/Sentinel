#!/data/data/com.termux/files/usr/bin/bash
# SENTINEL: HTTP and homepage diagnostics
set +e
export PROOT_NO_SECCOMP=1
BASE="http://127.0.0.1:8080"

echo "========================================"
echo " SENTINEL - HOMEPAGE / MIME TEST"
echo "========================================"

echo
echo "[1] API health"
curl -sS -i --max-time 5 "$BASE/health"
echo

echo
echo "[2] Node API"
curl -sS -i --max-time 5 "$BASE/api/node"
echo

echo
echo "[3] Homepage response headers"
curl -sS -I --max-time 5 "$BASE/"
echo

echo
echo "[4] Homepage first 35 lines"
curl -sS --max-time 5 "$BASE/" | head -35
echo

echo
echo "[5] Deployed web file"
proot-distro login debian -- bash -lc '
ls -l /opt/sentinel/wwwroot/index.html 2>&1
echo
file /opt/sentinel/wwwroot/index.html 2>&1
'
echo
echo "========================================"
echo " CIKTININ TAMAMINI GONDER"
echo "========================================"
