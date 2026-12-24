# SENTINEL — Çevrimdışı Acil Durum Ansiklopedisi

## Güncel paket

- Veri: `apps/api/wwwroot/data/emergency-guides.json`
- Arayüz: `apps/api/wwwroot/emergency.html`
- Ana sayfa bağlantısı: `apps/api/wwwroot/index.html`
- Rehber sayısı: 24
- Dil: Türkçe
- Dağıtım: ASP.NET Core `wwwroot` içindeki statik JSON. İçerikler yerel SENTINEL sunucusundan okunur; rehberleri açmak ve aramak için internet gerekmez.
- Kullanıcı arayüzünde kaynak URL'si gösterilmez. Kaynak isimleri/inceleme bilgileri içerik paketinin editoryal metadata alanlarında tutulabilir.

## Kapsam

Paket, afet öncesi hazırlık ve afet anında karar vermeyi destekleyen pratik başvuru rehberlerinden oluşur:

- Deprem ve afet çantası
- Yangın, tahliye ve elektrik kazaları
- Sel, taşkın, fırtına, yıldırım, heyelan ve çığ
- Olay yeri güvenliği, temel ilk yardım, ciddi kanama, kırık ve yanık
- Kalp krizi, inme, kalp durması, CPR ve AED/OED
- Hava yolu tıkanması/boğulma
- İlaç/kimyasal zehirlenmesi ve karbonmonoksit
- Hipotermi ve sıcak çarpması
- Güvenli su, hijyen ve gıda güvenliği
- Tahliye, geçici barınma, açık arazide kaybolma, iletişim/pil yönetimi ve psikolojik ilk yardım

## İçerik güvenliği ve sınırlar

Bu paket bir **çevrimdışı acil durum başvuru kaynağıdır**; klinik olarak uzman onayından geçmiş tıbbi protokol veya sertifikalı ilk yardım eğitimi değildir. Özellikle CPR, AED/OED, boğulma, çocuk/bebek ilk yardımı, zehirlenme ve travma başlıklarında uygulama; kişinin eğitimi, olayın koşulları ve acil çağrı görevlisinin yönlendirmesiyle yapılmalıdır.

- Önce olay yeri güvenliği: kurtarıcıyı ikinci yaralı hâline getirecek müdahale yapılmaz.
- Yaşamı tehdit eden durumda acil yardım çağrısı geciktirilmez; görevlinin yönlendirmesi izlenir.
- Bilinmeyen ilaç dozu, kimyasal karışım, kusturma veya tehlikeli kurtarma manevrası önerilmez.
- Yerel yetkili kurumların güncel tahliye, yangın, su güvenliği ve afet talimatları bu genel rehberlerin üzerindedir.
- İçerikler yayımdan önce ilgili uzmanlarca ayrıca gözden geçirilmeli; uzman onayı alınmadan “uzman onaylı” olarak sunulmamalıdır.

## Mobil arayüz

- Kategori kartları iki sütunlu dar ekran düzenine geçer.
- Arama alanı mobilde kolay erişilebilir ve dokunmaya uygun tutulur.
- Rehber metinleri okunabilir satır aralığı ve dokunma alanlarıyla gösterilir.
- Uzun başlıklar ve paragraflar yatay taşma oluşturmamalıdır.

## Sonraki işler

- İçerik sürümü/hash doğrulaması ve güvenli paket güncelleme mekanizması.
- Tıbbi ve teknik açıdan kritik rehberler için uzman inceleme/versiyon kaydı.
- İçeriklerin çevrimdışı kullanılabilirliğini ve arama davranışını gerçek iPhone/Android cihazlarda doğrulama.
- Mesajlaşma veritabanı ve çalışan mesajlaşma akışından bağımsız kalmaya devam et.
