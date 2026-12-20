#!/data/data/com.termux/files/usr/bin/bash
# SENTINEL LG V20 runtime diagnostics
# Termux: curl -fsSL https://raw.githubusercontent.com/denisgoksel/Sentinel/main/test-com.sh | bash

set +e
export PROOT_NO_SECCOMP=1
echo "========================================"
echo " SENTINEL - SERVER CONNECTION TEST"
echo "========================================"

echo
echo "[1] SENTINEL process status"
proot-distro login debian -- bash -lc '
DIR=/opt/sentinel
if [ -f "$DIR/sentinel.pid" ]; then
  PID=$(cat "$DIR/sentinel.pid")
  echo "PID file: $PID"
  if kill -0 "$PID" 2>/dev/null; then echo "PID: alive"; else echo "PID: NOT RUNNING"; fi
else
  echo "PID file: missing"
fi
echo "Saved port: $(cat "$DIR/sentinel.port" 2>/dev/null || echo missing)"
echo
echo "Processes:"
ps -ef | grep -E "[S]entinel.Api|[d]otnet"
'

echo
echo "[2] Local HTTP health endpoint (inside Debian)"
proot-distro login debian -- bash -lc '
python3 - <<'"'"'PY'"'"'
import urllib.request
for url in ("http://127.0.0.1:8080/health", "http://127.0.0.1:8080/api/node"):
    try:
        with urllib.request.urlopen(url, timeout=4) as r:
            print(f"[OK] {url} -> HTTP {r.status}")
            print(r.read(1000).decode("utf-8", "replace"))
    except Exception as e:
        print(f"[FAIL] {url} -> {type(e).__name__}: {e}")
PY
'

echo
echo "[3] Server log (last 80 lines)"
proot-distro login debian -- bash -lc '
if [ -f /opt/sentinel/sentinel.log ]; then tail -80 /opt/sentinel/sentinel.log; else echo "sentinel.log bulunamadi"; fi
'

echo
echo "[4] Phone network addresses"
ip -4 addr show 2>/dev/null | grep -E "inet " || true
echo
echo "========================================"
echo " TEST BITTI - CIKTININ TAMAMINI GONDER"
echo "========================================"
