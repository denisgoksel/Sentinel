# SENTINEL Offline Library — Initial Seed Pack

## Included documents

The initial seed pack contains eight original Turkish reference sheets authored for the SENTINEL project:

1. Family disaster preparedness plan.
2. Emergency bag checklist.
3. Household water and food safety.
4. Electricity and communications outage preparation.
5. Earthquake safety before, during and after shaking.
6. Flood and water-inundation safety.
7. Fire evacuation and household safety.
8. Communication during internet and mobile-network outages.

They are original HTML documents, optimized for small mobile screens and offline reading. They are not medical manuals or substitutes for official emergency instructions.

## License and attribution

The original SENTINEL-authored documents are published under Creative Commons Attribution 4.0 International (CC BY 4.0). Attribution: SENTINEL Project, https://github.com/denisgoksel/Sentinel.

Official third-party publications are not bundled by this seed pack unless a redistribution license is explicitly verified. The following official resources are useful source references for a future separately reviewed collection:

- AFAD first-aid publications: https://www.afad.gov.tr/ilk-yardim
- Turkish Red Crescent Academy disaster-preparedness publications: https://kizilayakademi.org.tr/kitap-kategori/afet/
- Turkish Red Crescent Academy first-aid pocket book: https://kizilayakademi.org.tr/kitap-brosur/ilk-yardim-cep-kitabi/

Availability for download does not by itself establish permission to redistribute a publication inside SENTINEL. Obtain and record the relevant permission/license before bundling third-party PDFs.

## Runtime behavior

- `ContentLibrarySeeder` inserts the stable seed records at application startup.
- It uses deterministic IDs and is idempotent: existing seed records are not overwritten.
- Binary payloads are written through `IContentFileStorage` under the configured content directory.
- SQLite stores metadata, opaque storage keys, size and SHA-256 only.
- Existing message/device records are not touched.
- The public catalog exposes only rows marked `published`.
- No anonymous upload, edit or delete route is introduced.

## Verification

`ContentLibrarySeederTests` verifies eight published items, eight stored payloads and idempotent startup seeding in a temporary database.
