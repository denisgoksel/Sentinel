#!/data/data/com.termux/files/usr/bin/bash
# SENTINEL task runner — this file is intentionally reused for every device task.
# Current task: update emergency guide web content only.
# No full source checkout, .NET build, service restart, or Kiwix interruption.
set -Eeuo pipefail
export PROOT_NO_SECCOMP=1

command -v proot-distro >/dev/null 2>&1 || { echo "HATA: proot-distro bulunamadi."; exit 1; }

proot-distro login debian -- bash -s <<'DEBIAN'
set -Eeuo pipefail

APP_DIR="/opt/sentinel"
WEB_DIR="$APP_DIR/wwwroot"
ID="$(date +%Y%m%d%H%M%S)-$$"
STAGE="$APP_DIR/.task-stage-$ID"
BACKUP="$APP_DIR/.task-backup-$ID"
BASE="https://raw.githubusercontent.com/denisgoksel/Sentinel/main/apps/api/wwwroot"

test -d "$WEB_DIR" || { echo "HATA: Web dizini bulunamadi: $WEB_DIR"; exit 1; }
command -v curl >/dev/null 2>&1 || { echo "HATA: curl bulunamadi."; exit 1; }
command -v python3 >/dev/null 2>&1 || { echo "HATA: python3 bulunamadi."; exit 1; }

mkdir -p "$STAGE/data" "$BACKUP/data"
restore_on_error() {
  rc=$?
  if [ "$rc" -ne 0 ]; then
    echo "HATA: Islem basarisiz. Degistirilmis dosyalar geri aliniyor..."
    for name in emergency.html data/emergency-guides.json; do
      if [ -f "$BACKUP/$name" ]; then
        mkdir -p "$WEB_DIR/$(dirname "$name")"
        cp -p "$BACKUP/$name" "$WEB_DIR/$name"
      fi
    done
  fi
  rm -rf "$STAGE"
  exit "$rc"
}
trap restore_on_error EXIT

echo "[1/4] Acil durum arayuzu ve rehber paketi indiriliyor..."
curl -fLsS --retry 3 --retry-delay 2 "$BASE/emergency.html" -o "$STAGE/emergency.html"
curl -fLsS --retry 3 --retry-delay 2 "$BASE/data/emergency-guides.json" -o "$STAGE/data/emergency-guides.json"

echo "[2/4] Indirilen icerik dogrulaniyor..."
python3 - "$STAGE/data/emergency-guides.json" "$STAGE/emergency.html" <<'PY'
import json, sys
from pathlib import Path
data = json.loads(Path(sys.argv[1]).read_text(encoding="utf-8"))
guides = data.get("guides")
assert isinstance(guides, list) and len(guides) >= 38, "Rehber sayisi 38'in altinda"
ids = [g.get("id") for g in guides]
assert all(ids) and len(ids) == len(set(ids)), "Rehber ID'leri eksik veya tekrarli"
html = Path(sys.argv[2]).read_text(encoding="utf-8")
assert "/data/emergency-guides.json" in html, "Arayuz JSON paketini cagirmiyor"
print(f"OK: {len(guides)} rehber, benzersiz ID'ler ve arayuz baglantisi dogrulandi.")
PY

echo "[3/4] Mevcut iki dosya yedekleniyor..."
for name in emergency.html data/emergency-guides.json; do
  if [ -f "$WEB_DIR/$name" ]; then cp -p "$WEB_DIR/$name" "$BACKUP/$name"; fi
done

echo "[4/4] Yalnizca acil durum icerikleri atomik olarak yerlestiriliyor..."
cp "$STAGE/emergency.html" "$WEB_DIR/emergency.html.new"
cp "$STAGE/data/emergency-guides.json" "$WEB_DIR/data/emergency-guides.json.new"
mv -f "$WEB_DIR/emergency.html.new" "$WEB_DIR/emergency.html"
mv -f "$WEB_DIR/data/emergency-guides.json.new" "$WEB_DIR/data/emergency-guides.json"

echo "HTTP kontrolu:"
curl -fsS --max-time 8 http://127.0.0.1:8080/emergency.html >/dev/null
curl -fsS --max-time 8 http://127.0.0.1:8080/data/emergency-guides.json | python3 -c 'import json,sys; d=json.load(sys.stdin); print("Sunucuda rehber sayisi:", len(d["guides"])); assert len(d["guides"]) >= 38'
trap - EXIT
rm -rf "$STAGE"
echo "BASARILI: Acil durum icerikleri guncellendi."
echo "SENTINEL ve Kiwix durdurulmadi; derleme/yeniden baslatma yapilmadi."
echo "Geri donus yedegi: $BACKUP"
DEBIAN
