# SENTINEL Türkiye Çevrimdışı Harita Paketi

## Veri paketi

- Kapsam: Türkiye geneli, 81 il.
- Kaynak: Geofabrik / OpenStreetMap, Shortbread vector tiles.
- Dosya: `turkey-shortbread-1.0.mbtiles`.
- Kalıcı cihaz yolu: `/opt/sentinel/data/maps/turkey.mbtiles`.
- Mac geliştirme yolu: `data/maps/turkey.mbtiles`.
- Harita arşivi, mevcut SQLite veritabanının konumundan bağımsızdır. `SENTINEL_MAPS_DIR` verilirse doğrudan o dizin kullanılır; aksi halde uygulama önce `<SENTINEL_DATA_DIR>/maps`, ardından uygulama kökünden yukarı doğru bulunan `data/maps` dizinlerini arar. Böylece mevcut `LocalApplicationData/SENTINEL` veritabanı taşınmaz.
- Gözlenen arşiv: 920.39 MiB, 487,883 karo, zoom 0–14.
- Harita verisi Git'e eklenmez; `data/` dizini ignore edilir.

## Uygulama mimarisi

- ASP.NET Core salt-okunur MBTiles uçları: `GET /api/maps/status` ve `GET /api/maps/tiles/{z}/{x}/{y}.pbf`.
- Tarayıcı XYZ Y koordinatı SQLite MBTiles TMS satırına dönüştürülür.
- Görüntüleyici: MapLibre GL JS 5.6.2; JS/CSS ve Open Sans Semibold glyph PBF dosyaları cihazda yerel sunulur. Stil yüklenince tile/glyph URL'leri `new URL(path, window.location.href)` ile mutlak aynı-origin URL'lere dönüştürülür; MapLibre Request oluştururken göreli URL parse hatası oluşmaz.
- Stil: `apps/api/wwwroot/styles/turkey-shortbread.json`; vektör karo kaynağı yalnızca SENTINEL aynı-origin API'sidir.
- Runtime CDN, harici font, sprite veya üçüncü taraf tile isteği yapılmaz.
- `scripts/install-map-assets.sh` yayınlama sırasında yerel MapLibre dosyalarını ve gerekli glyph aralıklarını indirir. İndirme yalnızca kurulum/güncelleme anında gerekir; haritanın normal kullanımı internetsizdir.
- Mac geliştirme ortamında ilk kez: depo kökünde `bash scripts/install-map-assets.sh apps/api/wwwroot/vendor/maps` komutunu çalıştır; ardından normal .NET build/run akışını kullan. LG V20 dağıtım betiği bu adımı otomatik yapar.

## Veri koruma

Harita kurulumu eklemeli yapılır. `/opt/sentinel/data` altındaki SQLite mesaj veritabanı, içerik kataloğu, kullanıcı dosyaları ve Kiwix ZIM arşivi asla silinmez veya değiştirilmez.

## Çevrimdışı kabul testi

1. `GET /api/maps/status`: `status=ready`, `valid=true`, karo sayısı ve zoom aralığı.
2. Bilinen dolu bir `/api/maps/tiles/{z}/{x}/{y}.pbf` isteği HTTP 200 dönmeli.
3. Mac tarayıcısında `/maps.html` açılmalı; Türkiye haritası, yollar ve yer adları görünmeli.
4. LG V20 hotspot'una iPhone bağlanmalı; mobil veri ve internet kapalıyken harita açılmalı.
5. Harita kaydırma, yakınlaştırma, pusula ve ölçek kontrolü çalışmalı.
6. Tarayıcı Network panelinde MapLibre JS/CSS, glyph ve tile isteklerinin tamamı SENTINEL aynı-origin adresinden gelmeli; harici istek olmamalı.
7. Sayfa internet kapalıyken yenilendiğinde harita tekrar yüklenmeli.

## Lisans ve atıf

Harita üzerinde görünür “© OpenStreetMap contributors” atfı ve `https://www.openstreetmap.org/copyright` bağlantısı bulunur. Kaynak veri ODbL 1.0 kapsamındadır. Arşivi veya türev veri tabanını yeniden dağıtmadan önce ODbL yükümlülükleri ayrıca değerlendirilmelidir. MapLibre GL JS kendi lisans koşullarıyla dağıtılır; font glyph verileri kaynak depodaki lisans koşullarına tabidir.
