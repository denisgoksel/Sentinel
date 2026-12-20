#!/data/data/com.termux/files/usr/bin/bash
set +e
export PROOT_NO_SECCOMP=1
echo "========================================"
echo " SENTINEL PROCESS / PORT DIAGNOSTICS"
echo "========================================"
echo
echo "[1] Termux processes"
ps -ef | grep -E '[p]root|[d]otnet|[s]entinel' || true
echo
echo "[2] Debian processes"
proot-distro login debian -- bash -lc '
echo "--- ps ---"
ps -ef | grep -E "[p]root|[d]otnet|[S]entinel" || true
echo "--- pgrep ---"
pgrep -af "dotnet|Sentinel" || true
echo "--- port tools ---"
command -v ss || true
command -v fuser || true
ss -ltnp 2>&1 | grep ":8080" || true
'
echo
echo "[3] HTTP test"
curl -sS -i --max-time 3 http://127.0.0.1:8080/health || true
echo
echo
echo "[4] PID files"
cat "$HOME/.sentinel-proot.pid" 2>/dev/null || echo "Termux PID file yok"
proot-distro login debian -- bash -lc 'ls -la /opt/sentinel/*.pid 2>/dev/null; for f in /opt/sentinel/*.pid; do [ -f "$f" ] && { echo "$f"; cat "$f"; }; done'
echo
echo "========================================"
echo " CIKTININ TAMAMINI GONDER"
echo "========================================"
