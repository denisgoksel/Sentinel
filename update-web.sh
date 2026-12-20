#!/data/data/com.termux/files/usr/bin/bash
# Update SENTINEL web UI and API, rebuild, then restart the service.
set -euo pipefail
export PROOT_NO_SECCOMP=1

echo "SENTINEL durduruluyor..."
sentinel stop || true

echo "Guncel kaynak kod indiriliyor..."
proot-distro login debian -- bash -lc '
set -euo pipefail
cd /tmp
curl -fL "https://github.com/denisgoksel/Sentinel/archive/refs/heads/main.tar.gz" -o sentinel-update.tar.gz
rm -rf Sentinel-main
tar -xzf sentinel-update.tar.gz
rm -rf /opt/sentinel/src
mkdir -p /opt/sentinel/src
cp -a Sentinel-main/apps/api/. /opt/sentinel/src/
cd /opt/sentinel/src
/opt/dotnet/dotnet build -c Release
rm -rf /opt/sentinel/wwwroot
cp -a wwwroot /opt/sentinel/wwwroot
cp -a bin/Release/net10.0/. /opt/sentinel/bin/Release/net10.0/
'

echo
echo "Guncelleme ve derleme tamamlandi. SENTINEL yeniden baslatiliyor..."
sentinel start
