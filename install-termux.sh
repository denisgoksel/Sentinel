#!/data/data/com.termux/files/usr/bin/bash
set -euo pipefail

REPO="https://github.com/denisgoksel/Sentinel/archive/refs/heads/main.tar.gz"
echo "== SENTINEL: Termux ilk kurulum =="

if ! command -v pkg >/dev/null 2>&1; then
  echo "Bu komut Termux içinde çalıştırılmalı."
  exit 1
fi

pkg update -y
pkg install -y proot-distro curl tar
if ! proot-distro list | grep -q '^debian'; then
  proot-distro install debian
fi

echo "Debian ortamı hazırlanıyor..."
proot-distro login debian -- bash -lc '
set -euo pipefail
apt-get update
DEBIAN_FRONTEND=noninteractive apt-get install -y ca-certificates curl tar libc6 libgcc-s1 libstdc++6 zlib1g
mkdir -p /opt/sentinel
cd /tmp
curl -fL "https://github.com/denisgoksel/Sentinel/archive/refs/heads/main.tar.gz" -o sentinel.tar.gz
tar -xzf sentinel.tar.gz
rm -rf /opt/sentinel/*
cp -a Sentinel-main/apps/api/. /opt/sentinel/
mkdir -p /opt/dotnet
if [ ! -x /opt/dotnet/dotnet ]; then
  curl -fsSL https://dot.net/v1/dotnet-install.sh -o dotnet-install.sh
  bash dotnet-install.sh --channel 10.0 --install-dir /opt/dotnet
fi
cd /opt/sentinel
echo
echo "SENTINEL kurulumu tamamlandı. Sunucu başlatılıyor..."
exec /opt/dotnet/dotnet run --urls http://0.0.0.0:8080
'
