# SENTINEL — Yerel HTTPS ve sertifika kurulumu

## Amaç ve güvenlik sınırı

SENTINEL artık isteğe bağlı HTTPS dinleyicisini destekler. TLS sertifikası yapılandırıldığında:

- LAN istemcileri yalnızca HTTPS portundan (varsayılan 8443) bağlanır.
- HTTP portu (varsayılan 8080) yalnızca sunucunun kendi loopback arayüzünde dinler; Termux başlatıcısının sağlık kontrolü için kalır.
- TLS yapılandırılmamış eski prototip modu, mevcut uyumluluk için HTTP'yi tüm arayüzlerde açık tutar. Bu modda parola, davet kodu, oturum token'ı veya özel mesaj kullanma.
- HTTPS, istemci ile SENTINEL düğümü arasındaki trafiği korur; uçtan uca şifreleme değildir. Sunucu mesaj içeriğini okuyabilir.

## 1. Mac üzerinde yerel CA ve düğüm sertifikası oluştur

MacBook'ta depoyu güncelle ve proje kökünde çalış:

```bash
git pull
chmod +x scripts/tls/create-node-certificate.sh
./scripts/tls/create-node-certificate.sh <IPHONE-VE-ANDROIDIN-KULLANACAGI-IP>
```

Örnek: iPhone tarayıcısında düğüme `192.168.43.1` adresiyle ulaşacaksan:

```bash
./scripts/tls/create-node-certificate.sh 192.168.43.1
```

İlk çalıştırmada `$HOME/.sentinel-tls/root-ca.key` ve `root-ca.crt` oluşturulur. Sonraki çalıştırmalar aynı CA'yı kullanıp yeni IP için yeni sunucu sertifikası çıkarır. IP değişirse aynı komutu yeni IP ile yeniden çalıştır; CA'yı yeniden oluşturma.

- `root-ca.crt`: iPhone ve Android istemcilerine kurulacak genel kök sertifika.
- `server-<IP>.pfx`: yalnızca SENTINEL sunucusuna aktarılacak sunucu sertifikası ve özel anahtarı.
- `root-ca.key`: CA özel anahtarıdır; Mac'te çevrimdışı ve güvenli tutulur. Telefona veya GitHub'a asla kopyalanmaz.
- PFX parolasını güçlü ve benzersiz belirle. Parolayı sohbet, GitHub veya komut satırı geçmişinde paylaşma.

Sertifika, tarayıcı adres çubuğunda kullanılacak IP/DNS adı için SAN içerir. Sertifikadaki adres ile istemcinin bağlandığı adres birebir eşleşmelidir.

## 2. iPhone'a CA sertifikasını güvenilir olarak yükle

1. Yalnızca `root-ca.crt` dosyasını AirDrop veya kablo ile iPhone'a aktar.
2. Dosyayı açıp profili yükle.
3. Ayarlar → Genel → Hakkında → Sertifika Güven Ayarları bölümüne gir.
4. SENTINEL Local Root CA için tam güveni etkinleştir.
5. Sertifika SHA-256 parmak izini Mac'teki script çıktısıyla karşılaştır.

iOS sürümüne göre menü isimleri ufak farklılık gösterebilir. Tam güven etkinleştirilmeden yalnızca profili yüklemek yeterli olmayabilir.

## 3. Android'e CA sertifikasını yükle

Android 8'de Ayarlar → Güvenlik → Şifreleme ve kimlik bilgileri → Bir sertifika yükle → CA sertifikası yolunu kullan. Ekran kilidi/PIN istenebilir. Sertifika adını ve parmak izini kontrol et.

Android uygulamalarının kullanıcı tarafından yüklenen CA'lara güvenmesi uygulamanın ağ güvenliği politikasına bağlıdır. Bu nedenle Android tarayıcı testi ayrıca yapılmalıdır; kurulumun her uygulamada otomatik güven sağlayacağı varsayılmaz.

## 4. Sunucu PFX dosyasını LG V20'ye aktar

Yalnızca ilgili `server-<IP>.pfx` dosyasını LG V20'ye aktar. USB/kablo gibi güvenli bir aktarım yöntemi kullan. PFX dosyasını GitHub'a, herkese açık dosya paylaşımına veya düz HTTP sunucusuna yükleme.

Termux'ta paylaşılan depolama iznini daha önce vermediysen:

```bash
termux-setup-storage
```

PFX dosyasını Android'in Download klasörüne koy. Ardından Termux'ta dosyanın adını kendi üretilen IP'ne göre değiştirerek:

```bash
mkdir -p "$HOME/storage/downloads"
ls -l "$HOME/storage/downloads"/server-*.pfx
```

PFX'i Debian PRoot içine kopyala (aşağıdaki örnekte dosya adını kendi dosyanla değiştir):

```bash
proot-distro login debian --bind "$HOME/storage/downloads:/mnt/termux-downloads" -- bash -lc '
mkdir -p /opt/sentinel/secrets
cp /mnt/termux-downloads/server-192.168.43.1.pfx /opt/sentinel/secrets/server.pfx
chmod 600 /opt/sentinel/secrets/server.pfx
'
```

## 5. PFX parolasını korumalı yapılandırmaya yaz

Termux'ta aşağıdaki komutları çalıştır. Parola ekrana yazılmaz ve shell history'ye girmez:

```bash
read -r -s -p "PFX parolasi: " TLS_PASS
echo
proot-distro login debian -- env TLS_PASS="$TLS_PASS" bash -lc '
umask 077
mkdir -p /opt/sentinel/secrets
{
  printf "SENTINEL_HTTPS_PORT=8443\\n"
  printf "SENTINEL_TLS_CERT_PATH=/opt/sentinel/secrets/server.pfx\\n"
  printf "SENTINEL_TLS_CERT_PASSWORD="
  printf "%q\\n" "$TLS_PASS"
} > /opt/sentinel/secrets/tls.env
chmod 600 /opt/sentinel/secrets/tls.env
'
unset TLS_PASS
```

Launcher, `/opt/sentinel/secrets/tls.env` dosyasını başlatma sırasında yükler. Bu dosya ve PFX GitHub'a gönderilmez; updater bu dizine dokunmaz.

## 6. Launcher ve uygulamayı güncelle

Önce yeni launcher'ı kur, sonra uygulamayı güvenli updater ile derleyip dağıt:

```bash
curl -fsSL "https://raw.githubusercontent.com/denisgoksel/Sentinel/main/fix-launcher.sh?v=$(date +%s)" -o "$HOME/fix-launcher.sh" && bash "$HOME/fix-launcher.sh"
curl -fsSL "https://raw.githubusercontent.com/denisgoksel/Sentinel/main/update-web.sh?v=$(date +%s)" -o "$HOME/update-web.sh" && bash "$HOME/update-web.sh"
```

HTTPS etkinse beklenen dinleyiciler:

- `http://127.0.0.1:8080/health` — yalnızca telefonun kendisinden launcher sağlık kontrolü.
- `https://<sertifikadaki-IP>:8443/` — iPhone/Android dashboard.
- `https://<sertifikadaki-IP>:8443/api/node` — düğüm bilgisi.

HTTP üzerinden telefonun LAN IP'sine erişim artık mümkün olmamalı. LAN istemcileri için yalnızca HTTPS kullan.

## 7. IP değişirse

Sunucunun istemcilerin kullandığı IP adresi değişirse eski sertifika adres eşleşmesi hatası verir. Mac'te aynı CA ile yeni IP için sertifika üret, yeni PFX'i telefona aktar ve `server.pfx` dosyasını kontrollü şekilde değiştir. Root CA'yı istemcilerden kaldırıp yeniden kurmak gerekmez.

## 8. İlk doğrulama

Önce Mac üzerinde Release build ve testleri çalıştır. Sonra LG V20'ye dağıtıp:

- `sentinel status` HTTP loopback health kontrolünden geçmeli.
- iPhone Safari, güven uyarısı göstermeden HTTPS dashboard'u açmalı.
- Dashboard bağlantıları HTTPS şemasını korumalı.
- `http://<telefonun-LAN-IP>:8080/health` bağlantısı başarısız olmalı.
- `https://<sertifika-IP>:8443/health` ve `/api/node` başarılı olmalı.

Bu testler geçmeden kimlik bilgisi, davet kodu veya oturum token'ı endpoint'lerini açma.
