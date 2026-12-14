# CryptoBenchmark

Mevcut RSA-2048, DH ffdhe2048, ECDH P-256 ve ML-KEM-768 implementasyonlarını ölçer. Her yöntem için **1 ısınma + 10 kayıtlı tur** çalıştırılır. Yerel ve TCP modları birbirinden bağımsızdır; her mod 40 sonuç üretir. Isınma turları CSV'ye yazılmaz.

[Gerçek sonuçlar ve karşılaştırma raporu](REPORT.md) · [İki fiziksel bilgisayarda Wireshark rehberi](../Wireshark/README.md)

14 Aralık 2026 ölçümleri [denetim tablosunda](../docs/PROJE-DENETIMI.md#ölçüm-koşulları) ve [CSV klasöründe](Results/2026-12-14-loopback/) bulunur. Bunlar aynı bilgisayardaki iki bağımsız 40 turluk Release koşusudur.

## Derleme ve yerel ölçüm

Komutları deponun kökünde çalıştırın. .NET 10 SDK gereklidir; mevcut Bouncy Castle bağımlılığı kullanılır, benchmark için yeni NuGet paketi yoktur.

```bash
dotnet build CryptoBenchmark/CryptoBenchmark.csproj -c Release
dotnet run --project CryptoBenchmark/CryptoBenchmark.csproj -c Release
```

Argümansız çalıştırma `algorithm` modudur. Alternatif çıktı klasörü:

```bash
dotnet run --project CryptoBenchmark/CryptoBenchmark.csproj -c Release -- algorithm CryptoBenchmark/Results/another-run
```

## Gerçek TCP ölçümü

Önce ayrı bir terminalde sunucuyu başlatın:

```bash
dotnet run --project ChatServer/ChatServer.csproj -c Release
```

Sunucu 6161 portunda hazır olduktan sonra ikinci terminalde:

```bash
dotnet run --project CryptoBenchmark/CryptoBenchmark.csproj -c Release -- network 127.0.0.1 6161
```

Her turda yeni TCP bağlantısı açılır. Algoritma başına bir ısınma dahil toplam 44 bağlantı açılır; 40 handshake kaydedilir. Her bağlantı için bağlantı + handshake bütçesi 30 saniyedir. Başarı, `key-exchange-ack` içindeki sunucu HMAC kanıtının doğrulanmasıdır.

Başka fiziksel bilgisayardaki sunucu için örnek (adresi kendi sunucunuzla değiştirin):

```bash
dotnet run --project CryptoBenchmark/CryptoBenchmark.csproj -c Release -- network 192.168.1.20 6161 CryptoBenchmark/Results/lan-run
```

Sunucu LAN üzerinden erişilebilir olmalıdır. Bu komut metin/PDF aktarmaz; yalnızca handshake ölçer. Metin/PDF Wireshark kayıtları için [rehberi](../Wireshark/README.md) kullanın. Aynı makinedeki localhost ölçümü iki fiziksel bilgisayar şartını karşılamaz.

Kullanım yardımı:

```bash
dotnet run --project CryptoBenchmark/CryptoBenchmark.csproj -c Release -- --help
```

## Sınıfların görevleri

| Dosya / sınıf | Görev |
|---|---|
| `BenchmarkResult.cs` / `BenchmarkResult` | Bir yerel turun üretim/değişim süreleri ve kriptografik veri boyutları. |
| `KeyExchangeBenchmark.cs` / `KeyExchangeBenchmark` | Dört algoritmayı mevcut API'lerle çalıştırır, warm-up yapar ve iki tarafın 16 bayt AES anahtarlarını doğrular. |
| `NetworkKeyExchangeBenchmark.cs` / `NetworkKeyExchangeBenchmark` | Gerçek sunucuya bağlanır, dört mesajlık protokolü ve ACK kanıtını doğrular. |
| Aynı dosyada `NetworkBenchmarkResult` | TCP bağlantı/handshake süreleri, yönlere göre ve mesaj başına uygulama byte sayıları. Yerel sürelerle karıştırılmaz. |
| `BenchmarkOutput.cs` / `BenchmarkOutput` | InvariantCulture CSV ham/özet sonuçlarını ve ölçüm ortamı JSON'unu yazar. |
| `Program.cs` | Mod/host/port/çıktı klasörü seçimi, konsol özeti ve hata durumunda sıfırdan farklı çıkış kodu. |

Paket modeli ve HMAC kanıtı için `ChatServer` proje referansı kullanılır. Böylece `KeyExchangePacket` ve `KeyConfirmationService` kopyalanmaz. Sunucu otomatik başlatılmaz. Mevcut kriptografi/sunucu public API'leri ve protokol değiştirilmemiştir.

## Sürelerin kapsamı

`Stopwatch` kullanılır. Konsol ve CSV işlemleri süre dışındadır; eşitlik doğrulaması yerel timer durduktan sonra yapılır. Her tur taze anahtar üretir.

| Alan | Kapsam |
|---|---|
| `KeyGenerationTimeMs` | Anahtar üretimi + public key export. RSA'nın olası lazy üretimi ilk export ile tamamlanır. RSA/ML-KEM bir alıcı anahtar çifti; DH/ECDH iki tarafın toplamı. |
| `KeyExchangeTimeMs` | RSA: public import + rastgele 16 bayt AES + OAEP/SHA-256 şifreleme/çözme. DH/ECDH: salt üretimi + iki tarafın sır/anahtar hesaplaması ve HKDF. ML-KEM: salt + encapsulation/decapsulation + iki HKDF. |
| `TcpConnectTimeMs` | `ConnectAsync` çağrısının süresi; handshake dışında. Host adı verilirse adres çözümlemesi de etkileyebilir. |
| `HandshakeTimeMs` | TCP bağlantısından sonra init serileştirmesinden önce başlar, sunucu ACK kanıtı doğrulanınca biter. Kripto, JSON/Base64, HMAC, zamanlama ve ağ beklemesini içerir. |

Handshake süresi saf RTT/ağ gecikmesi değildir. Yerel işlem sürelerini bundan çıkarmak saf ağ gecikmesini güvenilir biçimde vermez. TCP mesajları mevcut istemci gibi header ve JSON için iki yazmayla gönderilir; `NoDelay=false` korunur. Sonuçlar aynı makinede arka plan yükü azken, aynı Release sürümü ve ayrı sunucu ile karşılaştırılmalıdır. On tur ders gereksinimidir; istatistiksel olarak kapsamlı bir donanım benchmark'ı sayılmamalıdır.

## Boyutların kapsamı

- `PublicKeySizeBytes`: RSA DER SPKI (294), DH ham Y (256), ECDH DER SPKI (91), ML-KEM ham public (1184). RSA ağda PEM olarak taşınır; 294, PEM metninin boyutu değildir.
- `ResponsePayloadSizeBytes`: RSA ciphertext (256), istemci DH public (256), istemci ECDH public (91) veya ML-KEM ciphertext (1088).
- `SaltSizeBytes`: yerel KDF için DH/ECDH/ML-KEM'de 32, RSA'da 0. Gerçek RSA protokolünde HMAC kanıtı için ayrıca 32 bayt salt taşınır.
- `ExchangePayloadSizeBytes`: yukarıdaki üç alanın toplamı. HMAC/JSON/Base64/PEM/frame maliyetini içermez.
- Ağdaki `InitMessageBytes`, `PublicMessageBytes`, `ResponseMessageBytes`, `AckMessageBytes`: gerçekten gönderilen/alınan UTF-8 JSON uzunluğu + **4 bayt little-endian** uzunluk başlığı.
- `BytesSent = Init + Response`, `BytesReceived = Public + Ack`, `TotalHandshakeBytes = BytesSent + BytesReceived`.

Base64 metni ham veriyle aynı boyutta değildir. JSON escaping nedeniyle aynı yöntemin mesaj boyutları değişebilir. Ağ boyutları varsayılan formülden değil gerçek dizilerden sayılır. TCP/IP/Ethernet başlıkları, SYN/ACK, TCP ACK ve yeniden iletim byte'ları uygulama hesabına dahil değildir. Bir uygulama mesajı bir veya daha çok TCP segmentine yayılabilir; bir segment birden çok mesajın verisini taşıyabilir.

## CSV ve ortam dosyaları

Varsayılan çıktı kaynak projedeki `CryptoBenchmark/Results/` klasörüdür. Yayımlanmış binary kaynak proje dışında çalıştırılırsa fallback, çalışma dizinindeki `Results/` olur. Açık bir çıktı klasörü her iki durumda da kullanılabilir.

```text
Results/
├── algorithm-raw-results.csv    # 40 yerel tur
├── algorithm-summary.csv        # 4 algoritma; ortalama/minimum/maksimum
├── algorithm-environment.json
├── network-raw-results.csv      # 40 TCP turu, mesaj başına byte'lar
├── network-summary.csv          # 4 algoritma; süre ve byte ortalamaları
└── network-environment.json
```

CSV ayırıcı virgül, ondalık ayırıcı nokta, kodlama UTF-8'dir. Sayılar `CultureInfo.InvariantCulture` ile yazılır. Excel'de gerekirse **Veri → Metinden/CSV** ile virgül ayırıcı ve nokta ondalık kültürünü seçerek içeri alın. Konsol süreleri en az üç ondalıklıdır; CSV daha fazla hassasiyet saklar.

Her mod kendi üç dosyasını yeniler; önceki ölçümü korumak için başka çıktı klasörü verin. `RunId`, ham sonuçları özet ve ortam JSON'una bağlar. Hatalı handshake/anahtar eşitliği ölçümü başarısız bitirir; eksik koşu için yeni sonuç yazılmaz. Önceden kalmış CSV varsa onu yeni koşu sanmamak için RunId ve zamanı kontrol edin. Dosyaya yazma hataları da başarısız çıkış verir.

Ortam JSON'u OS, CPU, mimari, .NET runtime, UTC başlangıç/bitiş, Debug/Release, tur/ısınma sayısı, Stopwatch bilgisi ve hedef sunucuyu kaydeder. Sunucunun CPU/OS/runtime bilgisi protokolde bulunmadığından otomatik toplanmaz; fiziksel deneyde bu bilgiyi sunucudan ayrıca not edin. TCP modu `network` adını taşısa da hedef `127.0.0.1` ise bu localhost deneyidir.

## Doğrulama ve Linux / Windows

```bash
dotnet run --project ChatServerTest/ChatServerTest.csproj -c Release
dotnet build cryptology.sln -c Release -p:EnableWindowsTargeting=true
git diff --check
```

Entegrasyon testleri için aynı makinede `127.0.0.1:6161` Release sunucusu açık olmalıdır; testleri depo kökünden çalıştırın. PDF testi sunucu ile aynı Debug/Release modu varsayar. Mevcut testteki sabit `Debug` klasörü bu çalışma kapsamında derleme moduna göre düzeltilmiştir. Yeni test dosyası oluşturulmamıştır.

`CryptoBenchmark`, `CryptoKeyExchange`, `ChatServer` ve `ChatServerTest` Linux/Windows üzerinde çalışabilir. `ChatClient` ve adına rağmen `SecureChatConsole` Windows Forms uygulamalarıdır: Linux'ta Windows hedefleme paketleriyle derlenir, arayüzleri Windows'ta çalıştırılır. İşletim sistemi, kriptografi sağlayıcısı ve CPU farklılıkları nedeniyle farklı makinelerin sürelerini doğrudan aynı koşul gibi yorumlamayın.

Bu geliştirme ortamında sandbox soket açmayı ve bazı çok süreçli MSBuild işlemlerini engelledi. Gerçek TCP ve tam solution doğrulaması izinli sandbox dışı süreçlerde tamamlandı. Gerekirse seri derleme alternatifi:

```bash
dotnet build CryptoBenchmark/CryptoBenchmark.csproj -c Release -m:1 --disable-build-servers
```

10 Aralık 2026 doğrulaması: benchmark ve solution Release derlemeleri 0 hata/0 uyarı; yerel 40/40, TCP 40/40 ve mevcut entegrasyon testleri 8/8. Fiziksel Wireshark kayıtları bekliyor. Ayrıntı ve kayıtlı koşuya ait sayılar [rapordadır](REPORT.md).
