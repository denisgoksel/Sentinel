#!/data/data/com.termux/files/usr/bin/bash
# SENTINEL LG V20 runtime diagnostics
set +e
export PROOT_NO_SECCOMP=1

echo "========================================"
echo " SENTINEL - STARTUP FAILURE DIAGNOSTICS"
echo "========================================"

echo
echo "[1] PID / process / log details"
proot-distro login debian -- bash -lc '
DIR=/opt/sentinel
if [ -f "$DIR/sentinel.pid" ]; then
  PID=$(cat "$DIR/sentinel.pid")
  echo "PID file: $PID"
  if kill -0 "$PID" 2>/dev/null; then echo "PID: alive"; else echo "PID: dead"; fi
else
  echo "PID file: missing"
fi
echo "Port: $(cat "$DIR/sentinel.port" 2>/dev/null || echo missing)"
echo "--- process list ---"
ps -ef | grep -E "[S]entinel.Api|[d]otnet" || true
echo "--- log file ---"
if [ -f "$DIR/sentinel.log" ]; then
  ls -l "$DIR/sentinel.log"
  cat "$DIR/sentinel.log"
else
  echo "sentinel.log missing"
fi
'

echo
echo "[2] Direct foreground launch (12 seconds)"
echo "Bu bölüm uygulamayı doğrudan başlatır; hata varsa burada görünür."
proot-distro login debian -- bash -lc '
cd /opt/sentinel
export SENTINEL_PORT=8080
export ASPNETCORE_URLS=http://0.0.0.0:8080
timeout 12s /opt/dotnet/dotnet /opt/sentinel/bin/Release/net10.0/Sentinel.Api.dll
RESULT=$?
echo "Direct launch exit code: $RESULT"
if [ "$RESULT" -eq 124 ]; then
  echo "[OK] Uygulama 12 saniye boyunca kapanmadan çalıştı."
fi
'

echo
echo "[3] HTTP check after direct launch"
proot-distro login debian -- python3 -c '
import urllib.request
try:
    with urllib.request.urlopen("http://127.0.0.1:8080/health", timeout=3) as r:
        print("[OK] HTTP", r.status, r.read(1000).decode())
except Exception as e:
    print("[INFO]", type(e).__name__, e)
'

echo
echo "========================================"
echo " CIKTININ TAMAMINI GONDER"
echo "========================================"
