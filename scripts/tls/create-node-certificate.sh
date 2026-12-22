#!/usr/bin/env bash
set -euo pipefail
umask 077

HOST="${1:-}"
OUT_DIR="${2:-$HOME/.sentinel-tls}"

if [[ -z "$HOST" ]]; then
  echo "Kullanim: $0 <istemcinin-kullanacagi-IP-veya-DNS> [cikti-dizini]" >&2
  echo "Ornek: $0 192.168.43.1" >&2
  exit 2
fi

command -v openssl >/dev/null 2>&1 || {
  echo "HATA: OpenSSL bulunamadi. macOS'ta 'openssl version' komutunu kontrol et." >&2
  exit 1
}

mkdir -p "$OUT_DIR"
CA_KEY="$OUT_DIR/root-ca.key"
CA_CERT="$OUT_DIR/root-ca.crt"

if [[ ! -f "$CA_KEY" || ! -f "$CA_CERT" ]]; then
  if [[ -e "$CA_KEY" || -e "$CA_CERT" ]]; then
    echo "HATA: CA anahtari/sertifikasindan yalnizca biri var. Mevcut dosyalari incele; otomatik uzerine yazilmadi." >&2
    exit 1
  fi

  echo "Yerel SENTINEL kok sertifikasi olusturuluyor..."
  openssl genpkey -algorithm RSA -pkeyopt rsa_keygen_bits:3072 -out "$CA_KEY"
  openssl req -x509 -new -key "$CA_KEY" -sha256 -days 3650 \
    -out "$CA_CERT" \
    -subj "/CN=SENTINEL Local Root CA" \
    -addext "basicConstraints=critical,CA:TRUE" \
    -addext "keyUsage=critical,keyCertSign,cRLSign" \
    -addext "subjectKeyIdentifier=hash"
  chmod 600 "$CA_KEY"
  chmod 644 "$CA_CERT"
else
  echo "Mevcut yerel CA kullaniliyor: $CA_CERT"
fi

SAFE_HOST="$(printf '%s' "$HOST" | tr -c 'A-Za-z0-9.-' '_')"
NODE_KEY="$OUT_DIR/server-$SAFE_HOST.key"
NODE_CSR="$OUT_DIR/server-$SAFE_HOST.csr"
NODE_CERT="$OUT_DIR/server-$SAFE_HOST.crt"
NODE_PFX="$OUT_DIR/server-$SAFE_HOST.pfx"
EXT_FILE="$OUT_DIR/server-$SAFE_HOST.ext"

if [[ "$HOST" =~ ^[0-9]+\.[0-9]+\.[0-9]+\.[0-9]+$ ]]; then
  SAN="IP:$HOST"
else
  SAN="DNS:$HOST"
fi

openssl genpkey -algorithm RSA -pkeyopt rsa_keygen_bits:2048 -out "$NODE_KEY"
openssl req -new -key "$NODE_KEY" -out "$NODE_CSR" -subj "/CN=SENTINEL Local Node"
cat > "$EXT_FILE" <<EXT
basicConstraints=critical,CA:FALSE
keyUsage=critical,digitalSignature,keyEncipherment
extendedKeyUsage=serverAuth
subjectKeyIdentifier=hash
authorityKeyIdentifier=keyid,issuer
subjectAltName=$SAN
EXT

openssl x509 -req -in "$NODE_CSR" -CA "$CA_CERT" -CAkey "$CA_KEY" \
  -CAcreateserial -out "$NODE_CERT" -days 397 -sha256 -extfile "$EXT_FILE"

printf "PFX icin en az 16 karakterlik bir parola belirle: "
read -r -s PFX_PASSWORD
printf '\n'
if [[ ${#PFX_PASSWORD} -lt 16 ]]; then
  echo "HATA: PFX parolasi en az 16 karakter olmali." >&2
  exit 1
fi
printf '%s\n' "$PFX_PASSWORD" | openssl pkcs12 -export \
  -out "$NODE_PFX" -inkey "$NODE_KEY" -in "$NODE_CERT" \
  -certfile "$CA_CERT" -name SENTINEL -passout stdin
unset PFX_PASSWORD

chmod 600 "$NODE_KEY" "$NODE_PFX"
chmod 644 "$NODE_CERT"
openssl verify -CAfile "$CA_CERT" "$NODE_CERT"

echo
echo "Sertifika hazir."
echo "Istemci adresi: $HOST"
echo "Root CA (iPhone/Android'e kurulur): $CA_CERT"
echo "Sunucu PFX (yalnizca SENTINEL sunucusuna aktarilir): $NODE_PFX"
echo "CA ozel anahtari telefona KOPYALANMAMALI: $CA_KEY"
echo "CA parmak izi:"
openssl x509 -in "$CA_CERT" -noout -fingerprint -sha256
