#!/data/data/com.termux/files/usr/bin/bash
set -euo pipefail

echo "== SENTINEL: Termux ilk kurulum =="

if ! command -v pkg >/dev/null 2>&1; then
  echo "HATA: Bu komut Termux içinde çalıştırılmalı."
  exit 1
fi

pkg update -y
pkg install -y proot-distro curl tar

# Debian daha önce kurulmuşsa yeniden kurma.
if ! proot-distro login debian -- true >/dev/null 2>&1; then
  echo "Debian ARM64 ortamı kuruluyor..."
  proot-distro install debian
fi

echo "Debian ortamı hazırlanıyor..."
proot-distro login debian -- bash -lc '
set -euo pipefail

export DEBIAN_FRONTEND=noninteractive
apt-get update
apt-get install -y ca-certificates curl tar libc6 libgcc-s1 libstdc++6 zlib1g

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
echo
echo "SENTINEL ilk kurulum tamamlandı. Sunucu başlatılıyor..."
exec /opt/dotnet/dotnet run --urls http://0.0.0.0:8080
'
