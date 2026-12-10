# Anahtar değişimi karşılaştırma raporu

## Kapsam ve tamamlanma durumu

Bu rapor, [#7 anahtar değişimi](https://github.com/emirhanntpl/Kriptoloji-AES/issues/7) ve [#8 performans ölçümü](https://github.com/emirhanntpl/Kriptoloji-AES/issues/8) gereksinimleri için mevcut implementasyonları inceler. Kaynak tabanı `15df77b8a8a687a059f5696173107be7c8e3ba2d`, dal `feature/key-exchange-benchmark`; bu rapor ve benchmark eklemeleri henüz commit edilmemiştir.

Dört algoritma için 40 yerel tur ve gerçek sunucu sürecine 40 ayrı TCP handshake ölçülmüştür. Her algoritmanın ayrıca bir ısınma turu vardır; bu turlar sonuçlara dahil değildir. Ağ deneyi aynı bilgisayarda `127.0.0.1:6161` üzerinden yapılmıştır. İki fiziksel bilgisayarda Wireshark kaydı **henüz yapılmamıştır**; #8'in bu kabul koşulu açık kalmaktadır. Kayıt adımları [Wireshark rehberindedir](../Wireshark/README.md).

## Mevcut kaynakların incelenmesi

Eski proje haritası yerine `CryptoKeyExchange`, `ChatServer`, `ChatServerTest` ve `SecureChatConsole` kaynakları esas alınmıştır. Çalışan kriptografi ve sunucu kodu değiştirilmemiştir.

| Yöntem | Anahtar üretimi ve constructor | Public key dışa aktarımı | Private key saklama |
|---|---|---|---|
| RSA-2048 | `RsaKeyExchange` constructor'ı anahtar üretmez. `GenerateKeys()` → `RSA.Create(2048)`. Sağlayıcının olası lazy üretimini kapsamak için ilk export ölçüm içindedir. | `ExportPublicKey(RSA)` → PEM SubjectPublicKeyInfo; boyut karşılaştırmasında aynı anahtarın DER SPKI karşılığı kullanılır. | Çağırana dönen `RSA` nesnesinde; `using` ile dispose edilir. |
| DH ffdhe2048 | `DhKeyExchange()` constructor'ı Bouncy Castle `GenerateKeyPair()` çağırır; wrapper seviyesinde lazy değildir. | `ExportPublicKey()` → 256 bayt, sabit uzunluklu unsigned büyük endian Y. | Nesnenin private readonly `DHPrivateKeyParameters` alanında. |
| ECDH P-256 | Nesne alanı başlatılırken `ECDiffieHellman.Create(nistP256)` çağrılır. İlk export da ölçülür; yalnızca boş constructor süresi raporlanmaz. | `ExportPublicKey()` → 91 bayt DER SPKI. | Private readonly `ECDiffieHellman` alanında; `IDisposable`. |
| ML-KEM-768 | `KyberKeyExchange.KeyGen()` gerçek `GenerateKeyPair()` çağrısını yapar. Private constructor hazır private-key nesnesini saklar. | `ExportPublicKey()` → 1184 bayt ham açık anahtar. | Private readonly `MLKemPrivateKeyParameters` alanında. |

DH ve ML-KEM wrapper'ları private-key nesneleri için deterministik temizleme API'si sunmaz. Benchmark, erişebildiği AES anahtarlarını ve ortak sır byte dizilerini `finally` içinde sıfırlar; anahtarları veya ortak sırları konsola/CSV'ye yazmaz.

## RSA-2048 çalışma mantığı

Sunucu 2048 bit RSA anahtar çifti üretip açık anahtarı PEM olarak iletir. İstemci kriptografik rastgele üreteçle 16 bayt AES anahtarı oluşturur ve `EncryptKey()` ile RSA-OAEP/SHA-256 kullanarak şifreler. Sunucu `DecryptKey()` ile kendi private key'i üzerinden aynı 16 baytı elde eder. Yerel ölçümde iki anahtar sabit zamanlı karşılaştırılır.

Bu, seçilen AES anahtarının RSA ile **taşınmasıdır**. RSA dalı HKDF çağırmaz. Sunucunun gönderdiği 32 bayt salt, RSA'da HMAC anahtar doğrulama mesajında kullanılır. Her oturum için yeni sunucu RSA nesnesi oluşturulur; uzun ömürlü kimlik anahtarı veya sertifika mekanizması mevcut değildir.

## Diffie-Hellman çalışma mantığı

`DhKeyExchange` RFC 7919 `ffdhe2048` grubunu kullanır. İki taraf ayrı private/public değerler üretir, public değerleri değiştirir ve `DeriveKey(peerPublicKey, salt)` çağırır. Bouncy Castle `DHBasicAgreement` ortak sırrı hesaplar. Bu fonksiyon ortak sırrı 256 bayt biçimine getirip HKDF-SHA256 ile 16 bayt AES anahtarına dönüştürür; ham sır sonunda silinir.

DH'nin HKDF `info` değeri kaynakta sabittir: `CryptoKeyExchange/DH/ffdhe2048/HKDF-SHA256/AES-128/v1`. İki taraf aynı salt ve bağlamı kullanır. Public değerler açık olarak paylaşılır; private değer ve ortak sır ağdan gönderilmez.

## ECDH çalışma mantığı

`EcdhKeyExchange` P-256 eğrisi üzerinde iki ayrı anahtar çifti oluşturur. DER SPKI public key karşılıklı aktarılır. `DeriveSharedSecret()` gelen anahtarın P-256 eğrisinde olduğunu ve DER verisinin tamamının tüketildiğini doğrulayıp `DeriveRawSecretAgreement()` ile 32 bayt ham ortak sır döndürür.

`KeyDerivationService.DeriveKey(secret, salt)` HKDF-SHA256 ile AES-128 anahtarını üretir. ECDH dalında mevcut çağrı `info` parametresi vermemektedir; benchmark bu sözleşmeyi aynen kullanır. Ortak sır kullanım sonunda temizlenir.

## Kyber / ML-KEM-768 çalışma mantığı

Projede `KyberKeyExchange` adı kullanılsa da uygulanan algoritma eski Kyber sürümü değil, Bouncy Castle üzerinden standart **ML-KEM-768**'dir. Sunucu `KeyGen()` ile bir anahtar çifti üretir. İstemci `Encapsulate(publicKey)` ile ciphertext ve 32 bayt shared secret üretir. Yalnızca ciphertext sunucuya gönderilir; sunucu `Decapsulate(ciphertext)` ile aynı sırrı elde eder. Her taraf aynı salt ile `KeyDerivationService` kullanarak 16 bayt AES anahtarı türetir; `info` verilmez.

ML-KEM-768 için standart boyutlar public key 1184, ciphertext 1088 ve shared secret 32 bayttır. Standarttaki private-key kodlaması 2400 bayttır; bu benchmark private key'i dışarı aktarmaz veya taşımaz. Kaynak: [FIPS 203, Tablo 3](https://nvlpubs.nist.gov/nistpubs/fips/NIST.FIPS.203.pdf).

Doğru uzunlukta değiştirilmiş ciphertext, ML-KEM'in örtük reddi nedeniyle farklı bir shared secret üretebilir. Bu nedenle yalnızca decapsulation çağrısının dönmesi başarı sayılmaz; burada türetilen anahtarlar veya ağdaki HMAC kanıtı doğrulanır.

## AES-128 ve HKDF kullanım amacı

AES anahtarı bütün dallarda 16 bayttır. RSA dalında rastgele seçilip şifrelenerek taşınır. DH/ECDH/ML-KEM dallarında ortak sırdan HKDF-SHA256 ile türetilir. HKDF'nin extract ve expand aşamaları ortak sır malzemesini hedef uzunlukta anahtara dönüştürür. Salt gizli değildir; `info` kullanım bağlamını ayırabilir. KDF, karşı tarafın kimliğini doğrulamaz ve zayıf bir kaynağı sınırsız güvenli hale getirmez. Kaynak: [RFC 5869, bölümler 2 ve 3](https://www.rfc-editor.org/rfc/rfc5869.html).

## Anahtar doğrulaması ve ACK

`KeyExchangeService` dört algoritmanın sunucu çağrılarını birleştirir. `SecureChatServer` şu dört uygulama mesajını kullanır:

| Sıra | Yön | Type | Temel içerik |
|---|---|---|---|
| 1 | İstemci → sunucu | `key-exchange-init` | `Mode=secure`, seçilen `Method` |
| 2 | Sunucu → istemci | `key-exchange-public` | RSA PEM veya Base64 public key, Base64 32 bayt salt |
| 3 | İstemci → sunucu | `key-exchange-response` | Base64 RSA ciphertext / DH public / ECDH public / ML-KEM ciphertext ve istemci kanıtı |
| 4 | Sunucu → istemci | `key-exchange-ack` | `Content=OK` ve sunucu kanıtı |

Protokolde ECDH'nin yöntem adı `ECC`, ML-KEM'in yöntem adı `KYBER`'dir. `KeyConfirmationService` şu verinin HMAC-SHA256 değerini AES anahtarıyla hesaplar:

```text
key-confirmation/v1:{method}:{role}:{Base64(salt)}
```

`role`, istemci için `client`, sunucu için `server` olur. Sunucu istemci kanıtını doğrulamadan oturumu güvenli saymaz; istemci de ACK içindeki sunucu kanıtını sabit zamanlı karşılaştırmadan handshake'i tamamlamaz. Başarılı HMAC iki tarafın aynı anahtara sahip olduğunu destekler; **kimlik doğrulaması değildir**. Bu mekanizma tek başına aktif MITM saldırısını önlediği iddiasını desteklemez. Kimliği doğrulanmış anahtar dağıtımı/sertifika veya eşdeğer bir tasarım ayrıca gerekir.

## Ölçüm ortamı ve metodoloji

- Tarih: 10 Aralık 2026, Türkiye saatiyle yerel ölçüm 15:20:28; TCP ölçümü 15:20:44–15:20:48. JSON dosyalarında zaman UTC olarak saklanır.
- İşletim sistemi: Fedora Linux 44 Workstation, x64.
- İşlemci: Intel Core i5-12500H; uygulamanın gördüğü mantıksal işlemci sayısı 16.
- SDK: .NET 10.0.405; runtime: .NET 10.0.16; BouncyCastle.Cryptography 2.7.0.
- Derleme: Release; `Stopwatch` yüksek çözünürlüklü, frekans 1.000.000.000 tick/s.
- Ağ: aynı bilgisayarda ayrı Release sunucu süreci; `127.0.0.1:6161`. Sunucu ortamı protokolle toplanmaz; bu deneyde istemciyle aynı makine/runtime kullanılmıştır.
- Yerel RunId: `1d929158416f41d9b18a32f77a08bfef`.
- TCP RunId: `5bd9b102bbc449dd93e0ff0fa538cf7f`.

Sunucu süreci, kayıtlı TCP koşusundan önce geliştirme doğrulamasında da kullanılmıştır; ayrıca her yöntemin bir kaydedilmeyen ısınma handshake'i vardır. Sonuçlar soğuk sunucu başlangıç maliyeti değildir.

Her algoritma için bir ısınma + 10 ölçüm yapılır; ölçüm sırası RSA, DH, ECDH, ML-KEM'dir. Her tur yeni anahtarlar kullanır. Yerel üretim süresi **public export'u da içerir**. RSA/ML-KEM için bir alıcı anahtar çifti, DH/ECDH için iki tarafın toplam anahtar üretimi ölçülür. Dolayısıyla süreler tek bir anahtar çiftinin birebir maliyet karşılaştırması değildir.

Değişim süresi RSA'da PEM import, rastgele AES anahtarı üretimi, şifreleme ve çözmeyi kapsar. Diğer dallarda salt üretimi, iki tarafın ortak sır/anahtar hesaplamaları ve kullanılan HKDF işlemleri dahildir. ML-KEM'de encapsulation + decapsulation ve iki KDF çağrısı dahildir. Son eşitlik kontrolü, sonuç nesnesi oluşturma, konsol, CSV ve dosya işlemleri süre dışında kalır. Ham sırların helper içinde temizlenmesi helper maliyetinin parçasıdır; son AES anahtarı temizliği ölçüm dışındadır.

TCP süresi bağlantı kurulduktan sonra, init JSON serileştirmesinden önce başlar ve ACK HMAC doğrulamasından sonra biter. TCP bağlantı kurulma süresi ayrı sütundadır. Handshake süresi sunucu/istemci kriptografisi, JSON/Base64, HMAC, işlem zamanlaması ve ağ beklemesini birlikte kapsar; **saf ağ gecikmesi değildir**. Yerel süreyi bundan çıkarıp kesin RTT veya ağ gecikmesi hesaplamak doğru olmaz. Saf RTT/taşıma gecikmesi bu çalışmada ayrıca ölçülmemiştir.

Mevcut istemciyle uyum için header ve JSON iki ayrı `WriteAsync` ile gönderilir, `NoDelay=false` kalır. TCP davranışı ve işletim sistemi zamanlaması sonuçları etkileyebilir; yaklaşık 83 ms taban süreyi yalnızca kriptografiye bağlayamayız. Paket kaydı olmadan bunun nedenini kesinleştirmiyoruz. Bir ısınma ve 10 tur ders gereksinimini karşılar; JIT, GC, CPU güç yönetimi ve arka plan yükünün etkilerini tamamen ortadan kaldırmaz. Bunlar tek makine/tek koşu sonuçlarıdır; geniş güven aralığı veya evrensel sıralama iddiası yoktur.

## Performans karşılaştırması

Tablodaki süreler milisaniyedir ve `ortalama / minimum / maksimum` sırasındadır. Kaynak: [yerel özet CSV](Results/algorithm-summary.csv), [40 ham tur](Results/algorithm-raw-results.csv).

| Algoritma | Üretim ort / min / maks (ms) | Değişim ort / min / maks (ms) |
|---|---:|---:|
| RSA-2048 | 34.104 / 14.164 / 74.459 | 0.794 / 0.767 / 0.852 |
| DH-2048 | 5.385 / 5.182 / 5.609 | 7.233 / 6.105 / 8.726 |
| ECDH P-256 | 0.068 / 0.059 / 0.092 | 0.193 / 0.184 / 0.207 |
| ML-KEM-768 | 0.304 / 0.272 / 0.377 | 0.749 / 0.642 / 1.294 |

Bu koşuda ECDH hem yerel süre hem public-key boyutunda avantajlıdır. RSA'nın anahtar üretimi belirgin değişkenlik göstermiştir. DH'nin iki taraflı ortak anahtar hesabı en uzun yerel değişim süresidir. ML-KEM, RSA ve DH'ye göre düşük anahtar üretim süresiyle daha büyük veri taşır. Farklı güvenlik hedefleri ve keygen kapsamları nedeniyle yalnızca hız tablosuyla güvenlik seçimi yapılmamalıdır.

## Anahtar ve ciphertext boyutları

| Algoritma | Bir sunucu public key (B) | İstemci cevabı (B) | Yerel KDF salt (B) | Yerel toplam (B) |
|---|---:|---:|---:|---:|
| RSA-2048 | 294 DER SPKI | 256 ciphertext | 0 | 550 |
| DH-2048 | 256 ham | 256 public key | 32 | 544 |
| ECDH P-256 | 91 DER SPKI | 91 public key | 32 | 214 |
| ML-KEM-768 | 1184 ham | 1088 ciphertext | 32 | 2304 |

`ExchangePayloadSizeBytes = PublicKeySizeBytes + ResponsePayloadSizeBytes + SaltSizeBytes`. Bu yerel kriptografik veri hesabı, HMAC kanıtlarını, JSON alanlarını, Base64/PEM metnini ve frame başlığını içermez. RSA public boyutu ağdaki PEM metninin değil DER SPKI'nin boyutudur; DER/SPKI kodlama metadatası da bu 294 bayta dahildir. DH/ECDH toplamında iki public key vardır. RSA yerel işleminde KDF salt'ı yoktur; gerçek protokolün RSA handshake'inde kanıt için salt vardır.

Base64, n baytı tipik olarak `4 × ceil(n / 3)` karaktere dönüştürür. Ayrıca mevcut JSON serializer bazı karakterleri escape edebilir. Bu nedenle gerçek mesaj uzunluğu algoritma içinde turlar arasında değişebilir; boyutlar tahmin edilmek yerine gönderilen/alınan dizilerden ölçülmüştür.

## Gerçek TCP handshake süreleri ve boyutları

Kaynak: [TCP özet CSV](Results/network-summary.csv), [40 ham handshake](Results/network-raw-results.csv). Byte değerleri 10 turun ortalamasıdır; kesirli ortalama, tek bir mesajın kesirli byte taşıdığı anlamına gelmez.

| Algoritma | Handshake ort / min / maks (ms) | TCP bağlantı ort (ms) | İstemci → sunucu (B) | Sunucu → istemci (B) | Toplam (B) |
|---|---:|---:|---:|---:|---:|
| RSA-2048 | 103.517 / 87.660 / 123.576 | 0.203 | 625.5 | 778.5 | 1404.0 |
| DH-2048 | 92.053 / 88.395 / 95.020 | 0.191 | 618.5 | 667.0 | 1285.5 |
| ECDH P-256 | 83.686 / 82.795 / 84.838 | 0.183 | 380.0 | 428.5 | 808.5 |
| ML-KEM-768 | 83.865 / 82.577 / 85.698 | 0.148 | 1821.0 | 1975.5 | 3796.5 |

| Algoritma | Init ort (B) | Public ort (B) | Response ort (B) | ACK ort (B) |
|---|---:|---:|---:|---:|
| RSA-2048 | 103.0 | 630.5 | 522.5 | 148.0 |
| DH-2048 | 102.0 | 520.0 | 516.5 | 147.0 |
| ECDH P-256 | 103.0 | 282.0 | 277.0 | 146.5 |
| ML-KEM-768 | 105.0 | 1826.0 | 1716.0 | 149.5 |

Her hücre ilgili UTF-8 JSON dizisi + **4 bayt little-endian uzunluk başlığıdır**. Toplam dört frame başlığı, yani 16 bayt içerir. Bunlar uygulama protokolü mesajlarıdır; TCP segment sayısı değildir. TCP/IP/Ethernet başlıkları, bağlantı SYN/ACK trafiği, TCP ACK paketleri ve yeniden iletimler bu byte hesabında yoktur. Bunların gerçek trafik üzerindeki etkisi Wireshark ile ayrıca kaydedilmelidir.

## Kuantum bilgisayarlara karşı durum

Yeterince büyük ve hataya dayanıklı bir kuantum bilgisayarda Shor algoritması RSA'nın çarpanlara ayırma, DH ve ECDH'nin ayrık logaritma temellerini tehdit eder. Bu üç yöntem post-kuantum anahtar değişimi olarak değerlendirilmez. Kaynak: [NIST kriptografi geçiş sunumu, s.11](https://csrc.nist.gov/CSRC/media/Presentations/NIST-Cryptography-Transition-Update/images-media/Transition02132018%20-%20L%20Chen.pdf).

ML-KEM, Module-LWE zorluğuna dayanır ve kuantum saldırganlara karşı güvenli olduğu düşünülmektedir; bu mutlak kırılmazlık garantisi değildir. ML-KEM-768'in post-kuantum niteliği tek başına uygulamanın kimlik doğrulama, AES-128, mesaj koruma ve uç güvenliği bileşenlerini değerlendirme ihtiyacını kaldırmaz. Kaynak: [NIST FIPS 203](https://csrc.nist.gov/pubs/fips/203/final).

## Avantajlar ve dezavantajlar

| Yöntem | Bu projede avantaj | Sınır / dezavantaj |
|---|---|---|
| RSA-2048 | Rastgele AES anahtarının taşınması sade; OAEP/SHA-256 hazır kütüphane üzerinden kullanılır. | Bu koşuda üretim pahalı/değişken; açık anahtar kimliği ayrıca doğrulanmalı; post-kuantum değil. |
| DH ffdhe2048 | Her iki taraf anahtara katkı verir; mevcut kod HKDF bağlam ayrımı kullanır. | Bu implementasyonda ortak anahtar hesabı daha yavaş ve ECDH'den büyük public key; post-kuantum değil. |
| ECDH P-256 | Bu koşuda düşük işlem maliyeti ve en küçük handshake. | Karşı tarafın kimliği ayrıca doğrulanmalı; post-kuantum değil. |
| ML-KEM-768 | Standart post-kuantum KEM; bu koşuda anahtar üretimi hızlı. | Public key/ciphertext ve handshake daha büyük; KEM tek başına kimlik doğrulamaz; eski Kyber ile aynı wire formatı varsayılamaz. |

## Wireshark sonuçları ve mimari sınır

Henüz `client.pcapng` veya `server.pcapng` üretilmemiştir. Dolayısıyla fiziksel ağ paket sayısı, kablo üzerindeki toplam trafik, gerçek RTT veya güvenli/güvensiz akış ekran görüntüsü sonucu raporlanmamaktadır. Bu rapordaki localhost handshake başarıları iki fiziksel bilgisayar gereksinimini karşılamaz.

Kayıt alındığında güvensiz metnin açık görünmesi, Base64 PDF'nin çözülebilmesi ve güvenli mesaj içeriğinin ciphertext olarak taşınması incelenecektir. Public key, salt, yöntem ve handshake türlerinin görünmesi normaldir; Base64 şifreleme değildir. Beklenen bu gözlemler henüz alınmış deney sonucu olarak sunulmamıştır.

Sistem **E2EE değildir**: `SecureChatServer.HandleSecureRelayAsync` gelen mesajı gönderenin oturum anahtarıyla çözer; `BroadcastSecureAsync` her alıcı için kendi oturum anahtarıyla tekrar şifreler. Sunucu düz metne erişebilir. Anahtar doğrulaması ile kimlik doğrulaması ayrı gereksinimlerdir.

## Doğrulama ve karşılaşılan hatalar

- Benchmark Release derlemesi: başarılı, 0 uyarı / 0 hata.
- Yerel doğrulama: 40/40 AES-128 anahtar eşitliği.
- TCP doğrulama: 40/40 başarılı sunucu ACK kanıtı; her tur ayrı bağlantı.
- CSV kontrolü: her ham dosyada 40 satır, her özette dört algoritma; 1–10 tekrar numaraları, RunId eşleşmesi, ortalamalar ve byte toplamları doğrulandı.
- Mevcut entegrasyon testleri: ilk Release denemesinde 7/8. PDF testi `ChatServer/bin/Debug/...` yolunu sabit kullandığı için Release sunucunun kaydettiği dosyayı bulamadı. Yalnızca bu testte build moduna göre klasör seçildi; tekrarında **8/8** geçti. Yeni test dosyası eklenmedi.
- Test kapsamı: dört ayrı handshake, hatalı anahtar kanıtı, güvenli metin, güvenli PDF, hatalı HMAC. Mevcut relay metin/PDF testleri RSA oturumu kullanır; dört algoritmayla ayrı ayrı dosya relay'i test edildiği iddia edilmez.
- Tüm solution: `dotnet build cryptology.sln -c Release -p:EnableWindowsTargeting=true` başarılı, 0 uyarı / 0 hata.
- Çalışma ortamının sandbox'ı ilk sunucu başlatmada soket açmayı engelledi. İzinli sandbox dışı çalıştırmayla gerçek TCP ölçümleri yapıldı. Çok süreçli MSBuild sandbox içinde açıklamasız başarısız olurken aynı komut dışarıda başarılı oldu; `-m:1 --disable-build-servers` da sandbox içinde derlendi. Kaynak kod hatası için kriptografi/sunucu değişikliği yapılmadı.

## Genel değerlendirme

Bu makinedeki ölçümlerde ECDH en küçük uygulama handshake'ini ve en düşük yerel süreleri sundu. ML-KEM-768 daha büyük mesajlar karşılığında post-kuantum bir anahtar kurma seçeneği sağlıyor. RSA ve DH sonuçları, mevcut kütüphanelerin ve ölçülen iki taraflı işlem kapsamının maliyetlerini yansıtıyor. Ağ handshake süresi kriptografik hızın doğrudan karşılığı değil; taşıma ve zamanlama maliyetlerini de içeriyor.

Performans ölçümü ve CSV kısmı uygulanmıştır. Teslimin kalan fiziksel adımı, [rehberi](../Wireshark/README.md) izleyerek beş modda iki bilgisayarda metin/PDF aktarımını kaydetmek, iki uçtaki pcapng dosyalarını ve gözlemleri bu rapora eklemektir. Commit, push, merge veya PR yapılmamıştır.
