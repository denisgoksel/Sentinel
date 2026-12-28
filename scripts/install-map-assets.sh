#!/usr/bin/env bash
# Install pinned MapLibre GL JS and the Shortbread glyph ranges required by SENTINEL.
set -Eeuo pipefail
DESTINATION="${1:-apps/api/wwwroot/vendor/maps}"
VERSION="5.6.2"
FONT_DIR="$DESTINATION/fonts/Open Sans Semibold"
mkdir -p "$FONT_DIR"
fetch() {
  local url="$1" target="$2" temporary
  temporary="$target.part"
  rm -f "$temporary"
  if ! curl -fLsS --retry 3 --retry-all-errors --retry-delay 2 "$url" -o "$temporary"; then
    rm -f "$temporary"
    echo "HATA: İndirme başarısız: $url" >&2
    return 1
  fi
  if [[ ! -s "$temporary" ]]; then
    rm -f "$temporary"
    echo "HATA: Dosya boş geldi: $url" >&2
    return 1
  fi
  mv "$temporary" "$target"
}
echo "MapLibre GL JS $VERSION indiriliyor..."
fetch "https://unpkg.com/maplibre-gl@$VERSION/dist/maplibre-gl.js" "$DESTINATION/maplibre-gl.js"
fetch "https://unpkg.com/maplibre-gl@$VERSION/dist/maplibre-gl.css" "$DESTINATION/maplibre-gl.css"
echo "Shortbread Open Sans glyph dosyalari indiriliyor..."
BASE="https://raw.githubusercontent.com/shortbread-tiles/shortbread-demo-maplibre/main/fonts/Open%20Sans%20Semibold"
for range in 0-255 256-511 512-767 768-1023 1024-1279 1280-1535 7680-7935 7936-8191 8192-8447 8448-8703 8704-8959 9472-9727; do
  echo "Glyph indiriliyor: $range"
  fetch "$BASE/$range" "$FONT_DIR/$range.pbf"
done
# The upstream Shortbread font pack intentionally omits these Unicode blocks.
# MapLibre may still request them for labels outside the Turkish Latin range;
# valid empty protobuf messages prevent noisy 404 responses without inventing glyphs.
: > "$FONT_DIR/1536-1791.pbf"
: > "$FONT_DIR/4096-4351.pbf"
echo "MapLibre JS/CSS ve 14 glyph araligi (12 dolu + 2 bos yedek) hazir."
