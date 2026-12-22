# KriptoChat

**[Proje raporunu aç (PDF, 10 sayfa)](docs/KriptoChat.pdf)** · [Ölçüm sonuçları](CryptoBenchmark/REPORT.md) · [Wireshark rehberi](Wireshark/README.md)

KriptoChat, iki veya daha fazla kişinin bir TCP sunucusu üzerinden mesaj ve PDF paylaşabildiği bir Windows uygulamasıdır. Aynı mesajı üç farklı modda göndererek ağ trafiğini izleyen birinin ve sunucunun hangi bilgileri görebildiğini karşılaştırabilirsiniz.

Karadeniz Teknik Üniversitesi, Of Teknoloji Fakültesi, Yazılım Mühendisliği Bölümü<br>
Kriptoloji grup projesi, 2026–2027<br>
Emirhan Topal, Furkan Aloğlu ve Nurten Kaval

## Kurulum ve derleme

İstemci için Windows ve [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10) gerekir. Sunucu Windows veya Linux üzerinde çalışabilir. Aşağıdaki komutları PowerShell ya da Rider terminalinde çalıştırın.

```powershell
git clone https://github.com/emirhanntpl/Kriptoloji-AES.git
cd Kriptoloji-AES
dotnet --version
dotnet restore cryptology.sln -m:1
dotnet build cryptology.sln -c Release --no-restore -m:1
```

Depoyu daha önce indirdiyseniz doğrudan `cryptology.sln` dosyasının bulunduğu dizine geçin. Aşağıdaki `--no-build` komutları Release derlemesini kullanır. Kodu değiştirdikten sonra derleme adımını tekrarlayın.

Yalnızca sunucuyu çalıştıracak bilgisayarda şu komut yeterlidir.

```bash
dotnet build ChatServer/ChatServer.csproj -c Release
```

## İlk sohbeti başlatma

**Windows'ta hızlı deneme.** [start.bat](start.bat) standart modda, [start-secure.bat](start-secure.bat) uçtan uca modda iki istemci penceresi açar. Betikler çalışan sunucuyu kullanır veya yeni bir sunucu başlatır. İki pencereye farklı adlar girin ve **Bağlan** düğmesine basın.

**Terminalden çalıştırma.** İlk terminalde sunucuyu başlatın ve açık bırakın.

```powershell
dotnet run --project ChatServer -c Release --no-build
```

İki ayrı terminalde aşağıdaki komutu birer kez çalıştırın. Üçüncü bir kullanıcı için aynı komutu yeni bir terminalde tekrarlayın.

```powershell
dotnet run --project SecureChatConsole -c Release --no-build -- --standard
```

İki pencerede de `127.0.0.1` ve `6161` değerlerini kullanın. Bağlandıktan sonra **Genel sohbet** üzerinden mesaj gönderin. Birebir konuşma için soldaki listeden kişiyi seçin. **+ PDF** düğmesi seçilen dosyayı etkin konuşmaya gönderir. Dosya sınırı 20 MiB'dir.

## Hangi modu seçmeliyim?

Sol alttaki **Mod değiştir** menüsünden seçiminizi yapın. Aynı moddaki kullanıcılar birbirini görür. Mod değişimi açık bağlantıyı yeniler, sohbet geçmişini ve taslakları temizler.

| Mod | Ağ üzerinden taşınan veri | Sunucunun erişimi |
|---|---|---|
| Güvensiz | Açık UTF-8 metin ve ham PDF baytları | İçeriği okuyabilir. Bütünlük kontrolü yoktur. |
| Standart | AES-128-CTR ve HMAC-SHA256 ile korunan paketler | Metni açar, PDF'yi kaydeder ve alıcı için yeniden şifreler. |
| Uçtan uca | Bağlantı korumasına ek olarak alıcıya özel AES-256-GCM ve ECDSA imzası | İç zarfı iletir. Oturumları, paket boyutlarını ve zamanlamayı görür. |

> **Güvensiz modu yalnızca kontrollü bir ağda örnek verilerle deneyin.** İki pencerede de **Mod değiştir → Güvensiz** seçeneğini onaylayın. Bu modda anahtar değişimi yapılmaz.

### Uçtan uca doğrulama

```powershell
dotnet run --project SecureChatConsole -c Release --no-build -- --secure
```

1. İki istemcide farklı profiller seçin ve bağlanın. Her pencerede soldan karşı tarafı seçip **Kodu doğrula** düğmesini açın.
2. Kendi ekranınızdaki 32 haneli kodu yüz yüze veya kimliği doğrulanmış ayrı bir kanaldan paylaşın. Karşı tarafın kodunu alt kutuya girin. İki taraf da doğrulamayı tamamlamalıdır.
3. Yeniden bağlanırken aynı profili seçin. Uygulama yeni oturum anahtarlarının imzasını kayıtlı kimlikle doğrular. Kimlik değişikliği uyarısında tekrar kod karşılaştırın.

Genel sohbette gönderici her çevrimiçi alıcıyı doğrular. Her alıcıya ayrı bir şifreli kopya gider. Windows DPAPI, profil anahtarlarını ve kişi kayıtlarını geçerli Windows hesabına bağlı olarak korur. İndirilen PDF'ler uygulamanın `Downloads` klasöründe açık biçimde saklanır.

## İki bilgisayarda çalıştırma

Her iki bilgisayarda aynı proje sürümünü kullanın. İki cihaz birbirine yerel ağdan erişebilmelidir.

| Bilgisayar | Çalıştırılacak uygulamalar | İstemcideki adres |
|---|---|---|
| A | Bir `ChatServer` ve bir `SecureChatConsole` | `127.0.0.1` |
| B | Bir `SecureChatConsole` | A'nın Wi-Fi veya Ethernet IPv4 adresi |

A'da `ipconfig` ile etkin ağın adresini bulun. Örneğin A'nın adresi `192.168.1.10` ise B'den aşağıdaki bağlantı kontrolünü yapın. Örnek adresi kendi adresinizle değiştirin.

```powershell
Test-NetConnection 192.168.1.10 -Port 6161
```

`TcpTestSucceeded` değeri `False` ise A'da sunucunun çalıştığını, doğru IP adresini ve güvenlik duvarının özel ağda bu uygulamaya izin verdiğini kontrol edin. B'de ikinci bir sunucu başlatmayın. Linux sunucu kullanıyorsanız iki Windows istemcisini B'de açıp ikisini de A'nın adresine bağlayabilirsiniz.

## Wireshark ile karşılaştırma

1. A ve B'de etkin Wi-Fi veya Ethernet arayüzünü seçin. **Bağlan** düğmesine basmadan önce yakalamayı başlatın. Yakalama filtresi olarak `tcp port 6161` kullanın.
2. Önce güvensiz modda bir deneme mesajı ve küçük bir PDF gönderin. İki taraftaki kayıtları ayrı adlarla `.pcapng` olarak kaydedin.
3. Standart modda RSA, DH, ECC ve KYBER için bağlantıyı ayrı ayrı yeniden kurup aynı deneyi tekrarlayın.
4. Görüntüleme filtresi olarak `tcp.port == 6161` kullanın. Pakete sağ tıklayıp **Follow → TCP Stream** ile akışı inceleyin.

Güvensiz modda metin ve `%PDF-` başlığı görünür. Standart modda anahtar değişimi mesajlarını ve ardından `secure-data` paketlerini görebilirsiniz. Tek bilgisayarlı deneyde Npcap Loopback arayüzünü seçin. [Rapordaki görüntüler](docs/KriptoChat.pdf) yerel deneyden alınmıştır.

## Manuel AES ve entegrasyon testleri

**AES Karşılaştır** penceresi sunucu gerektirmez. Arayüzden **Alt+A** ile veya terminalden açabilirsiniz.

```powershell
dotnet run --project SecureChatConsole -c Release --no-build -- --aes
```

[Manuel AES-128](CryptoKeyExchange/Algorithms/ManualAes128.cs) ve .NET çıktıları [aynı karşılaştırma koduyla](CryptoKeyExchange/Algorithms/AesComparison.cs) sınanır. Tek blok, kısa metin, tekrarlı bloklar, NIST FIPS 197 test vektörü ve özel giriş örnekleriyle dolgu, IV ve sayaç etkisini inceleyebilirsiniz.

```powershell
# Sunucu gerektirmeyen AES karşılaştırması
dotnet run --project CryptoBenchmark -c Release --no-build -- manual-aes

# Yerel ChatServer 6161 portunda çalışırken
dotnet run --project ChatServerTest -c Release --no-build
```

Sekiz entegrasyon testi dört anahtar değişimini, hatalı kanıtın reddini, güvenli metin ve PDF aktarımını ve hatalı HMAC etiketinin reddini kapsar.

## Anahtar değişimi ölçümleri

RSA-2048, DH-2048, ECDH P-256 ve ML-KEM-768 anahtar kurulumu için kullanılır. Arayüzdeki KYBER seçeneği ML-KEM-768'i çalıştırır. Her iki ölçümde de yöntem başına bir ısınma turu ve on ölçüm vardır.

```powershell
# Yerel anahtar üretimi ve değişimi
dotnet run --project CryptoBenchmark -c Release --no-build -- algorithm ./olcumler/yerel

# Sunucu açıkken TCP üzerinden anahtar kurulumu
dotnet run --project CryptoBenchmark -c Release --no-build -- network 127.0.0.1 6161 ./olcumler/tcp
```

[Ölçüm rehberi](CryptoBenchmark/README.md) ve [ham sonuçlar](CryptoBenchmark/Results) depoda bulunur. TCP ölçümü, uygulamanın ilk mesajından doğrulanmış ACK'ye kadar geçen süreyi ve uygulama baytlarını raporlar. TCP/IP başlıkları bu sayıya dahil değildir.

## Kaynak kod rehberi

| Dizin | İçerik |
|---|---|
| [SecureChatConsole](SecureChatConsole) | Güncel Windows Forms arayüzü, üç mod, kişi doğrulama ve dosya aktarımı |
| [ChatServer](ChatServer) | TCP oturumları, kişi listeleri, şifreleme ve yönlendirme |
| [CryptoKeyExchange](CryptoKeyExchange) | Anahtar dağıtımı, HKDF ve manuel AES |
| [ChatServerTest](ChatServerTest) | Sunucu entegrasyon testleri |
| [CryptoBenchmark](CryptoBenchmark) | Süre ve veri boyutu ölçümleri |
| [ChatClient](ChatClient) | Eski JSON istemcisi. Yeni güvensiz mod deneyleri için SecureChatConsole kullanılır. |

[Proje raporu (PDF)](docs/KriptoChat.pdf) ve [teknik notlar](TEKNIK-RAPOR.md) mimariyi ve deneyleri açıklar. KriptoChat eğitim amaçlıdır ve bağımsız güvenlik denetiminden geçmemiştir.
