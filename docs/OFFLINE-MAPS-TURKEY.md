# SENTINEL Türkiye Çevrimdışı Harita Paketi

## Scope

Türkiye geneli, 81 il.

## Source archive

- Provider: Geofabrik, OpenStreetMap contributors.
- Product: Shortbread vector tiles, MBTiles.
- Download page: https://download.geofabrik.de/europe/turkey/
- Archive filename: `turkey-shortbread-1.0.mbtiles`
- Installed runtime path: `/opt/sentinel/data/maps/turkey.mbtiles`
- Mac development path: `data/maps/turkey.mbtiles`
- Format: PBF vector tiles in MBTiles/SQLite.
- Observed LG V20 archive: 920.39 MiB, 487,883 tiles, zoom 0–14, bounds 25.52398,35.717,44.85992,43.07481.
- The archive is external runtime data and must never be committed to Git. The `data/` directory is ignored by Git.

## Runtime

- ASP.NET Core exposes read-only status and vector-tile endpoints.
- Status endpoint: `GET /api/maps/status`; it validates the MBTiles metadata and tile table before reporting `ready`.
- Tile endpoint: `GET /api/maps/tiles/{z}/{x}/{y}.pbf`; browser XYZ Y is converted to MBTiles TMS row.
- Current archive zoom range is 0–14. Requests outside that range are rejected.
- Map renderer: MapLibre GL JS, served locally from `wwwroot/vendor/maps/`. No CDN requests are allowed at runtime.
- Style JSON, glyphs, sprites, JS, CSS and worker assets must all be local. Do not use public tile or font endpoints.

## Data preservation

Map installation is additive. Never replace or delete the SQLite message database, content catalog, user content or Kiwix ZIM archive. Deployment scripts must preserve `/opt/sentinel/data`.

## Offline acceptance test

1. Start SENTINEL and Kiwix on the LG V20.
2. Open `/api/maps/status` and confirm `status=ready`, `valid=true`, tile count and zoom range.
3. Request a known non-empty tile and confirm HTTP 200 with vector-tile content.
4. Connect an iPhone to the LG V20 hotspot and disable mobile data.
5. Open `/maps.html`; pan and zoom around Türkiye and confirm labels and map features load without external network requests.
6. Reload the page with internet/mobile data disabled and confirm it still works.

## Attribution and licensing

Display “© OpenStreetMap contributors” and link to https://www.openstreetmap.org/copyright. The source data is ODbL 1.0; preserve attribution and review ODbL obligations before redistributing the archive or derivative databases.
