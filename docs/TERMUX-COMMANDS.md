# SENTINEL — Termux Komutları

Bu dosya, LG V20 üzerindeki Termux'ta kullanılacak komutları tek yerde toplar. Komutları buradan kopyalayıp Termux'a yapıştırabilirsin.

> Not: Komutlar proje kök dizininden bağımsız çalışacak şekilde hazırlanır. Test komutları SENTINEL servisini durdurmaz veya değiştirmez.

## 1. A1 — Salt okunur sağlık testi

SENTINEL çalışırken Termux'a yapıştır:

```bash
curl -fsSL "https://raw.githubusercontent.com/denisgoksel/Sentinel/main/test-com.sh?v=$(date +%s)" -o "$HOME/test-com.sh" && bash "$HOME/test-com.sh"
```

Test; çalışan .NET sürecini (bilgi amaçlı), `/health`, `/api/node`, ana sayfanın HTML yanıtını ve Debian içindeki `wwwroot/index.html` dosyasını kontrol eder. Servisi başlatmaz, durdurmaz veya yapılandırmasını değiştirmez.

## 2. SENTINEL durumunu kontrol et

```bash
sentinel status
```

## 3. SENTINEL'i başlat

```bash
sentinel start
```

## 4. SENTINEL'i durdur

```bash
sentinel stop
```

## 5. Güncel yerel IP adresini öğren

```bash
curl -fsS http://127.0.0.1:8080/api/node
```

IP adresi sabit değildir; komutun döndürdüğü `addresses` alanını kullan. **Port şu an prototipte sabit 8080'dir.**

---

## Kullanım kuralı

- Önce ilgili komutun ne yaptığını oku, sonra çalıştır.
- Sağlık testi salt okunurdur.
- `sentinel stop` çalışan servisi kapatır; yalnızca özellikle durdurmak istediğinde kullan.
- Kurulum/güncelleme komutları bu dosyaya doğrulanmadan eklenmez.

## 6. A2 — Yaşam döngüsü testi

Bu test servisi başlatır ve en sonunda durdurur. Yalnızca kontrollü test yaparken çalıştır.

Komutları **tek tek** çalıştır ve her çıktıyı not et:

### 6.1 Başlat

```bash
sentinel start
```

Beklenti: SENTINEL başlar veya zaten çalışıyorsa bunu bildirir.

### 6.2 Durumu kontrol et

```bash
sentinel status
```

Beklenti: `/health` üzerinden HTTP OK.

### 6.3 Başlatmayı tekrar dene (idempotency)

```bash
sentinel start
```

Beklenti: İkinci bir sunucu süreci oluşturmadan zaten çalıştığını bildirir.

### 6.4 Tekrar durum kontrolü

```bash
sentinel status
```

Beklenti: Hâlâ HTTP OK.

### 6.5 Durdur

```bash
sentinel stop
```

Beklenti: SENTINEL durdurulur ve health endpoint yanıt vermez.

### 6.6 Son kontrol

```bash
sentinel status
```

Beklenti: Çalışmadığını bildirir. Bu son komutun servis durmuş olduğu için hata koduyla bitmesi normaldir.

> Test tamamlandıktan sonra servisi tekrar kullanmak istersen `sentinel start` komutunu çalıştır.

## 7. A4 — Guvenli guncelleme testi

> **Dikkat:** Bu komut SENTINEL'i kisa sureligine durdurur ve yeni API/web surumunu kurar. Once yeni surumu indirip derler; derleme basarisiz olursa mevcut calisan surume dokunmaz. Dagitimdan sonra servis acilamazsa onceki dosyalari geri yuklemeyi dener. Geri donus yedegi Debian icinde `/opt/sentinel/.backup-...` dizininde korunur.

Termux'a tek seferde yapistir:

```bash
curl -fsSL "https://raw.githubusercontent.com/denisgoksel/Sentinel/main/update-web.sh?v=$(date +%s)" -o "$HOME/update-web.sh" && bash "$HOME/update-web.sh"
```

Beklenen sonuc:
- Derleme basarili olur.
- SENTINEL yeniden baslar.
- `sentinel status` HTTP OK dondurur.

Komut hata verirse ekranda gorunen tum ciktıyı paylas. Yedekleri ve loglari incelemeden elle dosya silme veya yeniden kurulum yapma.

## 8. A5 — Port yapılandırması (prototip kararı)

SENTINEL'in mevcut LG V20 prototipinde port **8080 olarak sabitlenmiştir**. API, Termux başlatıcısı, sağlık kontrolleri ve güncelleme akışı aynı portu kullanır.

- Adres: `http://<cihaz-ip-adresi>:8080`
- Sağlık kontrolü: `http://127.0.0.1:8080/health`
- Node bilgisi: `http://127.0.0.1:8080/api/node`

Şimdilik port değiştirmek için `SENTINEL_PORT` ayarlama; uygulama bunu kullanmaz. Farklı port desteği, merkezi yapılandırma ve çakışma kontrolleri ekleneceği zaman ayrıca ele alınacaktır.

## 9. A5 — 8080 port kararini LG V20'de dogrula

API kodu 8080 sabit port karariyla guncellendi. Yeni kodu telefona almak icin once 7. bolumdeki guvenli guncelleme komutunu calistir. Ardindan Termux'ta:

```bash
sentinel status && curl -fsS http://127.0.0.1:8080/health && echo && curl -fsS http://127.0.0.1:8080/api/node
```

Beklenti: `sentinel status` HTTP OK verir; iki endpoint de `port: 8080` dondurur.

## 10. A6 — Loglama sistemini etkinlestir

Bu adim iki dosyayi gunceller: Termux baslaticisina log komutlarini ekler ve API'nin guvenli istek/uygulama loglarini yeni derlemeye alir. Calisan servis once baslatici guncellenirken durdurulmaz; ardindan guvenli guncelleyici kisa sureli yeniden baslatma yapar.

### 10.1 Termux baslaticisini guncelle

```bash
curl -fsSL "https://raw.githubusercontent.com/denisgoksel/Sentinel/main/fix-launcher.sh?v=$(date +%s)" -o "$HOME/fix-launcher.sh" && bash "$HOME/fix-launcher.sh"
```

Bu komut mevcut API surecini durdurmaz. sentinel komutuna logs alt komutunu ekler. Aktif log dosyasi Termux ana dizininde `$HOME/.sentinel-proot.log` konumundadir. Baslatma sirasinda 512 KiB esigi asilmissa iki eski arsiv dosyasi sirayla tutulur: `.log.1` ve `.log.2`. Uzun sureli calisma sirasinda aktif dosya bu esigi asabilir; rotasyon bir sonraki baslatmada yapilir.

### 10.2 Loglama kodunu derle ve dagit

```bash
curl -fsSL "https://raw.githubusercontent.com/denisgoksel/Sentinel/main/update-web.sh?v=$(date +%s)" -o "$HOME/update-web.sh" && bash "$HOME/update-web.sh"
```

### 10.3 Son loglari goruntule

```bash
sentinel logs
```

Son 100 satiri gosterir. Daha fazla kayit icin:

```bash
tail -n 200 "$HOME/.sentinel-proot.log"
```

Log gizliligi:
- HTTP methodu, yol, durum kodu ve sure kaydedilir.
- Query string, header, cookie, istek govdesi ve mesaj icerigi kaydedilmez.
- Beklenmeyen istek hatalarinda TraceId ve exception turu kaydedilir; exception mesaji yazilmaz.
- Log dosyasi Termux ana dizinindedir; paylasmadan once icerigini gozden gecir.

## 11. Hotspot IP keşfi — tek komutla teşhis

Hotspot'u LG V20'de aç, ardından aşağıdaki **tek satırı** Termux'a yapıştır. Teşhis betiği GitHub'dan indirilir ve çalıştırılır; ayrıca paket kurmaz.

```bash
curl -fsSL "https://raw.githubusercontent.com/denisgoksel/Sentinel/main/diagnose-hotspot.sh?v=$(date +%s)" -o "$HOME/diagnose-hotspot.sh" && bash "$HOME/diagnose-hotspot.sh"
```

Betik Android model/sürümünü, hotspot/Wi-Fi sistem özelliklerini, erişilebilen arayüzleri, IPv4 adres tablosunu, yönlendirme tablosunu ve SENTINEL'in yerel `/api/node` yanıtını toplar. Salt okunurdur; ağ ayarlarını veya SENTINEL servisini değiştirmez.

Çıktının tamamını buraya gönder. Betik dosyası: [diagnose-hotspot.sh](https://github.com/denisgoksel/Sentinel/blob/main/diagnose-hotspot.sh).


## 12. API adres keşfi düzeltmesini yükle

Bu güncelleme `/api/node` yanıtına, isteğin gerçekten hangi IP üzerinden geldiğini de ekler. Android hotspot arayüzü Termux/PRoot tarafından gizlendiğinde, hotspot üzerinden gelen istemcinin kullandığı adresi API'nin tanımasını sağlar.

> **Dikkat:** Güncelleme SENTINEL'i kısa süreliğine durdurup yeniden başlatır. Mevcut güvenli güncelleyiciyi kullanır.

```bash
curl -fsSL "https://raw.githubusercontent.com/denisgoksel/Sentinel/main/update-web.sh?v=$(date +%s)" -o "$HOME/update-web.sh" && bash "$HOME/update-web.sh"
```

Güncelleme tamamlandıktan sonra testi **iPhone'da**, SENTINEL hotspot'una bağlıyken şu adresi açarak yap:

```text
http://192.168.43.1:8080/api/node
```

Beklenti: `addresses` listesinde iPhone'un kullandığı `192.168.43.1` adresi de yer alır ve `requestAddress` bu adresi gösterir. Termux içinden `127.0.0.1` ile yapılan yerel sorgu, yalnızca Termux'un görebildiği arayüzleri gösterebilir; bu Android hotspot adresinin yok olduğu anlamına gelmez.
