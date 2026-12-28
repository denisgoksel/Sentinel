#!/usr/bin/env bash
# Install pinned MapLibre GL JS and the Shortbread glyph ranges required by SENTINEL.
set -Eeuo pipefail
DESTINATION="${1:-apps/api/wwwroot/vendor/maps}"
VERSION="5.6.2"
FONT_DIR="$DESTINATION/fonts/Open Sans Semibold"
mkdir -p "$FONT_DIR"
fetch() {
  local url="$1" target="$2"
  curl -fLsS --retry 3 --retry-delay 2 "$url" -o "$target"
  test -s "$target"
}
echo "MapLibre GL JS $VERSION indiriliyor..."
fetch "https://unpkg.com/maplibre-gl@$VERSION/dist/maplibre-gl.js" "$DESTINATION/maplibre-gl.js"
fetch "https://unpkg.com/maplibre-gl@$VERSION/dist/maplibre-gl.css" "$DESTINATION/maplibre-gl.css"
echo "Shortbread Open Sans glyph dosyalari indiriliyor..."
BASE="https://raw.githubusercontent.com/shortbread-tiles/shortbread-demo-maplibre/main/fonts/Open%20Sans%20Semibold"
for range in 0-255 256-511 512-767 768-1023 1024-1279 1280-1535 1536-1791 4096-4351 7680-7935 7936-8191 8192-8447 8448-8703 8704-8959 9472-9727; do
  fetch "$BASE/$range" "$FONT_DIR/$range.pbf"
done
echo "MapLibre JS/CSS ve 12 glyph araligi hazir."
