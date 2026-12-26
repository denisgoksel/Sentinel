#!/data/data/com.termux/files/usr/bin/bash
# SENTINEL task runner — reusable single task file.
# Current task: read-only diagnostics after update-web.sh rollback.
set -Eeuo pipefail
export PROOT_NO_SECCOMP=1

echo "=== TERMUX / SENTINEL DURUM TESPITI ==="
echo
echo "[1] Termux tarafindan bilinen servis durumu:"
if command -v sentinel >/dev/null 2>&1; then
  sentinel status || true
else
  echo "sentinel komutu bulunamadi."
fi
echo
echo "[2] Debian icinde HTTP, port ve surec kontrolu:"
proot-distro login debian -- bash -s <<'DEBIAN'
set +e
echo "--- /health ---"
curl -sS --max-time 5 -i http://127.0.0.1:8080/health
echo
echo "--- TCP portlari ---"
if command -v ss >/dev/null 2>&1; then ss -ltnp | grep -E ':(8080|8081)\\b' || true; else echo "ss komutu yok"; fi
echo
echo "--- SENTINEL / Kiwix surecleri ---"
ps -ef | grep -E '[S]entinel.Api.dll|[k]iwix-serve' || true
echo
echo "--- Son uygulama loglari ---"
if [ -f /opt/sentinel/logs/sentinel.log ]; then tail -n 50 /opt/sentinel/logs/sentinel.log; else echo "Standart uygulama log dosyasi bulunamadi."; fi
DEBIAN
echo
echo "=== TESPIT TAMAMLANDI — HICBIR DOSYA DEGISTIRILMEDI ==="
