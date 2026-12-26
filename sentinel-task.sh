#!/data/data/com.termux/files/usr/bin/bash
# SENTINEL task runner — one stable script, reused for every device task.
# Current task: read-only diagnostics + publish sanitized result to GitHub.
set -Eeuo pipefail
export PROOT_NO_SECCOMP=1

REPO="denisgoksel/Sentinel"
BRANCH="main"
REMOTE_PATH="diagnostics/latest.txt"
TOKEN_FILE="$HOME/.config/sentinel/github-token"
OUT="$HOME/sentinel-sonuc.txt"
API="https://api.github.com/repos/$REPO/contents/$REMOTE_PATH"

echo "=== SENTINEL GITHUB SONUC GONDERIMI ==="
echo "GitHub tokeni bu telefonda bir kez tanimlanacak; buraya veya GitHub'a yazilmayacak."
if [ ! -s "$TOKEN_FILE" ]; then
  mkdir -p "$(dirname "$TOKEN_FILE")"
  chmod 700 "$(dirname "$TOKEN_FILE")"
  echo
  echo "GitHub Fine-grained tokenini yapistir (ekranda gorunmez):"
  read -r -s TOKEN
  echo
  [ -n "$TOKEN" ] || { echo "Token girilmedi."; exit 1; }
  umask 077
  printf '%s' "$TOKEN" > "$TOKEN_FILE"
  unset TOKEN
  chmod 600 "$TOKEN_FILE"
  echo "Token bu telefonda korumali dosyaya kaydedildi."
fi
TOKEN="$(cat "$TOKEN_FILE")"
[ -n "$TOKEN" ] || { echo "Token dosyasi bos."; exit 1; }

# Capture only the diagnostic output below; never print the token.
exec > >(tee "$OUT") 2>&1
echo
echo "=== TERMUX / SENTINEL DURUM TESPITI ==="
echo "Tarih: $(date '+%Y-%m-%d %H:%M:%S %Z')"
echo
echo "[1] Termux servis durumu:"
if command -v sentinel >/dev/null 2>&1; then
  sentinel status || true
else
  echo "sentinel komutu bulunamadi."
fi
echo
echo "[2] Debian icinde HTTP, port ve surec kontrolu:"
proot-distro login debian -- bash -s <<'DEBIAN'
set +e
echo "--- SENTINEL /health ---"
curl -sS --max-time 5 http://127.0.0.1:8080/health || echo "HEALTH_CHECK_FAILED"
echo
echo "--- TCP portlari ---"
if command -v ss >/dev/null 2>&1; then ss -ltn | grep -E ':(8080|8081)[[:space:]]' || true; else echo "ss komutu yok"; fi
echo
echo "--- SENTINEL / Kiwix surecleri ---"
ps -ef | grep -E '[S]entinel.Api.dll|[k]iwix-serve' || true
DEBIAN
echo
echo "=== TESPIT TAMAMLANDI ==="
echo "Not: Veritabani, mesaj icerikleri ve uygulama loglari bu rapora dahil edilmedi."
echo
echo "[GitHub] Sonuc gonderiliyor: $REPO/$REMOTE_PATH"

# Read the current file SHA (if it already exists) so the same GitHub file is replaced.
GET_FILE="$(mktemp)"
PUT_RESPONSE="$(mktemp)"
trap 'rm -f "$GET_FILE" "$PUT_RESPONSE"; unset TOKEN' EXIT
HTTP_GET="$(curl -sS --retry 2 --retry-delay 2 -o "$GET_FILE" -w '%{http_code}' \
  -H "Authorization: Bearer $TOKEN" \
  -H "Accept: application/vnd.github+json" \
  -H "X-GitHub-Api-Version: 2022-11-28" "$API")"

SHA=""
if [ "$HTTP_GET" = "200" ]; then
  SHA="$(sed -n 's/.*"sha":[[:space:]]*"\([0-9a-f]*\)".*/\1/p' "$GET_FILE" | head -n 1)"
elif [ "$HTTP_GET" != "404" ]; then
  echo "GitHub dosya sorgusu basarisiz. HTTP: $HTTP_GET"
  cat "$GET_FILE"
  exit 1
fi

B64="$(base64 < "$OUT" | tr -d '\n')"
if [ -n "$SHA" ]; then
  PAYLOAD="$(printf '{"message":"Update latest SENTINEL diagnostics","content":"%s","sha":"%s","branch":"%s"}' "$B64" "$SHA" "$BRANCH")"
else
  PAYLOAD="$(printf '{"message":"Add latest SENTINEL diagnostics","content":"%s","branch":"%s"}' "$B64" "$BRANCH")"
fi

HTTP_PUT="$(curl -sS --retry 2 --retry-delay 2 -o "$PUT_RESPONSE" -w '%{http_code}' \
  -X PUT "$API" \
  -H "Authorization: Bearer $TOKEN" \
  -H "Accept: application/vnd.github+json" \
  -H "X-GitHub-Api-Version: 2022-11-28" \
  -H "Content-Type: application/json" \
  --data-binary "$PAYLOAD")"

if [ "$HTTP_PUT" = "200" ] || [ "$HTTP_PUT" = "201" ]; then
  echo "BASARILI: Son rapor GitHub'a gonderildi."
  echo "Dosya: https://github.com/$REPO/blob/$BRANCH/$REMOTE_PATH"
else
  echo "HATA: GitHub push basarisiz. HTTP: $HTTP_PUT"
  cat "$PUT_RESPONSE"
  exit 1
fi
