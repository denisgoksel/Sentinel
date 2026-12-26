#!/data/data/com.termux/files/usr/bin/bash
# Reusable SENTINEL read-only diagnostics task. Report is published by shared helper.
set -Eeuo pipefail
export PROOT_NO_SECCOMP=1
# Shared report: every run replaces diagnostics/latest.txt on GitHub.
SENTINEL_REPORT_LIB="$HOME/.cache/sentinel/sentinel-report.sh"
mkdir -p "$(dirname "$SENTINEL_REPORT_LIB")"
curl -fsSL --retry 3 "https://raw.githubusercontent.com/denisgoksel/Sentinel/main/sentinel-report.sh" -o "$SENTINEL_REPORT_LIB"
source "$SENTINEL_REPORT_LIB"
sentinel_report_start

echo "=== SENTINEL / LG V20 DURUM TESPITI ==="
echo "Tarih: $(date '+%Y-%m-%d %H:%M:%S %Z')"
echo
echo "[1] Termux servis durumu:"
sentinel status || true
echo
echo "[2] Debian HTTP /health ve surecler:"
proot-distro login debian -- bash -s <<'DEBIAN'
set +e
echo "--- /health ---"
curl -sS --max-time 5 http://127.0.0.1:8080/health || echo "HEALTH_CHECK_FAILED"
echo
echo "--- SENTINEL / Kiwix surecleri ---"
ps -ef | grep -E '[S]entinel.Api.dll|[k]iwix-serve' || true
DEBIAN
echo
echo "=== TESPIT TAMAMLANDI ==="
echo "Veritabani ve mesaj icerikleri rapora dahil edilmedi."
