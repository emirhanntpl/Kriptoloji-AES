# Güvenli Haberleşme Projesi — Teknik Rapor (KriptoChat)

**Ders:** Kriptoloji (2026–2027)  
**Kurum:** Karadeniz Teknik Üniversitesi · Of Teknoloji Fakültesi · Yazılım Mühendisliği Bölümü  
**GitHub Deposu:** https://github.com/emirhanntpl/Kriptoloji-AES  
**Tarih:** 17 Aralık 2026  

| Grup Üyesi | Adı Soyadı | Öğrenci Numarası | Rolü |
|---|---|---|---|
| 1 | Nurten Kaval | 445879 | Geliştirici |
| 2 | Furkan Aloğlu | 445857 | Geliştirici |
| 3 | Emirhan Topal | 445909 | Takım Kaptanı |

---

## 1. Giriş

Bu projenin amacı, iki istemcinin merkezi bir sunucu üzerinden hem **güvensiz (şifresiz)** hem de **güvenli (şifreli)** biçimde metin ve PDF dosyası paylaşabileceği bir haberleşme sistemi geliştirmek; dört farklı anahtar dağıtım yöntemini (`RSA-2048`, `Diffie-Hellman 2048`, `ECDH P-256`, `ML-KEM-768 / Kyber`) performans ve paket boyutu açısından karşılaştırmak, AES-128 algoritmasını kütüphanesiz sıfırdan kodlayıp hazır kütüphaneyle kıyaslamak ve ağ trafiğini Wireshark ile analiz etmektir.

- **Platform ve Dil:** C# / **.NET 10** (`net10.0` ve Windows istemcileri için `net10.0-windows` Windows Forms).
- **Kullanılan Kütüphaneler ve Sürümleri:**
  - `BouncyCastle.Cryptography` **`2.7.0`** (RFC 7919 `ffdhe2048` Diffie-Hellman ve NIST FIPS 203 `ML-KEM-768` işlemleri için).
  - **.NET 10 `System.Security.Cryptography`** (RSA-2048/3072 OAEP-SHA256, ECDH/ECDSA P-256, HKDF-SHA256, HMAC-SHA256, AES-GCM, DPAPI).
  - `System.Net.Sockets` (TCP soket iletişimi) ve `System.Text.Json` (UTF-8 JSON serileştirme).
- **Özel Uygulama:** Veri şifrelemesinde hazır AES yerine kütüphanesiz yazılmış **`ManualAes128`** sınıfı CTR modunda kullanılmıştır.

---

## 2. Sistem Mimarisi

İstemciler birbirine doğrudan bağlanmaz; tüm bağlantılar TCP `6161` portu üzerinden `ChatServer` uygulamasına açılır. Her uygulama paketi **4 bayt little-endian uzunluk öneki + UTF-8 JSON** çerçevesiyle taşınır.

```text
+-----------------------+          TCP :6161          +-----------------------+          TCP :6161          +-----------------------+
|      İstemci 1        | <=========================> |      ChatServer       | <=========================> |      İstemci 2        |
| (ChatClient /         |    4B Uzunluk + JSON        |  (192.168.x.A : 6161) |    4B Uzunluk + JSON        | (ChatClient /         |
|  SecureChatConsole)   |                             |  - KeyExchange        |                             |  SecureChatConsole)   |
| (192.168.x.B)         |                             |  - HMAC Doğrulama     |                             | (192.168.x.B)         |
+-----------------------+                             |  - CTR+HMAC Relay     |                             +-----------------------+
                                                      +-----------------------+
```

- **Bilgisayar A (Sunucu):** `[İşletim Sistemi / LAN IP: 192.168.x.x]` — `ChatServer` + Wireshark
- **Bilgisayar B (İstemciler):** `[Windows / LAN IP: 192.168.x.y]` — 2 adet `ChatClient` / `SecureChatConsole` + Wireshark

**Çalışma Modları:**
1. **Güvensiz Mod (`ChatClient`):** Mesajlar düz JSON, PDF dosyaları Base64 olarak şifresiz gider; sunucu ham paketi diğer istemciye iletir.
2. **Standart Güvenli Mod (`SecureChatConsole --standard`):** İstemci–sunucu arasında seçilen yöntemle AES-128 oturum anahtarı kurulur; trafik `ManualAes128` (CTR) + `HMAC-SHA256` ile korunur. Sunucu veriyi çözer, konsola yazar (PDF'i `ReceivedFiles/` içine kaydeder) ve alıcının oturum anahtarıyla yeniden şifreleyip gönderir.
3. **Uçtan Uca Şifreli Mod (`SecureChatConsole --secure`):** Bağlantı katmanındaki AES-128 CTR + HMAC korumasına ek olarak, gönderici her doğrulanmış alıcı için `AES-256-GCM + ECDSA P-256` imzalı zarf (`sealed`) oluşturur. Sunucu yalnızca zarfı iletir, içeriği çözemez.

---

## 3. Güvenli Mod Akışı

Güvenli bağlantı açıldığında istemci ile sunucu arasında 4 adımlı anahtar paylaşımı ve çift taraflı doğrulama yürütülür:

```text
İstemci                                                    Sunucu (ChatServer)
   |                                                              |
   |--- (1) key-exchange-init (Mode="secure", Method=RSA/DH/...) >|
   |                                                              |  [32 bayt rastgele Salt + sunucu anahtar çifti üret]
   |<-- (2) key-exchange-public (PublicKey, Base64(Salt)) --------|
   |                                                              |
   |  [16 bayt AES-128 anahtarını elde et + clientProof hesapla]  |
   |--- (3) key-exchange-response (Content, Proof=HMAC_client) -->|
   |                                                              |  [AES anahtarını elde et + clientProof doğrula]
   |                                                              |  [Session.SetAesKey + serverProof hesapla]
   |<-- (4) key-exchange-ack (Content="OK", Proof=HMAC_server) ---|
   |                                                              |
   |  [serverProof doğrula -> Güvenli oturum aktif]               |
   |                                                              |
   |=== secure-data (AES-128 CTR + HMAC-SHA256) =================>|  [client-to-server ile çöz, kontrol et]
   |                                                              |  [alıcının anahtarı + server-to-client ile şifrele]
   |                                                              |=== secure-data ==> Alıcı İstemci
```

**Anahtar Doğrulama Kanıtı (`KeyConfirmationService`):**  
İki taraf da aynı 16 baytlık AES anahtarına sahip olduğunu doğrulamak için `HMAC-SHA256` ile `key-confirmation/v1:{method}:{role}:{Base64(salt)}` mesajını hesaplar (`role` değerleri `client` ve `server`) ve sabit zamanlı (`FixedTimeEquals`) karşılaştırır.

**Sunucu Yönlendirme Mekanizması (`AesEncryptionService` + `SecureChatServer`):**  
Oturum anahtarından `HKDF-SHA256` ile iki yön için ayrı anahtar türetilir (`client-to-server` ve `server-to-client`). Her yönde ilk 16 bayt `ManualAes128` CTR anahtarı, sonraki 32 bayt `HMAC-SHA256` bütünlük anahtarı olarak kullanılır. Göndericiden gelen `secure-data` paketi önce HMAC ile doğrulanır, sonra çözülür ve her alıcı için o alıcının kendi oturum anahtarıyla yeniden şifrelenerek iletilir.

---

## 4. Anahtar Dağıtım Yöntemleri

### Yöntemlerin Kısa Açıklaması
- **RSA-2048:** Sunucu 2048-bit RSA anahtar çifti üretir, PEM açık anahtarı gönderir. İstemci rastgele 16 bayt AES-128 anahtarı üretip `RSA-OAEP (SHA-256)` ile şifreleyerek sunucuya taşır.
- **Diffie-Hellman (2048-bit):** RFC 7919 `ffdhe2048` grubunda iki taraf da açık anahtar üretip paylaşır; ortak sırdan `HKDF-SHA256` (`salt` + sabit `info`) ile 16 bayt AES anahtarı türetilir.
- **ECC (ECDH P-256):** Eliptik eğri (`nistP256`) üzerinde iki taraf geçici anahtar çifti üretir, DER SPKI açık anahtarlarını paylaşır ve 32 baytlık ham ortak sırdan `HKDF-SHA256` ile 16 bayt AES anahtarı üretilir.
- **Kyber (ML-KEM-768):** Standartlaştırılmış post-kuantum KEM (`FIPS 203`). Sunucu 1184 baytlık açık anahtar üretir, istemci `Encapsulate` ile 1088 baytlık kapsül (`ciphertext`) ve 32 baytlık ortak sır oluşturur, sunucu `Decapsulate` ile aynı sırrı açar; her iki taraf `HKDF-SHA256` ile 16 bayt AES anahtarı türetir.

### Performans ve Paket Boyutu Tablosu (10 Ölçüm Ortalaması — `CryptoBenchmark`)

*Kaynak: `CryptoBenchmark/REPORT.md`, `CryptoBenchmark/Results/algorithm-summary.csv` ve `network-summary.csv` (1 ısınma + 10 ölçüm, Fedora 44 / Intel i5-12500H, `127.0.0.1:6161` Release koşusu).*

| Yöntem | Anahtar Üretim Ort. (ms) | Yerel Değişim Ort. (ms) | TCP Handshake Ort. (ms) | TCP Uygulama Paketi Ort. (B) | Ham Kripto Yükü (B) |
|---|---:|---:|---:|---:|---:|
| **RSA-2048** | 34,104 | 0,794 | 103,517 | 1404,0 | 550 (294 DER + 256 CT) |
| **DH-2048** | 5,385 | 7,233 | 92,053 | 1285,5 | 544 (256 + 256 + 32 salt) |
| **ECDH P-256** | **0,068** | **0,193** | **83,686** | **808,5** | **214** (91 + 91 + 32 salt) |
| **ML-KEM-768** | 0,304 | 0,749 | 83,865 | 3796,5 | 2304 (1184 + 1088 + 32 salt) |

> **Not:** `TCP Uygulama Paketi Ort. (B)` dört handshake mesajının (Init, Public, Response, ACK) UTF-8 JSON + 4 bayt uzunluk başlığı toplamıdır; TCP/IP başlıkları hariçtir. `TCP Handshake` süresi ise yerel kripto + JSON/Base64 + HMAC + OS zamanlamasını birlikte içerir.

### Sonuçların Yorumu
- **ECDH P-256**, hem anahtar üretiminde (`0,068 ms`) hem yerel değişimde (`0,193 ms`) hem de ağ paket boyutunda (`808,5 B`) en hızlı ve en hafif yöntemdir.
- **RSA-2048**, özellikle 2048-bit asal sayı arama maliyeti nedeniyle anahtar üretiminde en yavaş ve en değişken (`14,164–74,459 ms`) yöntem olmuştur.
- **DH-2048**, üretimde RSA'dan hızlı olsa da 2048-bit modüler üs alma nedeniyle iki taraflı ortak sır hesaplamasında (`7,233 ms`) en yüksek yerel değişim süresine sahiptir.
- **ML-KEM-768**, klasik yöntemlerden belirgin biçimde büyük paket (`3796,5 B`) taşımasına rağmen işlem hızı olarak (`0,304 ms` üretim) RSA ve DH'nin çok önündedir.

### Kuantum Dayanıklılığı
Büyük ölçekli ve hata toleranslı bir kuantum bilgisayarda **Shor algoritması**; RSA'nın tam sayı çarpanlara ayırma problemini, DH ve ECDH'nin ise ayrık logaritma problemlerini polinom zamanda çözebildiği için bu üç klasik yöntem kuantuma dayanıklı değildir. **ML-KEM-768 (Kyber)** ise kafes tabanlı **Module-LWE** probleminin zorluğuna dayanır ve bilinen verimli bir kuantum saldırısı bulunmadığından NIST FIPS 203 kapsamında kuantum sonrası (post-kuantum) standart olarak kullanılmaktadır.

---

## 5. Manuel AES

### Seçilen Parametreler ve Kodlanan Adımlar
Projede veri şifrelemesi için [`CryptoKeyExchange/Algorithms/ManualAes128.cs`](CryptoKeyExchange/Algorithms/ManualAes128.cs) sınıfı hazır kriptografi kütüphanesi kullanılmadan sıfırdan yazılmıştır:
- **Standart ve Boyutlar:** AES-128 (128-bit / 16 bayt blok, 128-bit / 16 bayt anahtar, **10 tur**, $4 \times 4$ sütun öncelikli `State` matrisi).
- **Kodlanan Bileşenler:**
  1. `ExpandKey`: 16 baytlık ana anahtardan `RotWord`, `SubWord` (S-Box) ve `Rcon` sabitleriyle 11 adet tur anahtarı (176 bayt) üretimi.
  2. `AddRoundKey`: State matrisi ile ilgili turun 16 baytlık anahtarının XOR'lanması.
  3. `SubBytes`: 256 elemanlı sabit AES S-Box tablosuyla doğrusal olmayan bayt ikamesi (*confusion*).
  4. `ShiftRows`: 0–3. satırların sırasıyla 0, 1, 2 ve 3 bayt sola dairesel kaydırılması (*permütasyon / diffusion*).
  5. `MixColumns`: $GF(2^8)$ sonlu cisminde $x^8 + x^4 + x^3 + x + 1$ (`0x1B` indirgemesi) ile sütunların sabit matris çarpımı (`Mul2`, `Mul3`). **10. (son) turda uygulanmaz.**

### Aynı Girdi İçin Manuel ve Kütüphaneli Çıktı Karşılaştırması
Karşılaştırma kodu [`CryptoBenchmark/ManualAesComparison.cs`](CryptoBenchmark/ManualAesComparison.cs) (`dotnet run --project CryptoBenchmark -- manual-aes`) ile çalıştırılmış ve şu gerçek çıktılar alınmıştır:

- **NIST FIPS 197 Test Vektörü:**  
  Anahtar `2B7E151628AED2A6ABF7158809CF4F3C`, Girdi `3243F6A8885A308D313198A2E0370734` → Beklenen ve `ManualAes128` çıktısı birebir **`3925841D02DC09FBDC118597196A0B32`** (`True`).

- **Aynı Girdi (`GuvenliMesaj1234`, 16 bayt) ve Anahtar (`KriptolojiAnahtr`, 16 bayt):**

| Yöntem / Ayar | Çıktı Uzunluğu | Hex Çıktı | Eşleşme |
|---|---:|---|---|
| `ManualAes128.EncryptBlock` (ECB, Padding yok) | 16 B | `58746CB870D98EDA8F56BFCCC09DAF73` | Referans |
| `Aes.Create()` (`ECB`, `PaddingMode.None`) | 16 B | `58746CB870D98EDA8F56BFCCC09DAF73` | **%100 Eşit (`True`)** |
| `Aes.Create()` (`ECB`, `PaddingMode.PKCS7`) | 32 B | `58746CB870D98EDA8F56BFCCC09DAF73` + `655F048CD22D394CB9A2BA154DA8CAB8` | İlk 16 B eşit |
| `Aes.Create()` (`CBC`, `PKCS7`, `IV-1`) | 32 B | `816328A82AD670E8A1CD3A6B91F11D882B6FCCE9F8C9B378EA36C77DB1E9FFB9` | Farklı |
| Manuel `CBC + PKCS7` (`ManualAes128` + aynı `IV-1`) | 32 B | `816328A82AD670E8A1CD3A6B91F11D882B6FCCE9F8C9B378EA36C77DB1E9FFB9` | **Kütüphaneyle %100 Eşit (`True`)** |

*(Ayrıca iki özdeş 16 baytlık bloktan oluşan `"BLOK_AYNI_123456BLOK_AYNI_123456"` girdisinde Manuel ECB her iki blokta da aynı `359535FAC61592727E01B083587FE93E` çıktısını verirken; CBC ve projede kullanılan CTR modlarında iki bloğun çıktısı tamamen farklıdır.)*

### Farkların Nedenleri (Padding, Çalışma Modu, IV)
1. **Padding (`None` vs `PKCS#7`):** AES blok şifreleyicisi yalnızca 16 baytlık tam bloklarla çalışır. Ham `ManualAes128` padding yapmaz. `Aes.Create()` ise varsayılan olarak `PKCS#7` kullanır; veri 16 baytın katı değilse eksik bayt sayısı kadar dolgu ekler (ör. 7 baytlık `"Merhaba"` → 16 bayt), **veri tam 16 bayt olsa bile** çözmede belirsizlik oluşmaması için sona 16 adet `0x10` baytından oluşan tam bir ek blok ekler (16 B → 32 B).
2. **Çalışma Modu (`ECB` vs `CBC` vs `CTR`):** `ECB` her bloğu bağımsız şifrelediği için aynı düz metin blokları aynı ciphertext bloklarını üretir ve veri desenlerini sızdırır. `Aes.Create()` varsayılanı olan `CBC` modunda her blok şifrelenmeden önce önceki şifreli blokla XOR'lanır. Projemizdeki `AesEncryptionService` ise `ManualAes128.EncryptBlock` fonksiyonunu **CTR (Counter)** modunda kullanır; 12 baytlık rastgele `Nonce` + 4 baytlık sayaç şifrelenip veriyle XOR'landığı için padding gerekmez ve şifreli veri düz metinle aynı uzunlukta kalır.
3. **IV / Nonce:** `CBC` modunda ilk blok rastgele 16 baytlık bir `IV` ile XOR'lanır (`IV-1` ve `IV-2` aynı girdide bambaşka çıktılar verir). Bu rastgelelik aynı anahtar ve aynı mesajın her gönderimde farklı görünmesini (semantik güvenliği) sağlar.

---

## 6. Wireshark Analizi

> İki fiziksel bilgisayar (Bilgisayar A ve Bilgisayar B) arasında alınacak gerçek `.pcapng` ekran görüntüleri ve paket gözlemleri [Wireshark/README.md](Wireshark/README.md) şablonuna göre bu bölüme eklenecektir.

---

## 7. Karşılaşılan Sorunlar ve Çözümler

1. **Güvensiz Modda İlk Bağlantı Kaydı:** `ChatClient` bağlanırken açılış paketi (`session-init`) göndermediği için sunucu istemciyi ancak ilk mesaj gönderildiğinde broadcast listesine ekliyordu. Test sırasında her iki istemciden başlangıç mesajı gönderilerek bu durum doğrulandı.
2. **Büyük PDF ve Manuel AES CTR Maliyeti:** `AesEncryptionService.TransformCtr` her 16 baytlık blok için `ManualAes128.EncryptBlock` çağırırken her blokta tur anahtarlarının yeniden genişletilmesi yüksek bellek tahsisine yol açtığından, istemci/sunucu PDF boyut sınırı 20 MB ile sınırlandırıldı ve Wireshark deneylerinde küçük test PDF'i kullanıldı.
3. **Release / Debug Test Yolu Farkı ve Güvenlik Duvarı:** Entegrasyon PDF testi başlangıçta sabit `Debug` klasörüne baktığı için `Release` sunucuda başarısız oluyordu; derleme yapılandırmasına göre dinamik yol çözüldü. İki bilgisayarlı testlerde sunucu makinede TCP `6161` portu güvenlik duvarından açıldı.
4. **Kimlik Doğrulama (MITM) Sınırı:** İlk standart güvenli modda HMAC kanıtı yalnızca iki tarafın aynı anahtara sahip olduğunu doğruluyor ancak kimlik doğrulaması sağlamıyordu. Bunun için `SecureChatConsole` içine kalıcı ECDSA P-256 kimliği (Windows DPAPI) ve 32 haneli parmak izi doğrulaması (`Trust`) eklendi.

---

## 8. Sonuç

Bu proje kapsamında istemci-sunucu mimarisi üzerinde hem güvensiz hem de kriptografik olarak korunan sohbet/PDF aktarımı başarıyla çalıştırılmıştır. Ölçümler sonucunda:
- **Hız ve bant genişliğinin kritik olduğu klasik sistemlerde:** `ECDH P-256` en düşük işlem süresi ve en küçük paket boyutuyla en verimli seçenektir.
- **Kuantum sonrası güvenliğin öncelikli olduğu senaryolarda:** Daha büyük anahtar/kapsül boyutuna rağmen yüksek işlem hızı sunan `ML-KEM-768 (Kyber)` tercih edilmelidir.
- **Klasik RSA-2048 ve DH-2048:** Eğitim ve uyumluluk açısından sade olmakla birlikte sırasıyla anahtar üretim hızı ve işlem maliyeti bakımından ECDH'nin gerisinde kalmaktadır.
- Sıfırdan kodlanan `ManualAes128` uygulaması, standart test vektörü ve .NET kütüphanesiyle birebir doğrulanmış; çalışma modu (`ECB`/`CBC`/`CTR`), `PKCS#7` padding ve `IV/Nonce` kavramlarının pratik farkları deneysel olarak kanıtlanmıştır.

---

## 9. Görev Dağılımı

| Üye | Öğrenci No | Gerçekleştirilen Görevler ve GitHub Katkıları |
|---|---|---|
| **Nurten Kaval** | 445879 | `ChatClient` masaüstü istemci arayüzü (`MainForm`), TCP soket iletişim altyapısı (`NetworkService`) ve PDF dosya okuma/yazma servisi (`FileService`); kütüphanesiz sıfırdan AES-128 algoritması (`ManualAes128`); Manuel AES vs .NET `Aes` karşılaştırma modülü (`ManualAesComparison`); `README.md` ve Teknik Rapor dokümantasyonu. |
| **Furkan Aloğlu** | 445857 | `CryptoKeyExchange` kütüphanesi (`RsaKeyExchange`, `DhKeyExchange`, `EcdhKeyExchange`, `KyberKeyExchange` [ML-KEM-768], `KeyDerivationService`); `CryptoBenchmark` yerel ve TCP performans ölçüm altyapısı, CSV/JSON ham verileri ve benchmark raporu; Wireshark yakalama rehberi (`Wireshark/README.md`). |
| **Emirhan Topal** *(Takım Kaptanı)* | 445909 | `ChatServer` TCP sunucu mimarisi (`SecureChatServer`, `ClientSession`, `KeyExchangeService`, `KeyConfirmationService`); `ManualAes128` kullanan CTR+HMAC şifreleme ve yönlendirme servisleri (`AesEncryptionService`, `RelayService`); `ChatServerTest` entegrasyon testleri; `SecureChatConsole` (**KriptoChat**) modern arayüzü, DPAPI kalıcı kimlik yönetimi (`IdentityProfile`) ve alıcı başına E2EE zarflama (`Endpoint`, `Trust`). |

---

## Ekler

### Kaynakça
1. NIST FIPS 197 — *Advanced Encryption Standard (AES)*.
2. NIST FIPS 203 — *Module-Lattice-Based Key-Encapsulation Mechanism Standard (ML-KEM)*.
3. RFC 5869 — *HMAC-based Extract-and-Expand Key Derivation Function (HKDF)*.
4. RFC 7919 — *Negotiated Finite Field Diffie-Hellman Ephemeral Parameters for TLS* (`ffdhe2048`).
5. BouncyCastle.Cryptography for .NET (`2.7.0`) Dokümantasyonu.
6. Microsoft .NET 10 `System.Security.Cryptography` API Dokümantasyonu.
7. Wireshark User's Guide (`CaptureFilters`, `DisplayFilters`, `FollowTCPStream`).

### Wireshark `.pcapng` Dosya Listesi *(Fiziksel İki Bilgisayar Yakalamaları)*
- `Wireshark/unsecure/client.pcapng` & `Wireshark/unsecure/server.pcapng`
- `Wireshark/rsa/client.pcapng` & `Wireshark/rsa/server.pcapng`
- `Wireshark/dh/client.pcapng` & `Wireshark/dh/server.pcapng`
- `Wireshark/ecdh/client.pcapng` & `Wireshark/ecdh/server.pcapng`
- `Wireshark/kyber/client.pcapng` & `Wireshark/kyber/server.pcapng`
