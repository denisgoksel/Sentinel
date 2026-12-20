#!/data/data/com.termux/files/usr/bin/bash
set -euo pipefail
export PROOT_NO_SECCOMP=1

if ! command -v proot-distro >/dev/null 2>&1; then
  echo "HATA: proot-distro bulunamadi."
  exit 1
fi

if ! proot-distro login debian -- test -f /opt/sentinel/bin/Release/net10.0/Sentinel.Api.dll; then
  echo "HATA: SENTINEL DLL bulunamadi. Kurulum eksik olabilir."
  exit 1
fi

cat > "$PREFIX/bin/sentinel" <<'SENTINEL'
#!/data/data/com.termux/files/usr/bin/bash
set -euo pipefail
export PROOT_NO_SECCOMP=1
ACTION="${1:-status}"
PID_FILE="$HOME/.sentinel-proot.pid"
LOG_FILE="$HOME/.sentinel-proot.log"
PORT=8080

case "$ACTION" in
  start)
    if curl -fsS --max-time 2 "http://127.0.0.1:$PORT/health" >/dev/null 2>&1; then
      echo "SENTINEL zaten calisiyor: http://127.0.0.1:$PORT"
      exit 0
    fi
    rm -f "$PID_FILE"
    echo "SENTINEL baslatiliyor..."
    nohup proot-distro login debian -- /opt/dotnet/dotnet /opt/sentinel/bin/Release/net10.0/Sentinel.Api.dll --urls "http://0.0.0.0:$PORT" </dev/null >"$LOG_FILE" 2>&1 &
    echo $! > "$PID_FILE"
    for i in $(seq 1 15); do
      if curl -fsS --max-time 2 "http://127.0.0.1:$PORT/health" >/dev/null 2>&1; then
        echo "SENTINEL HTTP olarak dogrulandi."
        echo "Port: $PORT"
        echo "Yerel: http://127.0.0.1:$PORT"
        echo "Log: $LOG_FILE"
        exit 0
      fi
      sleep 1
    done
    echo "SENTINEL HTTP yaniti vermedi. Log:"
    tail -60 "$LOG_FILE" || true
    exit 1
    ;;
  status)
    if curl -fsS --max-time 3 "http://127.0.0.1:$PORT/health"; then
      echo
      echo "SENTINEL calisiyor (HTTP OK), port $PORT."
    else
      echo "SENTINEL calismiyor (HTTP yaniti yok)."
      echo "Log: $LOG_FILE"
      exit 1
    fi
    ;;
  stop)
    if [ -f "$PID_FILE" ]; then
      PID=$(cat "$PID_FILE")
      kill "$PID" 2>/dev/null || true
      rm -f "$PID_FILE"
    fi
    sleep 1
    if curl -fsS --max-time 2 "http://127.0.0.1:$PORT/health" >/dev/null 2>&1; then
      echo "Uyari: HTTP hala yanit veriyor; surec kapanmamis olabilir."
      exit 1
    fi
    echo "SENTINEL durduruldu."
    ;;
  *)
    echo "Kullanim: sentinel start | sentinel status | sentinel stop"
    exit 2
    ;;
esac
SENTINEL
chmod +x "$PREFIX/bin/sentinel"

echo "Baslatma komutu guncellendi. .NET yeniden derlenmedi."
echo "Simdi: sentinel start"
