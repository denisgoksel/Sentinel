#!/data/data/com.termux/files/usr/bin/bash
set -u

# Shared report: every run replaces diagnostics/latest.txt on GitHub.
SENTINEL_REPORT_LIB="$HOME/.cache/sentinel/sentinel-report.sh"
mkdir -p "$(dirname "$SENTINEL_REPORT_LIB")"
curl -fsSL --retry 3 "https://raw.githubusercontent.com/denisgoksel/Sentinel/main/sentinel-report.sh" -o "$SENTINEL_REPORT_LIB"
source "$SENTINEL_REPORT_LIB"
sentinel_report_start


section() {
  printf '\n===== %s =====\n' "$1"
}

section "DEVICE"
printf 'Android release: '
getprop ro.build.version.release 2>/dev/null || true
printf 'Device: '
getprop ro.product.model 2>/dev/null || true

section "HOTSPOT / WIFI PROPERTIES"
getprop 2>/dev/null | grep -Ei 'wifi\.interface|wifi_ap_iface|softap|tether|dhcp|wlan0|hostapd|wifi.*ap' || true

section "INTERFACE DETAILS"
if command -v ip >/dev/null 2>&1; then
  ip -4 addr show 2>&1 || true
  ip route 2>&1 || true
elif command -v ifconfig >/dev/null 2>&1; then
  ifconfig -a 2>&1 || ifconfig 2>&1 || true
else
  echo "Neither ip nor ifconfig is installed; using procfs."
fi

section "PROCFS IPV4 ADDRESSES"
if [ -r /proc/net/fib_trie ]; then
  cat /proc/net/fib_trie
else
  echo "/proc/net/fib_trie is not readable."
fi

section "PROCFS IPV4 ROUTES"
if [ -r /proc/net/route ]; then
  cat /proc/net/route
else
  echo "/proc/net/route is not readable."
fi

section "SENTINEL LOCAL API"
if command -v curl >/dev/null 2>&1; then
  curl -fsS --max-time 3 http://127.0.0.1:8080/api/node 2>&1 || echo "SENTINEL local API did not respond."
else
  echo "curl is not installed."
fi

section "END"
echo "Diagnostics are read-only; no network or SENTINEL settings were changed."
