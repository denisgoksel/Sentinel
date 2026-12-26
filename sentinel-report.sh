#!/data/data/com.termux/files/usr/bin/bash
# Shared SENTINEL report publisher. Source from Termux shell scripts.
SENTINEL_REPORT_REPO="denisgoksel/Sentinel"
SENTINEL_REPORT_BRANCH="main"
SENTINEL_REPORT_PATH="diagnostics/latest.txt"
SENTINEL_REPORT_TOKEN_FILE="$HOME/.config/sentinel/github-token"

sentinel_report_start() {
  local libdir="$HOME/.cache/sentinel"
  mkdir -p "$libdir"
  SENTINEL_REPORT_TMP="$libdir/report-$$.txt"
  : > "$SENTINEL_REPORT_TMP"
  exec 3>&1 4>&2
  exec > >(tee "$SENTINEL_REPORT_TMP") 2>&1
  SENTINEL_REPORT_TEE_PID="$!"
  trap 'sentinel_report_finish $?' EXIT
}

sentinel_report_finish() {
  local rc="$1" tee_pid="${SENTINEL_REPORT_TEE_PID:-}" token api getfile putfile http sha b64 payload
  trap - EXIT
  # Restore original terminal streams so tee can close before the report is read.
  exec 1>&3 2>&4
  if [ -n "$tee_pid" ]; then wait "$tee_pid" 2>/dev/null || true; fi
  printf '\n[SCRIPT EXIT CODE] %s\n' "$rc" >> "$SENTINEL_REPORT_TMP"

  if [ ! -s "$SENTINEL_REPORT_TOKEN_FILE" ]; then
    echo "[GitHub raporu] Token bulunamadi; rapor yalnizca telefonda saklandi."
    rm -f "$SENTINEL_REPORT_TMP"
    return "$rc"
  fi
  token="$(cat "$SENTINEL_REPORT_TOKEN_FILE")"
  if [ -z "$token" ]; then
    echo "[GitHub raporu] Token dosyasi bos; gonderim atlandi."
    rm -f "$SENTINEL_REPORT_TMP"
    return "$rc"
  fi

  api="https://api.github.com/repos/$SENTINEL_REPORT_REPO/contents/$SENTINEL_REPORT_PATH"
  getfile="$(mktemp)"
  putfile="$(mktemp)"
  http="$(curl -sS --retry 2 --retry-delay 2 -o "$getfile" -w '%{http_code}' \
    -H "Authorization: Bearer $token" -H "Accept: application/vnd.github+json" \
    -H "X-GitHub-Api-Version: 2022-11-28" "$api" 2>/dev/null || true)"
  sha=""
  if [ "$http" = "200" ]; then
    sha="$(sed -n 's/.*"sha":[[:space:]]*"\([0-9a-f]*\)".*/\1/p' "$getfile" | head -n 1)"
  elif [ "$http" != "404" ]; then
    echo "[GitHub raporu] Mevcut rapor okunamadi (HTTP $http)."
    rm -f "$getfile" "$putfile" "$SENTINEL_REPORT_TMP"
    unset token
    return "$rc"
  fi

  b64="$(base64 < "$SENTINEL_REPORT_TMP" | tr -d '\n')"
  if [ -n "$sha" ]; then
    payload="$(printf '{"message":"Replace latest SENTINEL script report","content":"%s","sha":"%s","branch":"%s"}' "$b64" "$sha" "$SENTINEL_REPORT_BRANCH")"
  else
    payload="$(printf '{"message":"Create latest SENTINEL script report","content":"%s","branch":"%s"}' "$b64" "$SENTINEL_REPORT_BRANCH")"
  fi
  http="$(curl -sS --retry 2 --retry-delay 2 -o "$putfile" -w '%{http_code}' -X PUT "$api" \
    -H "Authorization: Bearer $token" -H "Accept: application/vnd.github+json" \
    -H "X-GitHub-Api-Version: 2022-11-28" -H "Content-Type: application/json" \
    --data-binary "$payload" 2>/dev/null || true)"
  if [ "$http" = "200" ] || [ "$http" = "201" ]; then
    echo "[GitHub raporu] BASARILI: https://github.com/$SENTINEL_REPORT_REPO/blob/$SENTINEL_REPORT_BRANCH/$SENTINEL_REPORT_PATH"
  else
    echo "[GitHub raporu] GONDERILEMEDI (HTTP $http). Token ve Contents iznini kontrol et."
    [ ! -s "$putfile" ] || cat "$putfile"
  fi
  rm -f "$getfile" "$putfile" "$SENTINEL_REPORT_TMP"
  unset token payload b64
  return "$rc"
}

# Each script downloads this library if it is not already present.
