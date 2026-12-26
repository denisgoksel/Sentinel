#!/data/data/com.termux/files/usr/bin/bash
# Content-only emergency guide updater. Does not build, stop, or restart SENTINEL/Kiwix.
set -Eeuo pipefail
export PROOT_NO_SECCOMP=1

command -v proot-distro >/dev/null 2>&1 || { echo "HATA: proot-distro bulunamadi."; exit 1; }

proot-distro login debian -- bash -s <<'DEBIAN'
set -Eeuo pipefail

APP_DIR="/opt/sentinel"
WEB_DIR="$APP_DIR/wwwroot"
ID="$(date +%Y%m%d%H%M%S)-$$"
STAGE="$APP_DIR/.emergency-stage-$ID"
BACKUP="$APP_DIR/.emergency-backup-$ID"
BASE="https://raw.githubusercontent.com/denisgoksel/Sentinel/main/apps/api/wwwroot"

test -d "$WEB_DIR" || { echo "HATA: Web dizini bulunamadi: $WEB_DIR"; exit 1; }
command -v curl >/dev/null 2>&1 || { echo "HATA: curl bulunamadi."; exit 1; }
command -v python3 >/dev/null 2>&1 || { echo "HATA: python3 bulunamadi."; exit 1; }

mkdir -p "$STAGE" "$BACKUP"
restore_on_error() {
  rc=$?
  if [ "$rc" -ne 0 ]; then
    echo "Guncelleme tamamlanamadi; onceki icerikler geri yukleniyor..."
    for name in emergency.html data/emergency-guides.json; do
      if [ -f "$BACKUP/$name" ]; then
        mkdir -p "$WEB_DIR/$(dirname "$name")"
        cp -f "$BACKUP/$name" "$WEB_DIR/$name"
      fi
    done
  fi
  rm -rf "$STAGE"
  exit "$rc"
}
trap restore_on_error EXIT

echo "1/3 - Yalnizca acil durum icerikleri indiriliyor..."
curl -fLsS --retry 3 --retry-delay 2 "$BASE/emergency.html" -o "$STAGE/emergency.html"
mkdir -p "$STAGE/data"
curl -fLsS --retry 3 --retry-delay 2 "$BASE/data/emergency-guides.json" -o "$STAGE/data/emergency-guides.json"

echo "2/3 - Dosyalar dogrulaniyor..."
python3 - "$STAGE/data/emergency-guides.json" "$STAGE/emergency.html" <<'PY'
import json, sys
from pathlib import Path
data = json.loads(Path(sys.argv[1]).read_text(encoding="utf-8"))
guides = data.get("guides")
assert isinstance(guides, list) and len(guides) >= 38, "Rehber sayisi beklenenden az"
ids = [g.get("id") for g in guides]
assert all(ids) and len(ids) == len(set(ids)), "Rehber kimlikleri eksik veya tekrarli"
html = Path(sys.argv[2]).read_text(encoding="utf-8")
assert "/data/emergency-guides.json" in html, "Arayuz katalog dosyasini cagirmiyor"
print(f"JSON OK: {len(guides)} rehber; benzersiz kimlikler OK; arayuz-katalog baglantisi OK.")
PY

echo "3/3 - Yedek alinip yalnizca iki icerik dosyasi yerlestiriliyor..."
mkdir -p "$BACKUP/data" "$WEB_DIR/data"
for name in emergency.html data/emergency-guides.json; do
  if [ -f "$WEB_DIR/$name" ]; then cp -p "$WEB_DIR/$name" "$BACKUP/$name"; fi
done
cp "$STAGE/emergency.html" "$WEB_DIR/emergency.html.new"
cp "$STAGE/data/emergency-guides.json" "$WEB_DIR/data/emergency-guides.json.new"
mv -f "$WEB_DIR/emergency.html.new" "$WEB_DIR/emergency.html"
mv -f "$WEB_DIR/data/emergency-guides.json.new" "$WEB_DIR/data/emergency-guides.json"

trap - EXIT
rm -rf "$STAGE"
echo "Guncelleme tamamlandi."
echo "SENTINEL ve Kiwix durdurulmadi; derleme veya yeniden baslatma yapilmadi."
echo "Onceki icerik yedegi: $BACKUP"
DEBIAN
