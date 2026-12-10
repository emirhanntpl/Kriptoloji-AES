# İki fiziksel bilgisayarda Wireshark kayıt rehberi

**Durum: Kayıtlar henüz alınmadı.** Bu klasörde `.pcapng` dosyası ve doğrulanmış Wireshark sonucu bulunmuyor. Aşağıdaki adımlar kullanıcı tarafından iki fiziksel bilgisayarda uygulanmalıdır. Localhost benchmark ölçümleri bu gereksinimi karşılamaz.

## 1. Bilgisayarlar ve hazırlık

| Bilgisayar | Görevi | Çalıştırılacak uygulamalar |
|---|---|---|
| A — Fedora | Sunucu | `ChatServer`, Wireshark |
| B — Windows | Gönderen ve alan istemci | İki ayrı istemci penceresi, Wireshark |

İki istemci penceresi de A'nın LAN IP adresine bağlanır. Böylece gönderim, sunucuda işleme ve alıcıya aktarım iki fiziksel bilgisayar arasında gerçekleşir. B'nin kaydı iki istemcinin bağlantılarını da içerir; analizde bunları ayrı TCP stream olarak ayırın. Elinizde üçüncü bilgisayar varsa ikinci istemciyi orada da çalıştırabilirsiniz; bu durumda onun kaydını ayrıca adlandırın.

1. A ve B'yi aynı erişilebilir yerel ağa bağlayın. A'nın LAN IP adresini Fedora'da `ip -br address`, B'ninkini Windows'ta `ipconfig` ile bulun. Örnek olarak A=`192.168.1.10`, B=`192.168.1.20` kullanılacaktır; komut ve filtrelerde gerçek adresleri yazın.
2. İki bilgisayarda da aynı proje sürümü ve .NET 10 SDK bulunsun. Wireshark'ın ilgili Ethernet/Wi-Fi arayüzünden yakalama yetkisi hazır olsun; Windows'ta yakalama sürücüsü kurulmuş olmalıdır.
3. A'nın güvenlik duvarı TCP 6161 bağlantısına izin vermelidir. Sunucu mevcut kaynakta `IPAddress.Any` üzerinde 6161 portunu dinler. İstemcide `127.0.0.1` yerine A'nın LAN IP adresini kullanın.
4. Göndermek için gerçek, hassas bilgi içermeyen küçük bir PDF seçin. Güvenli istemci en fazla 20 MiB ve `%PDF-` ile başlayan dosya kabul eder. Beş modda da aynı dosyayı kullanın.
5. Dosyanın SHA-256 değerini B'de kaydedin:

   ```powershell
   Get-FileHash -Algorithm SHA256 'C:\Deney\ornek.pdf'
   ```

6. İşletim sistemi, işlemci, .NET ve Wireshark sürümleri, IP adresleri, ağ türü ve tarih/saat bilgilerini aşağıdaki sonuç şablonuna yazın. İki yakalama cihazının saatlerini eşitleyin; farklı cihaz saatlerini doğrudan çıkararak tek yönlü gecikme hesaplamayın.

Sunucuyu A'da depo kökünden başlatın:

```bash
dotnet run --project ChatServer/ChatServer.csproj -c Release
```

Sunucu konsolunda 6161 portunun dinlendiğini doğrulayın. Sunucu bütün deney boyunca açık kalabilir; her mod arasında istemcileri kapatıp yeni bağlantılar açın.

## 2. Kayıt adları ve her modda yapılacaklar

Aşağıdaki dosyalar **gelecekte gerçek yakalamadan kaydedilecektir**; boş veya sahte dosya oluşturmayın. İki makineden dosyaları birleştirirken istemci ve sunucu kayıtlarını birbirinin üzerine yazmayın.

```text
Wireshark/
├── README.md
├── unsecure/
│   ├── client.pcapng
│   └── server.pcapng
├── rsa/
│   ├── client.pcapng
│   └── server.pcapng
├── dh/
│   ├── client.pcapng
│   └── server.pcapng
├── ecdh/
│   ├── client.pcapng
│   └── server.pcapng
└── kyber/
    ├── client.pcapng
    └── server.pcapng
```

| Mod / klasör | B'de uygulama | UI seçimi | Metin alındı | PDF alındı, hash eşleşti | İstemci kaydı | Sunucu kaydı |
|---|---|---|---|---|---|---|
| Unsecure / `unsecure` | İki `ChatClient` | Algoritma seçimi yok | [ ] | [ ] | [ ] | [ ] |
| RSA / `rsa` | İki `SecureChatConsole` | `RSA` | [ ] | [ ] | [ ] | [ ] |
| DH / `dh` | İki `SecureChatConsole` | `DH` | [ ] | [ ] | [ ] | [ ] |
| ECDH / `ecdh` | İki `SecureChatConsole` | **`ECC`** | [ ] | [ ] | [ ] | [ ] |
| ML-KEM / `kyber` | İki `SecureChatConsole` | `KYBER` | [ ] | [ ] | [ ] | [ ] |

`SecureChatConsole` adına rağmen **Windows Forms uygulamasıdır** (`net10.0-windows`). Fedora'da Windows hedeflemesiyle derlenebilmesi, arayüzün Fedora'da çalışacağı anlamına gelmez. Her iki istemciyi B'deki Windows üzerinde çalıştırın. `KYBER` seçimi mevcut kaynakta eski Kyber değil, standartlaştırılmış ML-KEM-768 kullanır.

## 3. Yakalamayı başlatma ve kaydetme

Her mod için şu sırayı izleyin:

1. Önceki modun iki istemcisini kapatın. A ve B'de Wireshark'ta birbirlerine erişen gerçek Ethernet/Wi-Fi arayüzünü seçin; loopback arayüzünü seçmeyin.
2. Yakalama filtresini **capture filter** alanına yazın:

   ```text
   tcp port 6161 and host 192.168.1.10 and host 192.168.1.20
   ```

   `tcp port 6161` tek başına da yeterlidir. Host sınırı, yalnızca A–B trafiğini yakalamaya yardımcı olur. IPv4 örneğidir; gerçek adreslerinizi kullanın. Capture ve display filter sözdizimleri farklıdır. [Wireshark capture filter rehberi](https://www.wireshark.org/docs/wsug_html_chunked/ChCapCaptureFilterSection.html)

3. **İstemciler bağlanmadan önce** iki tarafta da yakalamayı başlatın. Tam paket uzunluğunu yakalayın; kırpılmış kayıt byte karşılaştırmasını eksik bırakır.
4. İlgili modun aşağıdaki metin/PDF adımlarını tamamlayın. Başlangıç, başarılı ACK, mesaj gönderimi ve dosya alımı saatlerini not edin.
5. İstemci bağlantılarını kapatın, ardından iki tarafta yakalamayı durdurun. File → Save As ile **pcapng** biçimini seçin. B'nin kaydını ilgili modun `client.pcapng`, A'nın kaydını `server.pcapng` adıyla kaydedin. [Wireshark kayıt rehberi](https://www.wireshark.org/docs/wsug_html_chunked/ChIOSaveSection)
6. Kaydedilen iki dosyayı yeniden açıp bağlantı başlangıcı, veri aktarımı ve kapanışın bulunduğunu kontrol edin. Varsa dropped packet sayısını sonuç notuna ekleyin; eksik kayıtla tam trafik boyutu iddiasında bulunmayın.

## 4. Unsecure metin ve PDF deneyi

B'de depo kökünde iki ayrı PowerShell penceresinde aşağıdaki komutu çalıştırın:

```powershell
dotnet run --project ChatClient/ChatClient.csproj -c Release
```

1. İki arayüzde de IP=A'nın LAN adresi, port=`6161` girip **Bağlan** düğmesine basın.
2. **Her istemciden bir başlangıç mesajı gönderin**: örneğin birinden `hazir-A`, diğerinden `hazir-B`. Mevcut `ChatClient` bağlanırken `session-init` göndermiyor; sunucu istemciyi ancak ilk güvensiz paket geldiğinde kaydediyor. Bu nedenle ilk başlangıç mesajının karşı pencerede görünmemesi mümkündür.
3. İki oturum da kaydolduktan sonra birinci pencereden `WIRESHARK_UNSECURE_METIN_01` mesajını gönderin. İkinci pencerede aynı metnin alındığını doğrulayın.
4. Birinci pencerede **PDF Dosyası Seç ve Gönder** düğmesiyle hazırladığınız gerçek PDF'yi gönderin. İkinci pencerenin kayıt yolunu not edin. Alıcı dosyası uygulamanın `Downloads` klasörüne yazılır.
5. Alınan dosyanın SHA-256 değerini `Get-FileHash` ile hesaplayıp orijinaliyle karşılaştırın. Kayıtları durdurup `unsecure` klasörüne kaydedin.

Akışta metnin JSON `Content` alanında görülebildiğini araştırın. PDF içeriği Base64 olduğundan PDF metnini doğrudan aramak yeterli olmayabilir. Tam `Content` değerini JSON kurallarına göre çözüp Base64'ten byte dizisine dönüştürmek dosyayı geri verir; **Base64 şifreleme değildir**. Bu protokol HTTP olmadığı için HTTP Export Objects ile PDF çıkarılacağını varsaymayın.

## 5. RSA, DH, ECDH ve ML-KEM metin/PDF deneyleri

Her algoritma için yeni yakalama ve yeni istemci oturumları kullanın. B'de iki ayrı terminalde:

```powershell
dotnet run --project SecureChatConsole/SecureChatConsole.csproj -c Release
```

1. İki arayüzde IP=A'nın LAN adresi, port=`6161` ve aynı algoritmayı seçin. Sırasıyla `RSA`, `DH`, **`ECC`**, `KYBER` deneylerini yapın.
2. İki tarafta yakalama çalışırken **Bağlan** düğmesine basın. Her iki istemcide anahtar değişiminin tamamlandığı ve ACK'nin doğrulandığı mesajlarını bekleyin.
3. Birinci pencereden moda uygun ayırt edici metni gönderin: `WIRESHARK_RSA_METIN_01`, `WIRESHARK_DH_METIN_01`, `WIRESHARK_ECDH_METIN_01` veya `WIRESHARK_KYBER_METIN_01`. İkinci pencerenin çözdüğü metni kontrol edin.
4. **PDF Dosyası Seç ve Güvenli Gönder** düğmesiyle aynı PDF'yi gönderin. Alıcı logunda görülen `Downloads` yolundaki dosyanın SHA-256 değerini karşılaştırın. Güvenli istemci dosyayı `gelen_<rastgele-değer>.pdf` adıyla kaydeder; doğru dosyayı logdan seçin.
5. Sunucuda da güvenli PDF `ChatServer/bin/Release/net10.0/ReceivedFiles` altında kaydedilir. Bu, sunucunun içeriği çözebildiğini gösterir. Sunucu alıcıya mesajı onun oturum anahtarıyla yeniden şifreler; mimari **E2EE değildir**.
6. Bağlantıları kapatıp kayıtları ilgili algoritmanın klasörüne kaydedin.

Güvenli akışta belirlediğiniz düz metin ve PDF içeriğinin doğrudan görünmediğini inceleyin. Yalnızca görünmemesi tek başına kriptografik güvenlik kanıtı değildir. Açık anahtarların, salt'ın, algoritma adlarının ve doğrulama kanıtlarının görünmesi normaldir. HMAC tabanlı anahtar doğrulaması, kimlik doğrulamasıyla aynı şey değildir ve tek başına MITM saldırılarını önlediği iddia edilmemelidir.

## 6. Stream, mesaj sınırları ve boyutların analizi

Kaydı açınca display filter kullanın:

```text
tcp.port == 6161
```

İki makineyi ayrıca sınırlamak için:

```text
tcp.port == 6161 && ip.addr == 192.168.1.10 && ip.addr == 192.168.1.20
```

Gönderen istemcinin bir paketini seçip **Analyze → Follow → TCP Stream** açın. Wireshark belirli bağlantıyı filtreler. İkinci istemci farklı bir stream ve farklı geçici istemci portu kullanır. `tcp.stream == N` filtresindeki `N` her kayıt için yeniden belirlenmelidir; iki makinenin aynı bağlantıya verdiği stream numarası aynı olmak zorunda değildir. [Display filter rehberi](https://www.wireshark.org/docs/wsug_html_chunked/ChWorkBuildDisplayFilterSection.html), [Follow TCP Stream rehberi](https://www.wireshark.org/docs/wsug_html_chunked/ChAdvFollowStreamSection.html)

Güvenli bağlantının uygulama mesajları şu sıradadır:

| Sıra | Yön | Mesaj | İncelenecek içerik |
|---|---|---|---|
| 1 | İstemci → Sunucu | `key-exchange-init` | Mod ve algoritma |
| 2 | Sunucu → İstemci | `key-exchange-public` | Açık anahtar ve Base64 salt |
| 3 | İstemci → Sunucu | `key-exchange-response` | Ciphertext veya istemci açık anahtarı, istemci kanıtı |
| 4 | Sunucu → İstemci | `key-exchange-ack` | `OK` ve sunucu kanıtı |

Buradaki uygulama ACK'si, TCP başlığındaki ACK bayrağından farklıdır. Wireshark ACK mesajının geldiğini gösterir; HMAC doğrulamasının başarılı olduğunu istemci logu/benchmark doğrular.

Her uygulama mesajı **4 byte little-endian JSON uzunluğu + o uzunlukta UTF-8 JSON** taşır. Örneğin başlık `64 00 00 00` ise ardından 100 byte JSON gelir. Bir mesaj birkaç TCP segmente bölünebilir; tek segment birden fazla mesaj içerebilir. Follow TCP Stream akışı yeniden birleştirir, ancak özel protokolümüzün dört byte uzunluk alanını otomatik olarak uygulama mesajlarına dönüştürdüğünü varsaymayın. Her yönü kendi içinde başlıktan başlayarak çözümleyin.

| Ölçüm | İçeriği | Yorum |
|---|---|---|
| Ham kriptografik boyut | Anahtar/ciphertext byte dizileri | RSA için DER ile ağdaki PEM farklıdır; salt ve kanıt dahil edilip edilmediğini belirtin. |
| Uygulama handshake byte'ı | Dört JSON mesajı ve dört adet 4 byte başlık | Benchmark'ın `BytesSent + BytesReceived` toplamıyla karşılaştırılacak düzeydir. |
| `tcp.len` | TCP segment veri uzunluğu | TCP/IP başlıklarını kapsamaz; yeniden iletilen veri tekrar sayılabilir. |
| `frame.len` | Yakalanan bağlantı katmanı çerçevesinin uzunluğu | Başlıkları içeren yakalama düzeyidir; bütün fiziksel hat maliyetiyle eşit değildir. |

Alan tanımları: [Wireshark TCP referansı](https://www.wireshark.org/docs/dfref/t/tcp.html), [Frame referansı](https://www.wireshark.org/docs/dfref/f/frame.html).

Ham `n` byte'ın Base64 uzunluğu `4 × ceil(n / 3)` karakterdir. JSON alan adları, tırnaklar, null alanlar, PEM satır sonları ve JSON kaçışları ek maliyet oluşturur. Özellikle Base64 içindeki `+` gibi karakterlerin JSON içinde kaçışla yazılması gerçek boyutları değiştirebilir. Boyutları karakter sayısından tahmin etmek yerine yakalanan UTF-8 byte'larından veya benchmark'ın gerçek gönderme/alma sayacından alın.

Handshake boyutunu karşılaştırırken yalnızca seçilen bağlantının bu dört uygulama mesajını kullanın. Metin/PDF, diğer istemcinin stream'i, TCP bağlantı kurma/kapatma paketleri ve saf TCP ACK'lerini uygulama handshake toplamına eklemeyin. **A ve B'nin kayıtlarını toplayarak toplam trafik hesaplamayın**; aynı trafik iki uçta gözlenmiştir.

`tcp.len` toplamını uygulama verisiyle karşılaştırırken yeniden iletimleri inceleyin; `tcp.analysis.retransmission` ve `tcp.analysis.spurious_retransmission` filtreleri yardımcı olabilir. Salt filtreleme her durumda yeniden birleştirilmiş byte hesabının yerine geçmez. TCP sequence numaraları, akışın yeniden birleştirilmiş içeriği ve uygulama başlıklarıyla kontrol edin. Fiziksel trafik maliyetini raporluyorsanız yeniden iletim ve saf ACK'ler gerçek maliyete dahildir; bunu ayrı bir sütunda gösterin. [Wireshark TCP analizi](https://www.wireshark.org/docs/wsug_html_chunked/ChAdvTCPAnalysis.html)

NIC offload nedeniyle gönderici kaydında büyük segmentler veya checksum uyarıları görülebilir; paket sınırları ve yakalama boyutları iki uçta değişebilir. Yakalama arayüzünü ve offload durumunu not edin, uç kayıtlarını karşılaştırın. `frame.len` değerinin Ethernet preamble/IFG gibi bütün fiziksel hat maliyetlerini içerdiğini veya her kayıtta FCS bulunduğunu varsaymayın. [Wireshark offload açıklaması](https://wiki.wireshark.org/CaptureSetup/Offloading)

## 7. Sonuç kaydı şablonu

Gerçek deneyden sonra doldurun; ölçülmemiş alanları boş bırakın veya `ölçülmedi` yazın.

| Alan | Değer |
|---|---|
| Tarih/saat ve saat dilimi | |
| Mod / UI seçimi | |
| Git commit / yerel değişiklik bilgisi | |
| A: işletim sistemi, CPU, .NET, Wireshark | |
| B: işletim sistemi, CPU, .NET, Wireshark | |
| A / B IP adresleri | |
| Ağ türü, yakalama arayüzleri, offload notu | |
| Capture / display filter | |
| Gönderen ve alıcının geçici TCP portları | |
| İstemci / sunucu pcapng yolları | |
| Seçilen stream numaraları, her kayıt için ayrı | |
| Metin ve alıcıda doğrulama sonucu | |
| PDF adı, byte boyutu, orijinal SHA-256 | |
| Alınan PDF yolu, SHA-256, eşleşme | |
| ACK doğrulama sonucu, güvenli modlar | |
| Görünür düz metin / Base64 / şifreli içerik gözlemi | |
| Kayıp paket, yeniden iletim veya eksik yakalama | |

| Handshake ölçümü | İstemci kaydı | Sunucu kaydı | Kapsam / hesap yöntemi |
|---|---|---|---|
| Init JSON + başlık (byte) | | | |
| Public JSON + başlık (byte) | | | |
| Response JSON + başlık (byte) | | | |
| Uygulama ACK JSON + başlık (byte) | | | |
| İstemci → Sunucu uygulama toplamı (byte) | | | Init + Response |
| Sunucu → İstemci uygulama toplamı (byte) | | | Public + ACK |
| Toplam uygulama handshake (byte) | | | Dört mesaj toplamı |
| Seçilen trafik için `tcp.len` toplamı | | | Zaman aralığı ve retransmission politikası yazılmalı |
| Seçilen trafik için `frame.len` toplamı | | | Başlangıç/bitiş paket numaraları ve ACK kapsamı yazılmalı |
| İlk init verisi → son ACK verisi gözlem süresi (ms) | | | Aynı kaydın saatleri kullanılmalı |

Unsecure modda anahtar değişimi bulunmadığından handshake alanlarını `uygulanamaz` olarak işaretleyin. Wireshark'ın gözlemlediği süre, istemcinin ACK'yi parse edip HMAC doğrulamasını tamamladığı benchmark süresiyle aynı kapsamda değildir.

Beş modun metin ve PDF kontrolleri ile iki taraftaki gerçek kayıtlar tamamlanmadan Wireshark görevini tamamlandı olarak işaretlemeyin. Bu rehberdeki beklenen davranışları gözlenmiş sonuç diye rapora aktarmayın.
