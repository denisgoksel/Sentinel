#!/data/data/com.termux/files/usr/bin/bash
set +e
export PROOT_NO_SECCOMP=1

echo "========================================"
echo " SENTINEL STOP DIAGNOSTICS"
echo "========================================"
echo
echo "[1] Android / Termux process list"
echo "Command: ps -ef | grep '[S]entinel.Api.dll'"
ps -ef | grep '[S]entinel.Api.dll'
echo
echo "[2] Matching process IDs (Termux)"
ps -ef | grep '[S]entinel.Api.dll' | awk '{print "PID=" $2, "ARGS=" $8, $9, $10, $11, $12}'
echo
echo "[3] HTTP health check"
curl -sS -i --max-time 3 http://127.0.0.1:8080/health
echo
echo
echo "[4] Launcher PID file"
if [ -f "$HOME/.sentinel-proot.pid" ]; then
  cat "$HOME/.sentinel-proot.pid"
else
  echo "PID file yok"
fi
echo
echo "========================================"
echo "CIKTININ TAMAMINI CHATGPT'YE GONDER"
echo "========================================"
