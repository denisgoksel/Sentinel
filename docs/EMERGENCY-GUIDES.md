# SENTINEL Emergency Guides — Offline Content Pack

## Status

Initial Turkish-language offline guide pack added on 2026-12-24.

- Bundle: `apps/api/wwwroot/data/emergency-guides.json`
- UI: `apps/api/wwwroot/emergency.html`
- Dashboard entry: `apps/api/wwwroot/index.html`
- Guide count: 9
- Categories: Deprem, Hazırlık, Yangın, Sel ve Fırtına, İlk Yardım, Temiz Su, Gıda Güvenliği, Afet Sonrası Yaşam
- Delivery: static JSON served from the ASP.NET Core `wwwroot` tree; once deployed, guide content is served by the local SENTINEL node and does not require internet access.

## Editorial policy

The pack contains concise summaries prepared from official public sources, with the source name, source URL, source publication/update date where available, and a visible scope disclaimer on every article.

This is a source-checked public-information compilation, **not** a medical or clinical expert review. First-aid content is intentionally limited to basic safety, calling 112, direct pressure for external bleeding, immobilization precautions, burn cooling and following dispatcher/OED prompts. It is not a substitute for certified practical first-aid training, medical assessment or emergency services. Do not represent these pages as professionally certified medical advice.

Local official emergency instructions and live warnings always override this general library. The interface prominently directs life-threatening emergencies to Türkiye's 112 emergency call system.

## Content inventory

- **Deprem: Önce, Sırasında ve Sonrasında** — Deprem. Source: [AFAD — Deprem öncesi, anı ve sonrası](https://www.afad.gov.tr/deprem-oncesi-ani-ve-sonrasi-alabileceginiz-onlemleri-biliyor-musunuz).
- **Afet Çantası: İlk 72 Saat** — Hazırlık. Source: [AFAD — Afet ve Acil Durum Çantası](https://www.afad.gov.tr/afet-ve-acil-durum-cantasi-nasil-hazirlanmali).
- **Yangın: Fark Et, Uyar, Güvenle Tahliye Ol** — Yangın. Source: [AFAD — Yangın / 112 Acil Çağrı Merkezi](https://afad.gov.tr/afadem/yangin).
- **Sel ve Taşkın: Suya Girme, Yükseğe Çık** — Sel ve Fırtına. Source: [AFAD Hazırım — Sel ve Taşkın](https://hazirim.gov.tr/tr/afetler/sel-ve-taskin).
- **İlk Yardım: Olay Yerinde Güvenlik ve 112** — İlk Yardım. Source: [T.C. Sağlık Bakanlığı — İlk Yardım Eğitim Sunumları](https://acilafet.saglik.gov.tr/TR-79263/ilk-yardim-egitim-sunumlari.html).
- **Kanama, Kırık ve Yanıkta İlk Yaklaşım** — İlk Yardım. Source: [Sağlık Bakanlığı hastane ilk yardım bilgilendirmeleri](https://goynukdh.saglik.gov.tr/TR-740969/kanamalarda-ilk-yardim.html).
- **Afet Sonrası Güvenli Su ve Hijyen** — Temiz Su. Source: [WHO — Flooding: How can I make sure my water is safe?](https://www.who.int/docs/librariesprovider2/default-document-library/202411_flooding_bifoldbrochure_edited_eupub.pdf).
- **Gıda Güvenliği: Elektrik Kesintisi ve Sel Sonrası** — Gıda Güvenliği. Source: [Tarım ve Orman Bakanlığı — Elektrik Kesintilerinde Gıda Güvenilirliği](https://guvenilirgida.tarimorman.gov.tr/Haber/Detay/19239).
- **Afet Sonrası İlk Günler: Barınma, İletişim ve Dayanışma** — Afet Sonrası Yaşam. Source: [AFAD — Deprem sonrası ilk saatler ve güvenli yaşam rehberi](https://afad.gov.tr/deprem-sonrasi-ilk-6-saate-dikkat---basin-bulteni).

## Offline behavior

The emergency UI fetches only `/data/emergency-guides.json`, a same-origin static asset. Category counts, text search, guide details and source links are rendered locally from that bundle. No external CDN, remote font, third-party script or internet API is required for reading the guides. Source links naturally require connectivity if the reader chooses to open them.

## Future work

- Add a controlled content import/publishing workflow into SQLite only after authenticated operator permissions are designed.
- Add expert review metadata for clinical or technically sensitive articles before claiming expert approval.
- Add version/hash validation and a safe content-pack update mechanism.
- Keep the messaging subsystem and its records independent from guide content.
