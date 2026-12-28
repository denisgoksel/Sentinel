#!/data/data/com.termux/files/usr/bin/bash
# Safe SENTINEL updater: build first, deploy with backup, verify, rollback on failure.
set -Eeuo pipefail
export PROOT_NO_SECCOMP=1

# Shared report: every run replaces diagnostics/latest.txt on GitHub.
SENTINEL_REPORT_LIB="$HOME/.cache/sentinel/sentinel-report.sh"
mkdir -p "$(dirname "$SENTINEL_REPORT_LIB")"
curl -fsSL --retry 3 "https://raw.githubusercontent.com/denisgoksel/Sentinel/main/sentinel-report.sh" -o "$SENTINEL_REPORT_LIB"
source "$SENTINEL_REPORT_LIB"
sentinel_report_start

# Version marker: visible in diagnostics/latest.txt for every updater execution.
SENTINEL_UPDATER_VERSION="2026-12-28-maplibre-verify-v2"
echo "[UPDATER VERSION] $SENTINEL_UPDATER_VERSION"

# Always refresh the user's persistent updater from GitHub before doing any deployment.
# This prevents an older ~/update-web.sh from silently deploying without map checks.
if [ "${SENTINEL_UPDATER_BOOTSTRAPPED:-0}" != "1" ]; then
  SELF_TMP="$HOME/.update-web.sh.latest"
  SELF_TARGET="$HOME/update-web.sh"
  echo "[UPDATER] GitHub'daki guncel betik kontrol ediliyor..."
  if curl -fLsS --retry 3 --retry-delay 2 \
      "https://raw.githubusercontent.com/denisgoksel/Sentinel/main/update-web.sh" -o "$SELF_TMP" \
      && bash -n "$SELF_TMP" \
      && grep -q '2026-12-28-maplibre-verify-v2' "$SELF_TMP"; then
    chmod 700 "$SELF_TMP"
    mv -f "$SELF_TMP" "$SELF_TARGET"
    echo "[UPDATER] Guncel betik alindi; ayni komutla yeni surum yeniden baslatiliyor."
    SENTINEL_UPDATER_BOOTSTRAPPED=1 exec bash "$SELF_TARGET" "$@"
  else
    rm -f "$SELF_TMP"
    echo "[UPDATER] UYARI: Guncel betik indirilemedi/dogrulanamadi; mevcut surumle devam ediliyor."
  fi
fi

APP_DIR="/opt/sentinel"
BACKUP_ID="$(date +%Y%m%d%H%M%S)-$$"
STAGE_DIR="$APP_DIR/.staging-$BACKUP_ID"
BACKUP_DIR="$APP_DIR/.backup-$BACKUP_ID"
HEALTH_URL="http://127.0.0.1:8080/health"

command -v proot-distro >/dev/null 2>&1 || { echo "HATA: proot-distro bulunamadi."; exit 1; }
command -v sentinel >/dev/null 2>&1 || { echo "HATA: sentinel baslaticisi bulunamadi."; exit 1; }
command -v curl >/dev/null 2>&1 || { echo "HATA: curl bulunamadi."; exit 1; }

echo "0/5 - LG V20 icin SENTINEL baslaticisi guncelleniyor..."
LAUNCHER_TMP="$HOME/.fix-launcher.sh.new"
if curl -fL --retry 3 --retry-delay 2 "https://raw.githubusercontent.com/denisgoksel/Sentinel/main/fix-launcher.sh" -o "$LAUNCHER_TMP"; then
  chmod 700 "$LAUNCHER_TMP"
  bash "$LAUNCHER_TMP"
  rm -f "$LAUNCHER_TMP"
else
  rm -f "$LAUNCHER_TMP"
  echo "UYARI: Baslatici guncellenemedi; mevcut baslaticiyla devam edilecek."
fi

echo "1/5 - Yeni surum indiriliyor ve SENTINEL calisirken derleniyor..."
proot-distro login debian -- env SENTINEL_BACKUP_ID="$BACKUP_ID" bash -s <<'DEBIAN_PREP'
set -Eeuo pipefail
APP_DIR="/opt/sentinel"
ID="$SENTINEL_BACKUP_ID"
STAGE="$APP_DIR/.staging-$ID"
TMP_DIR="/tmp/sentinel-update-$ID"

test -x /opt/dotnet/dotnet || { echo "HATA: /opt/dotnet/dotnet bulunamadi."; exit 1; }
test -d "$APP_DIR" || { echo "HATA: /opt/sentinel bulunamadi."; exit 1; }
rm -rf "$STAGE" "$TMP_DIR"
mkdir -p "$STAGE" "$TMP_DIR"

cleanup_prep() {
  rm -rf "$TMP_DIR"
}
trap cleanup_prep EXIT

curl -fL --retry 3 --retry-delay 2 "https://github.com/denisgoksel/Sentinel/archive/refs/heads/main.tar.gz" -o "$TMP_DIR/source.tar.gz"
tar -xzf "$TMP_DIR/source.tar.gz" -C "$TMP_DIR"
test -f "$TMP_DIR/Sentinel-main/apps/api/Sentinel.Api.csproj" || { echo "HATA: API proje dosyasi arsivde bulunamadi."; exit 1; }

mkdir -p "$STAGE/src"
cp -a "$TMP_DIR/Sentinel-main/apps/api/." "$STAGE/src/"
echo "MapLibre ve Shortbread yerel varliklari hazirlaniyor..."
bash "$TMP_DIR/Sentinel-main/scripts/install-map-assets.sh" "$STAGE/src/wwwroot/vendor/maps"
MAP_ASSET_DIR="$STAGE/src/wwwroot/vendor/maps"
test -s "$MAP_ASSET_DIR/maplibre-gl.js" || { echo "HATA: Kaynak pakette MapLibre JS yok: $MAP_ASSET_DIR"; exit 1; }
test -s "$MAP_ASSET_DIR/maplibre-gl.css" || { echo "HATA: Kaynak pakette MapLibre CSS yok: $MAP_ASSET_DIR"; exit 1; }
test -s "$MAP_ASSET_DIR/fonts/Open Sans Semibold/0-255.pbf" || { echo "HATA: Shortbread glyph dosyasi eksik."; exit 1; }
GLYPH_COUNT="$(find "$MAP_ASSET_DIR/fonts/Open Sans Semibold" -maxdepth 1 -type f -name '*.pbf' | wc -l | tr -d ' ')"
test "$GLYPH_COUNT" -ge 14 || { echo "HATA: Glyph paketi eksik ($GLYPH_COUNT/14)."; exit 1; }
echo "MapLibre kaynak paketi dogrulandi: JS, CSS ve $GLYPH_COUNT glyph dosyasi."
echo "Release derlemesi yapiliyor..."
/opt/dotnet/dotnet publish "$STAGE/src/Sentinel.Api.csproj" -c Release -o "$STAGE/bin"
test -s "$STAGE/bin/Sentinel.Api.dll" || { echo "HATA: Yayim DLL dosyasi olusmadi."; exit 1; }
test -s "$STAGE/src/wwwroot/index.html" || { echo "HATA: Kaynak arayuz dosyasi bulunamadi."; exit 1; }
mkdir -p "$STAGE/wwwroot"
cp -a "$STAGE/src/wwwroot/." "$STAGE/wwwroot/"
# Keep both the source web root and the actual ASP.NET web root complete.
for WEB_ROOT in "$STAGE/src/wwwroot" "$STAGE/wwwroot"; do
  test -s "$WEB_ROOT/vendor/maps/maplibre-gl.js" || { echo "HATA: MapLibre JS web kokunde eksik: $WEB_ROOT"; exit 1; }
  test -s "$WEB_ROOT/vendor/maps/maplibre-gl.css" || { echo "HATA: MapLibre CSS web kokunde eksik: $WEB_ROOT"; exit 1; }
  test -s "$WEB_ROOT/maps.html" || { echo "HATA: Harita sayfasi web kokunde eksik: $WEB_ROOT"; exit 1; }
  GLYPH_COUNT="$(find "$WEB_ROOT/vendor/maps/fonts/Open Sans Semibold" -maxdepth 1 -type f -name '*.pbf' | wc -l | tr -d ' ')"
  test "$GLYPH_COUNT" -ge 14 || { echo "HATA: Web kokunde glyph dosyalari eksik ($WEB_ROOT: $GLYPH_COUNT/14)."; exit 1; }
done
cmp -s "$STAGE/src/wwwroot/vendor/maps/maplibre-gl.js" "$STAGE/wwwroot/vendor/maps/maplibre-gl.js" || { echo "HATA: Kaynak ve yayin JS dosyalari farkli."; exit 1; }
cmp -s "$STAGE/src/wwwroot/vendor/maps/maplibre-gl.css" "$STAGE/wwwroot/vendor/maps/maplibre-gl.css" || { echo "HATA: Kaynak ve yayin CSS dosyalari farkli."; exit 1; }
echo "Iki web koku ve 14'er glyph dosyasi dogrulandi; MapLibre JS/CSS kopyalari ayni."
echo "Derleme basarili. Mevcut servis henuz durdurulmadi."
DEBIAN_PREP

echo
echo "2/5 - Mevcut SENTINEL durduruluyor..."
sentinel stop

echo
echo "3/5 - Yeni surum yedekli sekilde devreye aliniyor..."
proot-distro login debian -- env SENTINEL_BACKUP_ID="$BACKUP_ID" bash -s <<'DEBIAN_DEPLOY'
set -Eeuo pipefail
APP_DIR="/opt/sentinel"
ID="$SENTINEL_BACKUP_ID"
STAGE="$APP_DIR/.staging-$ID"
BACKUP="$APP_DIR/.backup-$ID"
mkdir -p "$BACKUP"

rollback_deploy() {
  echo "Dagitim sirasinda hata: onceki dosyalar geri yukleniyor..."
  for item in src wwwroot bin; do
    if [ -e "$BACKUP/$item" ]; then
      rm -rf "$APP_DIR/$item"
      mv "$BACKUP/$item" "$APP_DIR/$item"
    fi
  done
}
trap rollback_deploy ERR

test -s "$STAGE/bin/Sentinel.Api.dll"
test -s "$STAGE/wwwroot/index.html"
test -s "$STAGE/wwwroot/vendor/maps/maplibre-gl.js"
test -s "$STAGE/wwwroot/vendor/maps/maplibre-gl.css"
test -s "$STAGE/wwwroot/maps.html"
mkdir -p "$APP_DIR/bin/Release"

# Yalnizca uygulama kaynak, web ve Release cikti dizinleri degistirilir.
# Kalici veri/config dizinlerine dokunulmaz.
for item in src wwwroot; do
  if [ -e "$APP_DIR/$item" ]; then mv "$APP_DIR/$item" "$BACKUP/$item"; fi
done
if [ -e "$APP_DIR/bin/Release/net10.0" ]; then
  mkdir -p "$BACKUP/bin/Release"
  mv "$APP_DIR/bin/Release/net10.0" "$BACKUP/bin/Release/net10.0"
fi

mv "$STAGE/src" "$APP_DIR/src"
mv "$STAGE/wwwroot" "$APP_DIR/wwwroot"
mv "$STAGE/bin" "$APP_DIR/bin/Release/net10.0"
rm -rf "$STAGE"
# Verify the installed source and live static-file roots before accepting deployment.
for WEB_ROOT in "$APP_DIR/src/wwwroot" "$APP_DIR/wwwroot"; do
  test -s "$WEB_ROOT/vendor/maps/maplibre-gl.js"
  test -s "$WEB_ROOT/vendor/maps/maplibre-gl.css"
  test -s "$WEB_ROOT/maps.html"
  GLYPH_COUNT="$(find "$WEB_ROOT/vendor/maps/fonts/Open Sans Semibold" -maxdepth 1 -type f -name '*.pbf' | wc -l | tr -d ' ')"
  test "$GLYPH_COUNT" -ge 14
done
cmp -s "$APP_DIR/src/wwwroot/vendor/maps/maplibre-gl.js" "$APP_DIR/wwwroot/vendor/maps/maplibre-gl.js"
cmp -s "$APP_DIR/src/wwwroot/vendor/maps/maplibre-gl.css" "$APP_DIR/wwwroot/vendor/maps/maplibre-gl.css"
trap - ERR
echo "Kurulu iki web koku, JS/CSS eslesmesi ve 14'er glyph dosyasi dogrulandi."
echo "Yeni dosyalar yerlestirildi. Yedek: $BACKUP"
DEBIAN_DEPLOY

echo
echo "4/5 - SENTINEL yeniden baslatiliyor ve HTTP kontrol ediliyor..."
# Launcher start check is allowed to warm up on slower LG V20 / PRoot devices.
START_OK=0
if sentinel start; then START_OK=1; fi
for attempt in $(seq 1 20); do
  if curl -fsS --max-time 5 "$HEALTH_URL" >/dev/null 2>&1; then
    START_OK=1
    break
  fi
  sleep 2
done
if [ "$START_OK" -eq 1 ] && curl -fsS --max-time 5 "$HEALTH_URL" >/dev/null 2>&1; then
  echo "MapLibre HTTP varliklari kontrol ediliyor..."
  for ASSET_URL in \
    "http://127.0.0.1:8080/vendor/maps/maplibre-gl.js" \
    "http://127.0.0.1:8080/vendor/maps/maplibre-gl.css" \
    "http://127.0.0.1:8080/maps.html"; do
    if ! curl -fsS --max-time 15 "$ASSET_URL" -o /dev/null; then
      echo "HATA: Web sunucusu yerel harita varligini sunamiyor: $ASSET_URL"
      START_OK=0
      break
    fi
    echo "OK: $ASSET_URL"
  done
  if [ "$START_OK" -eq 1 ]; then
    MAP_STATUS="$(curl -fsS --max-time 20 "http://127.0.0.1:8080/api/maps/status" 2>/dev/null || true)"
    if ! printf '%s' "$MAP_STATUS" | grep -q '"status":"ready"' || ! printf '%s' "$MAP_STATUS" | grep -q '"valid":true'; then
      echo "HATA: Offline harita arsivi hazir degil. API cevabi: $MAP_STATUS"
      START_OK=0
    else
      echo "OK: Offline MBTiles arsivi hazir."
    fi
  fi
  if [ "$START_OK" -eq 1 ]; then
    if curl -fsS --max-time 20 "http://127.0.0.1:8080/api/maps/tiles/0/0/0.pbf" -o "$HOME/.sentinel-map-tile-smoke.pbf" \
        && [ -s "$HOME/.sentinel-map-tile-smoke.pbf" ]; then
      echo "OK: Offline vector tile endpoint (z0/0/0)."
    else
      echo "HATA: Offline vector tile endpoint veri dondurmedi."
      START_OK=0
    fi
    rm -f "$HOME/.sentinel-map-tile-smoke.pbf"
  fi
fi
if [ "$START_OK" -eq 1 ] && curl -fsS --max-time 5 "$HEALTH_URL" >/dev/null 2>&1; then
  echo
  echo "5/5 - Termux test betigi de guncelleniyor..."
  TEST_TMP="$HOME/.test-com.sh.new"
  if curl -fL --retry 3 --retry-delay 2 "https://raw.githubusercontent.com/denisgoksel/Sentinel/main/test-com.sh" -o "$TEST_TMP" \
      && grep -q '^new_uuid()' "$TEST_TMP"; then
    chmod 700 "$TEST_TMP"
    mv -f "$TEST_TMP" "$HOME/test-com.sh"
    echo "test-com.sh guncellendi: $HOME/test-com.sh"
  else
    rm -f "$TEST_TMP"
    echo "UYARI: test-com.sh guncellenemedi; mevcut betik korundu."
  fi
  echo
  echo "Guncelleme basarili."
  echo "Yedek Debian icinde korunuyor: $BACKUP_DIR"
  sentinel status
  exit 0
fi

echo "HATA: Yeni surum baslatilamadi. Onceki surume donuluyor..."
sentinel stop || true
proot-distro login debian -- env SENTINEL_BACKUP_ID="$BACKUP_ID" bash -s <<'DEBIAN_ROLLBACK'
set -Eeuo pipefail
APP_DIR="/opt/sentinel"
BACKUP="$APP_DIR/.backup-$SENTINEL_BACKUP_ID"
test -d "$BACKUP" || { echo "HATA: Geri donus yedegi bulunamadi: $BACKUP"; exit 1; }

rm -rf "$APP_DIR/src" "$APP_DIR/wwwroot" "$APP_DIR/bin/Release/net10.0"
if [ -d "$BACKUP/src" ]; then mv "$BACKUP/src" "$APP_DIR/src"; fi
if [ -d "$BACKUP/wwwroot" ]; then mv "$BACKUP/wwwroot" "$APP_DIR/wwwroot"; fi
if [ -d "$BACKUP/bin/Release/net10.0" ]; then
  mkdir -p "$APP_DIR/bin/Release"
  mv "$BACKUP/bin/Release/net10.0" "$APP_DIR/bin/Release/net10.0"
fi
echo "Onceki dosyalar geri yuklendi."
DEBIAN_ROLLBACK

echo "Eski surum yeniden baslatiliyor..."
sentinel start || true
for attempt in $(seq 1 30); do
  if curl -fsS --max-time 5 "$HEALTH_URL" >/dev/null 2>&1; then
    echo "Geri donus dogrulandi: eski SENTINEL HTTP saglik kontrolu basarili."
    break
  fi
  sleep 2
done
if ! curl -fsS --max-time 5 "$HEALTH_URL" >/dev/null 2>&1; then
  echo "KRITIK: Geri donus sonrasi SENTINEL hala HTTP yaniti vermiyor."
  sentinel logs || true
else
  sentinel status || true
fi
echo "Geri donus tamamlandi. Guncelleme basarisiz oldugu icin komut hata koduyla sonlandi."
exit 1
