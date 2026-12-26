# SENTINEL — Çevrimdışı Acil Durum Ansiklopedisi

## Güncel paket

- Veri: `apps/api/wwwroot/data/emergency-guides.json`
- Arayüz: `apps/api/wwwroot/emergency.html`
- Rehber sayısı: 38
- Dil: Türkçe
- Dağıtım: ASP.NET Core `wwwroot` içindeki statik JSON. İçerikler yerel SENTINEL sunucusundan okunur; rehberleri açmak ve aramak için internet gerekmez.
- Kullanıcı arayüzünde kaynak URL'si gösterilmez. Kaynak adları editoryal izleme amacıyla pakette tutulur.

## Rehber derinliği standardı

Kritik rehberler tek paragraf bilgi kartı olarak değil, olay anında başvurulabilecek senaryo rehberi olarak yazılır:

1. "Şimdi oluyorsa" ilk eylem ve en kritik tehlike.
2. Tehlikeyi/şiddeti tanıma ve ayırt etme.
3. İlk 10–60 saniyede öncelik sırası.
4. Adım adım güvenli müdahale.
5. Kesinlikle yapılmaması gerekenler.
6. Çocuk/bebek ve özel durum farkları.
7. Yardım gelene kadar izlem, teslim ve olay sonrası güvenlik.

İlk genişletme dalgasında 6 kritik rehber ayrıntılı saha akışına dönüştürüldü: genel ilk yardım/ABCDE, ciddi kanama-kırık-yanık, yetişkin CPR/AED, hava yolu tıkanması, zehirlenme ve suda boğulma. Suda boğulma, yiyecek/yabancı cisimle hava yolu tıkanmasından ayrı bir konu olarak eklendi. Kullanıcının sağladığı 11 sayfalık *Afet Sonrası Hayatta Kalma Rehberi* incelenerek açık alanda barınma, ısınma, kamp hijyeni, yön bulma ve güvenli yiyecek kararlarını kapsayan 26. rehber eklendi.

## İçerik güvenliği ve sınırlar

Bu paket bir **çevrimdışı acil durum saha rehberi taslağıdır**; klinik olarak uzman onayından geçmiş tıbbi protokol veya sertifikalı ilk yardım eğitimi değildir. CPR, AED/OED, bebek ilk yardımı, turnike, boğulma, zehirlenme, ezilme yaralanması, yılan ısırığı, kuduz riski, anafilaksi ve çocuklarda sıvı kaybı ve diyabet ilaç yönetimi, diyaliz sürekliliği, astım atağı, nöbet ilk yardımı ve elektrik bağımlı tıbbi cihazlar ve anafilaksi gibi konular için uygulamalı eğitim ve olay anında acil çağrı görevlisinin yönlendirmesi önemlidir.

- Önce olay yeri güvenliği: kurtarıcıyı ikinci yaralı hâline getirecek müdahale yapılmaz.
- Yaşamı tehdit eden durumda acil yardım çağrısı geciktirilmez.
- Bilinmeyen ilaç dozu, kimyasal karışım, kusturma veya tehlikeli kurtarma manevrası önerilmez.
- Kaynağı belirsiz su için tahminî ev tipi dezenfektan dozu verilmez; ürün etiketi ve yetkili kurum talimatı izlenir.
- Yabani bitki/mantar toplama, doğaçlama av tuzakları ve kapalı alanda ateş/ocak kullanımı teşvik edilmez.
- Yerel yetkili kurumların güncel tahliye, yangın, su güvenliği ve afet talimatları bu genel rehberlerin üzerindedir.
- Uzman incelemesi tamamlanmadan "uzman onaylı" olarak sunulmaz.
- Her rehberin kaynak adı ve inceleme durumu kullanıcıya açık detay ekranında gösterilir; liste kartları sade tutulur ve paket güncelleme tarihi JSON metadata alanından alınır. Arama metni oluşturma kodu eski Android WebView uyumluluğu için `Array.flatMap` kullanmaz.
- `EmergencyGuidePackageTests` JSON sözdizimi, benzersiz kimlik, zorunlu metadata ve bölüm yapısını CI içinde doğrular.

## Kaynak ve editoryal temel

İlk yardımın güncel bölümlerinde European Resuscitation Council 2025 First Aid ve Adult Basic Life Support kılavuzları; Türkiye'deki uygulama başlıklarında Millî Eğitim Bakanlığı İlk Yardım portalı ve Türk Kızılay ilk yardım materyalleri editoryal temel olarak kullanılır. Deprem/afet içeriklerinde AFAD ve ilgili kamu kurumlarının rehberleri esas alınır. Su güvenliği ve sanitasyon bölümlerinde WHO içme suyu kalitesi ve afet sonrası halk sağlığı ilkeleri; sıcak çarpmasında ERC 2025 First Aid; yılan ısırığı, hayvan ısırığı ve kuduz sonrası korunmada WHO rehberleri; ishal ve sıvı kaybında WHO, MSF ve IDSA oral rehidrasyon rehberleri; diyabet ve insülin saklamada CDC, ADA ve FDA; diyaliz sürekliliğinde CDC ve NIDDK; astım ilk yardımında ERC 2025/NHS; nöbet ilk yardımında CDC ve IFRC 2025; elektrik bağımlı tıbbi cihaz ve ilaç güvenliğinde FDA ve American Lung Association; anafilakside ERC 2025 ve Resuscitation Council UK kaynakları dikkate alınır. Kullanıcı tarafından sağlanan saha rehberi, yeni açık alan rehberinin konu kapsamını belirlemek için kullanılmış; riskli veya doğrulanmamış uygulamalar doğrudan kopyalanmamıştır. Kaynak URL'leri kullanıcı arayüzünde gösterilmez.

## Uzman inceleme planı

Yayın öncesi uzman inceleme öncelikleri ve 35 rehberin tamamı için kontrol listesi `docs/EMERGENCY-EXPERT-REVIEW.md` dosyasındadır. P0 rehberler sağlık/arama-kurtarma uzmanları tarafından satır satır incelenmeden klinik olarak doğrulanmış kabul edilmez.

## Mobil arayüz

- Kategori kartları iki sütunlu dar ekran düzenine geçer.
- Arama alanı mobilde kolay erişilebilir ve dokunmaya uygundur.
- Rehber metinleri okunabilir satır aralığı ve dokunma alanlarıyla gösterilir.
- Uzun başlıklar ve paragraflar yatay taşma oluşturmamalıdır.

## Kapanış ve kalan yayın kapıları

- 38 rehberlik ilk içerik paketi tamamlandı; yeni rehber eklemek yerine mevcut içeriklerin uzman incelemesine ve sürüm kontrollü düzeltmelere odaklan.
- Ana sayfa Acil Durum kartı `/emergency.html` sayfasına bağlıdır. Sayfa rehber JSON paketini aynı SENTINEL sunucusundan yükler; internet bağlantısı gerektirmez, ancak cihazın SENTINEL yerel ağına erişmesi gerekir.
- CI, JSON yapısını/benzersiz kimlikleri/içerik bölümlerini, eski Android WebView arama uyumluluğunu ve ana sayfa bağlantısını doğrular.
- Gerçek iPhone Safari ve LG V20 Android WebView üzerinde kategori, arama, detay, uzun metin, geri dönüş ve internet kapalıyken yerel ağ erişimi kabul testleri tamamlanmalıdır.
- P0 ve P1 rehberlerin uzman incelemesi, inceleyen kişi/kurum ve sürüm kaydı olmadan klinik/teknik onay iddiası yapılmamalıdır.
- İleride düşük bant genişlikli resimli kartlar ve içerik paketi imza/hash doğrulaması ayrı sürüm kapsamı olarak ele alınabilir.
- Acil Durum modülü, mesajlaşma veritabanından bağımsız statik içerik olarak kalır.
