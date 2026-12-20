# SENTINEL – Port Tanılama

Bu dosya, LG V20 / Android 8 üzerinde SENTINEL başlatılırken görülen **"Uygun port bulunamadı"** hatasını teşhis etmek içindir.

## Nasıl çalıştırılır?

1. Telefonda Termux'u aç.
2. Komutları **tek tek**, aynen kopyalayıp çalıştır. Komutları Debian kabuğunda değil, normal Termux isteminde çalıştır.
3. Her komutun çıktısını buraya gönder. Hata çıkarsa çıktıyı değiştirmeden paylaş.

## Test 1 – Debian/PRoot içinde Python soket bağlama

```bash
PROOT_NO_SECCOMP=1 proot-distro login debian -- python3 -c 'import socket; s=socket.socket(); s.bind(("0.0.0.0", 8080)); print("PORT 8080 OK"); s.close()'
```

**Beklenen başarılı çıktı:** `PORT 8080 OK`

Hata verirse hata mesajının tamamını paylaş.

## Test 2 – Birden fazla portu ayrı ayrı dene

```bash
PROOT_NO_SECCOMP=1 proot-distro login debian -- python3 -c 'import socket; ports=(8080,8081,8090,8181,8888,9000,10080); exec("for p in ports:\n try:\n  s=socket.socket(); s.bind((\"0.0.0.0\",p)); s.close(); print(str(p)+\": OK\")\n except Exception as e: print(str(p)+\": HATA: \"+repr(e))")'
```

Bu test her portun sonucunu ayrı ayrı yazar. Çıktının tamamını paylaş.

## Test 3 – Python ve PRoot sürüm bilgisi

```bash
proot-distro login debian -- bash -lc 'python3 --version; uname -a; printf "PROOT_NO_SECCOMP=%s\n" "${PROOT_NO_SECCOMP:-unset}"'
```

## Paylaşılacaklar

- Test 1'in çıktısı
- Test 2'nin çıktısı
- Test 3'ün çıktısı

Bu testler yalnızca port açma iznini/PRoot davranışını kontrol eder; SENTINEL sunucusunu başlatmaz ve ayarları değiştirmez.
