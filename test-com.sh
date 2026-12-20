#!/data/data/com.termux/files/usr/bin/bash
# SENTINEL LG V20 communication / port diagnostics
# Run from Termux: bash test-com.sh

set +e
export PROOT_NO_SECCOMP=1

echo "========================================"
echo " SENTINEL - LG V20 PORT TEST"
echo "========================================"
echo

if ! command -v proot-distro >/dev/null 2>&1; then
  echo "[ERROR] proot-distro bulunamadi."
  echo "Termux'ta su komutu calistir: pkg install proot-distro"
  exit 1
fi

echo "[1/4] Termux / Android bilgisi"
echo "Android: $(getprop ro.build.version.release 2>/dev/null)"
echo "Cihaz:   $(getprop ro.product.model 2>/dev/null)"
echo "Kernel:  $(uname -a)"
echo

echo "[2/4] Debian ve Python kontrolu"
proot-distro login debian -- bash -lc 'python3 --version; uname -a'
if [ $? -ne 0 ]; then
  echo "[ERROR] Debian/PRoot acilamadi."
  exit 1
fi
echo

echo "[3/4] TCP port bind testleri"
proot-distro login debian -- python3 -c '
import socket
ports = (8080, 8081, 8090, 8181, 8888, 9000, 10080)
for port in ports:
    s = socket.socket(socket.AF_INET, socket.SOCK_STREAM)
    try:
        s.bind(("0.0.0.0", port))
        print(f"[OK]   {port}: bind basarili")
    except OSError as e:
        print(f"[FAIL] {port}: {type(e).__name__}: {e}")
    finally:
        s.close()
'
echo

echo "[4/4] Loopback ve cihaz IP kontrolu"
proot-distro login debian -- python3 -c '
import socket
for host in ("127.0.0.1", "0.0.0.0"):
    s = socket.socket()
    try:
        s.bind((host, 0))
        print(f"[OK]   {host}: gecici port bind basarili (port={s.getsockname()[1]})")
    except OSError as e:
        print(f"[FAIL] {host}: {type(e).__name__}: {e}")
    finally:
        s.close()
'
echo
echo "========================================"
echo " TEST TAMAMLANDI"
echo " Bu ciktinin tamamini ChatGPT'ye gonder."
echo "========================================"
