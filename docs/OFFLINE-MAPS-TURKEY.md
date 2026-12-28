# SENTINEL Türkiye Çevrimdışı Harita Paketi

## Scope decision

The first map package covers all of Türkiye (81 provinces), not Istanbul alone.

## Source data

Use the public Geofabrik Türkiye OpenStreetMap extract:
- Landing page: https://download.geofabrik.de/europe/turkey/
- PBF: https://download.geofabrik.de/europe/turkey-latest.osm.pbf
- The public extract omits contributor usernames, user IDs and changeset IDs.
- The source page currently reports an approximately 626 MB PBF extract and an experimental Shortbread vector tile package of approximately 917–918 MB. These values change; check the source page and record retrieval date and SHA-256 before every build.

Do not use `tile.openstreetmap.org` as a bulk download source. Use Geofabrik extracts or another source that explicitly permits bulk/offline use.

## Runtime architecture

- Browser renderer: MapLibre GL JS, vendored locally under `wwwroot/vendor/maps/`; no runtime CDN dependencies.
- Archive format: PMTiles (preferred) or MBTiles if the selected generation pipeline requires it.
- Map archive lives outside the application publish directory in persistent data storage, e.g. `/opt/sentinel/data/maps/turkey.pmtiles`.
- Map style, sprites, glyphs and all JS/CSS assets must be local.
- The archive endpoint must support HTTP byte ranges: `Range`, `206 Partial Content`, `Content-Range`, `Accept-Ranges: bytes`, and stable ETag/Last-Modified. Browser requests must be same-origin; no third-party tile or font requests.
- The UI must explicitly say “Türkiye harita paketi yüklenmedi” until a validated archive and compatible style are installed.
- The map should start at a country-wide view and allow zooming into local streets. The actual maximum zoom depends on archive generation and LG V20 storage/performance tests.

## Important offline behavior

PMTiles is a single-file archive, but a browser reading it over HTTP Range requests still needs the local SENTINEL server and Wi-Fi hotspot to be running. This is the intended SENTINEL offline mode: no internet/mobile data, but local LAN connectivity remains available. A browser page alone cannot read arbitrary files from the phone's filesystem.

## Device constraints and packaging

- LG V20 available storage is limited; do not download or generate the full package on the phone.
- Build/convert and validate on the Mac or another capable machine, then transfer the final archive to the phone.
- Keep the large binary archive out of Git; distribute it as a separate verified data package.
- Before deployment, measure actual archive size, free disk space, build time and memory usage. Never assume the raw PBF size equals final tile archive size.
- Preserve existing SENTINEL database, messages, Kiwix ZIM and content files. The map installation must be additive and must not alter them.

## Licensing and attribution

OpenStreetMap data is licensed under ODbL. Show visible attribution (“© OpenStreetMap contributors”), link to https://www.openstreetmap.org/copyright, preserve source date and checksums, and review ODbL attribution/share-alike obligations for the generated database or derivative database before redistribution.

## Delivery stages

1. Confirm available storage on Mac and LG V20 and select the map generation pipeline/schema.
2. Obtain the public Türkiye PBF extract and checksum.
3. Generate the vector tile archive and local style/assets.
4. Validate PMTiles metadata, bounds, zoom range, layers and HTTP Range behavior on Mac.
5. Add a read-only archive endpoint and health/status reporting.
6. Transfer the archive to persistent storage on LG V20 without touching existing data.
7. Test iPhone over the V20 hotspot with mobile data disabled: pan, zoom, labels, POIs and offline reload.
8. Record archive version, source timestamp, file size and SHA-256.

## Current status

The SENTINEL dashboard links to `/maps.html`. The page describes Türkiye-wide scope. No map archive has yet been generated, transferred or installed; the UI must not imply that a working map is already available.
