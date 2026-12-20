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
rm -rf /opt/sentinel/*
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
case "$ACTION" in
  start)
    proot-distro login debian -- bash -lc '
      set -euo pipefail
      DIR=/opt/sentinel
      if [ -f "$DIR/sentinel.pid" ] && kill -0 "$(cat "$DIR/sentinel.pid")" 2>/dev/null; then
        echo "SENTINEL zaten çalışıyor."
        echo "Port: $(cat "$DIR/sentinel.port")"
        exit 0
      fi
      PORT=""
      for candidate in 8080 8081 8090 8181 8888 9000 10080; do
        if python3 -c "import socket,sys; s=socket.socket(); s.bind((sys.argv[1], int(sys.argv[2]))); s.close()" 0.0.0.0 "$candidate" >/dev/null 2>&1; then
          PORT="$candidate"
          break
        fi
      done
      if [ -z "$PORT" ]; then
        echo "Uygun port bulunamadı."
        exit 1
      fi
      echo "$PORT" > "$DIR/sentinel.port"
      cd "$DIR"
      export SENTINEL_PORT="$PORT"
      nohup /opt/dotnet/dotnet "$DIR/bin/Release/net10.0/Sentinel.Api.dll" --urls "http://0.0.0.0:$PORT" > "$DIR/sentinel.log" 2>&1 &
      echo $! > "$DIR/sentinel.pid"
      sleep 2
      if ! kill -0 "$(cat "$DIR/sentinel.pid")" 2>/dev/null; then
        echo "SENTINEL başlatılamadı. Günlük:"
        tail -40 "$DIR/sentinel.log"
        rm -f "$DIR/sentinel.pid"
        exit 1
      fi
      echo "SENTINEL çalışıyor. Port: $PORT"
      echo "Telefonun yerel IP adresi:"
      hostname -I | tr " " "\n" | grep -E "^[0-9]+\." || true
      echo "Durdurmak için: close sentinel"
    '
    ;;
  stop)
    proot-distro login debian -- bash -lc '
      DIR=/opt/sentinel
      if [ -f "$DIR/sentinel.pid" ]; then
        PID=$(cat "$DIR/sentinel.pid")
        if kill -0 "$PID" 2>/dev/null; then kill "$PID" 2>/dev/null || true; fi
        rm -f "$DIR/sentinel.pid"
      fi
      echo "SENTINEL durdurma komutu gönderildi."
    '
    ;;
  status)
    proot-distro login debian -- bash -lc '
      DIR=/opt/sentinel
      if [ -f "$DIR/sentinel.pid" ] && kill -0 "$(cat "$DIR/sentinel.pid")" 2>/dev/null; then
        echo "SENTINEL çalışıyor. Port: $(cat "$DIR/sentinel.port" 2>/dev/null || echo bilinmiyor)"
      else
        echo "SENTINEL çalışmıyor."
      fi
    '
    ;;
  *)
    echo "Kullanım: sentinel start | sentinel status | sentinel stop"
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
