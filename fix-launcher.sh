#!/data/data/com.termux/files/usr/bin/bash
set -euo pipefail
export PROOT_NO_SECCOMP=1

# Shared report: every run replaces diagnostics/latest.txt on GitHub.
SENTINEL_REPORT_LIB="$HOME/.cache/sentinel/sentinel-report.sh"
mkdir -p "$(dirname "$SENTINEL_REPORT_LIB")"
curl -fsSL --retry 3 "https://raw.githubusercontent.com/denisgoksel/Sentinel/main/sentinel-report.sh" -o "$SENTINEL_REPORT_LIB"
source "$SENTINEL_REPORT_LIB"
sentinel_report_start


if ! proot-distro login debian -- test -f /opt/sentinel/bin/Release/net10.0/Sentinel.Api.dll; then
  echo "HATA: SENTINEL DLL bulunamadi."
  exit 1
fi

cat > "$PREFIX/bin/sentinel" <<'SENTINEL'
#!/data/data/com.termux/files/usr/bin/bash
set -euo pipefail
export PROOT_NO_SECCOMP=1
ACTION="${1:-status}"
PID_FILE="$HOME/.sentinel-proot.pid"
LOG_FILE="$HOME/.sentinel-proot.log"
KIWIX_PID_FILE="$HOME/.sentinel-kiwix-proot.pid"
KIWIX_LOG_FILE="$HOME/.sentinel-kiwix.log"
PORT=8080
KIWIX_PORT=8081
ZIM_FILE="/opt/sentinel/data/kiwix/wikipedia_tr_all_maxi_2026-09.zim"

start_kiwix() {
  if curl -fsS --max-time 2 "http://127.0.0.1:$KIWIX_PORT/" >/dev/null 2>&1; then
    echo "Kiwix zaten calisiyor (port $KIWIX_PORT)."
    return 0
  fi
  echo "Kiwix kontrol ediliyor ve baslatiliyor..."
  if ! proot-distro login debian -- bash -lc 'test -s /opt/sentinel/data/kiwix/wikipedia_tr_all_maxi_2026-09.zim && find /opt/kiwix-tools -type f -name kiwix-serve -perm -111 -print -quit | grep -q .' >/dev/null 2>&1; then
    echo "UYARI: Kiwix ikilisi veya Wikipedia ZIM arsivi bulunamadi; SENTINEL yine de baslatilacak."
    return 1
  fi
  nohup proot-distro login debian -- bash -lc 'BIN="$(find /opt/kiwix-tools -type f -name kiwix-serve -perm -111 -print -quit)"; ZIM="/opt/sentinel/data/kiwix/wikipedia_tr_all_maxi_2026-09.zim"; test -x "$BIN" && test -s "$ZIM" || exit 1; exec "$BIN" --port=8081 "$ZIM"' </dev/null >>"$KIWIX_LOG_FILE" 2>&1 &
  echo $! > "$KIWIX_PID_FILE"
  for i in $(seq 1 15); do
    if curl -fsS --max-time 2 "http://127.0.0.1:$KIWIX_PORT/" >/dev/null 2>&1; then
      echo "Kiwix hazir: port $KIWIX_PORT."
      return 0
    fi
    sleep 1
  done
  echo "UYARI: Kiwix 15 saniye icinde HTTP yaniti vermedi. Log: $KIWIX_LOG_FILE"
  tail -30 "$KIWIX_LOG_FILE" 2>/dev/null || true
  return 1
}

stop_kiwix() {
  echo "Kiwix durduruluyor..."
  local pids
  pids="$(ps -ef | awk '$0 ~ /kiwix-serve/ && $0 ~ /wikipedia_tr_all_maxi_2026-09.zim/ && $0 !~ /proot-distro login/ && $0 !~ /awk/ {print $2}')"
  if [ -n "$pids" ]; then
    for pid in $pids; do kill -TERM "$pid" 2>/dev/null || true; done
    sleep 2
  fi
  if curl -fsS --max-time 1 "http://127.0.0.1:$KIWIX_PORT/" >/dev/null 2>&1; then
    pids="$(ps -ef | awk '$0 ~ /kiwix-serve/ && $0 ~ /wikipedia_tr_all_maxi_2026-09.zim/ && $0 !~ /proot-distro login/ && $0 !~ /awk/ {print $2}')"
    for pid in $pids; do kill -KILL "$pid" 2>/dev/null || true; done
    sleep 1
  fi
  rm -f "$KIWIX_PID_FILE"
  if curl -fsS --max-time 1 "http://127.0.0.1:$KIWIX_PORT/" >/dev/null 2>&1; then
    echo "HATA: Kiwix hala yanit veriyor."
    return 1
  fi
  echo "Kiwix durduruldu."
  return 0
}
MAX_LOG_BYTES=524288

write_log() {
  printf '[%s] %s\n' "$(date '+%Y-%m-%d %H:%M:%S %z')" "$*" >> "$LOG_FILE"
}

rotate_log_if_needed() {
  [ -f "$LOG_FILE" ] || return 0
  local size
  size="$(wc -c < "$LOG_FILE" | tr -d ' ')"
  if [ "$size" -ge "$MAX_LOG_BYTES" ]; then
    rm -f "$LOG_FILE.2"
    [ ! -f "$LOG_FILE.1" ] || mv "$LOG_FILE.1" "$LOG_FILE.2"
    mv "$LOG_FILE" "$LOG_FILE.1"
  fi
}

case "$ACTION" in
  start)
    if curl -fsS --max-time 2 "http://127.0.0.1:$PORT/health" >/dev/null 2>&1; then
      echo "SENTINEL zaten calisiyor: http://127.0.0.1:$PORT"
      start_kiwix || true
      exit 0
    fi
    rm -f "$PID_FILE"
    start_kiwix || true
    rotate_log_if_needed
    write_log "SENTINEL start requested."
    echo "SENTINEL baslatiliyor..."
    nohup proot-distro login debian -- bash -lc 'cd /opt/sentinel && exec /opt/dotnet/dotnet /opt/sentinel/bin/Release/net10.0/Sentinel.Api.dll' </dev/null >>"$LOG_FILE" 2>&1 &
    echo $! > "$PID_FILE"
    # LG V20 / PRoot ilk acilista yavas olabilir; 15 saniye erken timeout uretiyordu.
    for i in $(seq 1 75); do
      if curl -fsS --max-time 3 "http://127.0.0.1:$PORT/health" >/dev/null 2>&1; then
        write_log "SENTINEL startup confirmed by HTTP health check."
        echo "SENTINEL HTTP olarak dogrulandi."
        echo "Port: $PORT"
        echo "Yerel: http://127.0.0.1:$PORT"
        echo "Log: $LOG_FILE"
        if curl -fsS --max-time 2 "http://127.0.0.1:$KIWIX_PORT/" >/dev/null 2>&1; then
          echo "Kiwix: calisiyor (port $KIWIX_PORT)"
        else
          echo "Kiwix: baslatilamadi; log: $KIWIX_LOG_FILE"
        fi
        exit 0
      fi
      sleep 1
    done
    write_log "ERROR: SENTINEL did not answer the startup health check within 75 seconds."
    echo "SENTINEL HTTP yaniti vermedi. Log:"
    tail -60 "$LOG_FILE" || true
    exit 1
    ;;
  status)
    if curl -fsS --max-time 3 "http://127.0.0.1:$PORT/health"; then
      echo
      echo "SENTINEL calisiyor (HTTP OK), port $PORT."
      if curl -fsS --max-time 2 "http://127.0.0.1:$KIWIX_PORT/" >/dev/null 2>&1; then
        echo "Kiwix calisiyor, port $KIWIX_PORT."
      else
        echo "Kiwix calismiyor, port $KIWIX_PORT. Log: $KIWIX_LOG_FILE"
      fi
    else
      echo "SENTINEL calismiyor (HTTP yaniti yok)."
      echo "Log: $LOG_FILE"
      exit 1
    fi
    ;;
  logs)
    if [ -f "$LOG_FILE" ]; then
      tail -n 100 "$LOG_FILE"
    else
      echo "Henuz SENTINEL log dosyasi olusturulmamis: $LOG_FILE"
    fi
    ;;
  stop)
    write_log "SENTINEL stop requested."
    stop_kiwix || true
    echo "Termux uzerinden SENTINEL surecleri durduruluyor..."
    PIDS=$(ps -ef | awk '$0 ~ /\/opt\/dotnet\/dotnet \/opt\/sentinel\/bin\/Release\/net10.0\/Sentinel.Api.dll/ && $0 !~ /\/usr\/bin\/proot/ && $0 !~ /awk/ {print $2}')
    if [ -n "$PIDS" ]; then
      echo "Bulunan PID'ler: $PIDS"
      for PID in $PIDS; do kill -TERM "$PID" 2>/dev/null || true; done
    else
      echo "Calisan SENTINEL .NET sureci bulunamadi."
    fi
    for i in $(seq 1 6); do
      if ! curl -fsS --max-time 1 "http://127.0.0.1:$PORT/health" >/dev/null 2>&1; then
        break
      fi
      sleep 1
    done
    if curl -fsS --max-time 1 "http://127.0.0.1:$PORT/health" >/dev/null 2>&1; then
      echo "Normal kapatma yetmedi; ilgili .NET sureci zorla kapatiliyor..."
      PIDS=$(ps -ef | awk '$0 ~ /\/opt\/dotnet\/dotnet \/opt\/sentinel\/bin\/Release\/net10.0\/Sentinel.Api.dll/ && $0 !~ /\/usr\/bin\/proot/ && $0 !~ /awk/ {print $2}')
      for PID in $PIDS; do kill -KILL "$PID" 2>/dev/null || true; done
      sleep 1
    fi
    if [ -f "$PID_FILE" ]; then rm -f "$PID_FILE"; fi
    if curl -fsS --max-time 2 "http://127.0.0.1:$PORT/health" >/dev/null 2>&1; then
      write_log "ERROR: SENTINEL still answered after stop."
      echo "HATA: SENTINEL hala HTTP yaniti veriyor."
      exit 1
    fi
    write_log "SENTINEL stopped; health endpoint is not responding."
    echo "SENTINEL durduruldu; HTTP portu yanit vermiyor."
    ;;
  *)
    echo "Kullanim: sentinel start | sentinel status | sentinel stop | sentinel logs"
    exit 2
    ;;
esac
SENTINEL
chmod +x "$PREFIX/bin/sentinel"
# Refresh the persistent updater as part of the launcher's guaranteed update path.
# Older update-web.sh versions already download and execute this launcher before deployment.
UPDATER_TMP="$HOME/.update-web.sh.latest"
UPDATER_TARGET="$HOME/update-web.sh"
echo "Updater surumu kontrol ediliyor..."
if curl -fLsS --retry 3 --retry-delay 2 \
    "https://raw.githubusercontent.com/denisgoksel/Sentinel/main/update-web.sh" -o "$UPDATER_TMP" \
    && bash -n "$UPDATER_TMP" \
    && grep -q '2026-12-28-maplibre-verify-v2' "$UPDATER_TMP"; then
  chmod 700 "$UPDATER_TMP"
  mv -f "$UPDATER_TMP" "$UPDATER_TARGET"
  echo "[UPDATER INSTALLED] 2026-12-28-maplibre-verify-v2 -> $UPDATER_TARGET"
else
  rm -f "$UPDATER_TMP"
  echo "HATA: Guncel updater indirilemedi veya dogrulanamadi."
  exit 1
fi

echo "Baslatici guncellendi: log rotasyonu ve sentinel logs komutu etkin."
