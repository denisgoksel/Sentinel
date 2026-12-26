#!/data/data/com.termux/files/usr/bin/bash
set -euo pipefail

# LG V20 / older Android kernels: disable PRoot seccomp filter to avoid tracee assertion crash.
export PROOT_NO_SECCOMP=1

PREFIX="${PREFIX:-/data/data/com.termux/files/usr}"
BIN_DIR="$PREFIX/bin"
echo "== SENTINEL: Termux kurulumu =="

if ! command -v pkg >/dev/null 2>&1; then
  echo "HATA: Bu komut Termux içinde çalıştırılmalı."
  exit 1
fi

pkg update -y
pkg install -y proot-distro curl tar

# Shared report: every run replaces diagnostics/latest.txt on GitHub.
SENTINEL_REPORT_LIB="$HOME/.cache/sentinel/sentinel-report.sh"
mkdir -p "$(dirname "$SENTINEL_REPORT_LIB")"
curl -fsSL --retry 3 "https://raw.githubusercontent.com/denisgoksel/Sentinel/main/sentinel-report.sh" -o "$SENTINEL_REPORT_LIB"
source "$SENTINEL_REPORT_LIB"
sentinel_report_start


if ! proot-distro login debian -- true >/dev/null 2>&1; then
  echo "Debian ortamı kuruluyor..."
  proot-distro install debian
fi

echo "Debian ve .NET hazırlanıyor..."
proot-distro login debian -- bash -lc '
set -euo pipefail
export DEBIAN_FRONTEND=noninteractive
apt-get update
apt-get install -y ca-certificates curl tar libc6 libgcc-s1 libstdc++6 zlib1g libicu-dev python3
mkdir -p /opt/sentinel /opt/dotnet
cd /tmp
curl -fL "https://github.com/denisgoksel/Sentinel/archive/refs/heads/main.tar.gz" -o sentinel.tar.gz
rm -rf Sentinel-main
tar -xzf sentinel.tar.gz
# Preserve operator-managed data and offline archives across reinstalls.
# Only replace application files; never wipe /opt/sentinel/data or /opt/sentinel/library.
find /opt/sentinel -mindepth 1 -maxdepth 1 ! -name data ! -name library -exec rm -rf -- {} +
cp -a Sentinel-main/apps/api/. /opt/sentinel/
if [ ! -x /opt/dotnet/dotnet ]; then
  curl -fsSL https://dot.net/v1/dotnet-install.sh -o dotnet-install.sh
  bash dotnet-install.sh --channel 10.0 --install-dir /opt/dotnet
fi
cd /opt/sentinel
/opt/dotnet/dotnet build -c Release
'

cat > "$BIN_DIR/sentinel" <<'SENTINEL_COMMAND'
#!/data/data/com.termux/files/usr/bin/bash
set -euo pipefail
export PROOT_NO_SECCOMP=1
ACTION="${1:-status}"
PID_FILE="$HOME/.sentinel-proot.pid"
LOG_FILE="$HOME/.sentinel-proot.log"
PORT=8080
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
      exit 0
    fi
    rm -f "$PID_FILE"
    rotate_log_if_needed
    write_log "SENTINEL start requested."
    echo "SENTINEL baslatiliyor..."
    nohup proot-distro login debian -- bash -lc 'cd /opt/sentinel && exec /opt/dotnet/dotnet /opt/sentinel/bin/Release/net10.0/Sentinel.Api.dll --urls http://0.0.0.0:8080' </dev/null >>"$LOG_FILE" 2>&1 &
    echo $! > "$PID_FILE"
    for i in $(seq 1 15); do
      if curl -fsS --max-time 2 "http://127.0.0.1:$PORT/health" >/dev/null 2>&1; then
        write_log "SENTINEL startup confirmed by HTTP health check."
        echo "SENTINEL HTTP olarak dogrulandi."
        echo "Port: $PORT"
        echo "Yerel: http://127.0.0.1:$PORT"
        echo "Log: $LOG_FILE"
        exit 0
      fi
      sleep 1
    done
    write_log "ERROR: SENTINEL did not answer the startup health check."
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
  logs)
    if [ -f "$LOG_FILE" ]; then
      tail -n 100 "$LOG_FILE"
    else
      echo "Henuz SENTINEL log dosyasi olusturulmamis: $LOG_FILE"
    fi
    ;;
  stop)
    write_log "SENTINEL stop requested."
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
SENTINEL_COMMAND
chmod +x "$BIN_DIR/sentinel"

# "close sentinel" şeklinde doğal komut.
if ! grep -q 'SENTINEL_CLOSE_FUNCTION' "$HOME/.bashrc" 2>/dev/null; then
  cat >> "$HOME/.bashrc" <<'SENTINEL_BASHRC'

# SENTINEL_CLOSE_FUNCTION
close() {
  if [ "${1:-}" = "sentinel" ]; then
    command sentinel stop
  else
    echo "Kullanım: close sentinel"
    return 2
  fi
}
SENTINEL_BASHRC
fi

echo
echo "Kurulum tamamlandı."
"$BIN_DIR/sentinel" start
echo
echo "Komutlar: sentinel start | sentinel status | close sentinel"
echo "Not: 'close sentinel' komutu yeni açılan Termux oturumlarında kullanılabilir."
