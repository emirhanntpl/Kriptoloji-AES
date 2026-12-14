# KriptoChat

Karadeniz Teknik Üniversitesi Kriptoloji dersi için sunucu aracılı metin ve PDF aktarımı. İki istemci TCP 6161 üzerinden sunucuya bağlanır. Güvenli modda her bağlantı kendi AES-128 oturum anahtarını kullanır. Sunucu gelen veriyi çözer, metni konsola yazar veya PDF’yi diske kaydeder ve veriyi alıcının anahtarıyla yeniden şifreler.

## Kurulum ve derleme

C# ve .NET 10 SDK gerekir. Sunucu, benchmark ve test çalıştırıcısı `net10.0` hedefler. `ChatClient` ve `SecureChatConsole` Windows Forms uygulamalarıdır ve çalıştırmak için Windows gerekir. Dış NuGet bağımlılığı `BouncyCastle.Cryptography` 2.7.0 sürümüdür. .NET kriptografi API’leri RSA, ECDH, HKDF ve HMAC için kullanılır. Manuel AES `CryptoKeyExchange/Algorithms/ManualAes128.cs` dosyasındadır.

Windows’ta depo kökünde PowerShell kullanın.

```powershell
dotnet build cryptology.sln -c Release
```

Fedora’da tüm çözümü ve Windows istemci hedeflerini aşağıdaki komutla derleyin.

```bash
dotnet build cryptology.sln -c Release -p:EnableWindowsTargeting=true
```

Yalnız sunucuyu derlemek Windows hedefleme paketlerini gerektirmez.

```bash
dotnet build ChatServer/ChatServer.csproj -c Release
```

## İki bilgisayarda çalıştırma

1. Bilgisayar A’da (Fedora veya Windows) depo kökünden `dotnet run --project ChatServer -c Release` çalıştırın. Sunucunun LAN IPv4 adresini belirleyin ve TCP 6161’in bilgisayar B’den erişilebilir olmasını sağlayın. Wireshark’ı A ve B’de gerçek ağ arayüzüne bağlayın.
2. Bilgisayar B’de (Windows) seçtiğiniz istemciyi **iki ayrı PowerShell penceresinde** başlatın. Güvensiz mod için `dotnet run --project ChatClient -c Release`, güvenli mod için `dotnet run --project SecureChatConsole -c Release` kullanın.
3. Her iki istemciye A’nın LAN adresini ve 6161 portunu girin. Güvenli istemcide **RSA**, **DH** (ffdhe2048), **ECC** (ECDH P-256) veya **KYBER** (ML-KEM-768) seçip bağlanın. Güvenli mesajlaşma, ACK’deki HMAC kanıtı doğrulandıktan sonra etkinleşir.
4. Metni yazıp **Gönder**’e tıklayın. PDF için dosya seçme düğmesini kullanın. Alıcının PDF yolu ekranda görünür. Sunucu PDF’leri kendi çıktı dizinindeki `ReceivedFiles` klasörüne, istemciler kendi çıktı dizinlerindeki `Downloads` klasörüne kaydeder. PDF üst sınırı 20 MiB’dir.

Güvensiz mod metni JSON olarak, PDF baytlarını Base64 kodlu olarak taşır. Güvenli istemciler PDF’yi 64 KiB’lık parçalara böler. Her parça ayrı AES-128 CTR ve HMAC-SHA256 zarfıyla taşınır. Sunucu çerçeveleri doğrular, parçaları diskte birleştirir ve tamamlanan dosyayı alıcı anahtarıyla parça parça şifreleyerek iletir. Eski istemcilerle tek çerçeveli PDF aktarımı kullanılabilir. Sunucuyu Ctrl+C ile kapatabilirsiniz.

## Test, performans ve paket analizi

Entegrasyon testleri için Release sunucusunu ayrı terminalde çalıştırın. Bu testler harici bir test çerçevesi kullanmayan bir konsol çalıştırıcısıyla yürütülür. Komutları depo kökünden çalıştırın.

```bash
dotnet build ChatServerTest/ChatServerTest.csproj -c Release
dotnet ChatServerTest/bin/Release/net10.0/ChatServerTest.dll
```

Test çalıştırıcısı, FIPS 197 AES-128 bilinen vektörünü manuel blok koduyla ve .NET AES ile karşılaştırır. Ayrıca aynı CTR girdisi, anahtar ve nonce/sayaç bloğu için kütüphane tabanlı karşılaştırmayı ve uygulamanın manuel şifre çözmesini doğrular. Blok testi ECB ve `PaddingMode.None` kullanır. Uygulama CTR’da dolgu kullanmaz ve paket başına 12 bayt nonce ile 4 bayt sayaç oluşturur.

Ölçümü yerel veya TCP modunda çalıştırabilirsiniz.

```bash
dotnet run --project CryptoBenchmark -c Release -- algorithm CryptoBenchmark/Results/my-run
dotnet run --project CryptoBenchmark -c Release -- network 127.0.0.1 6161 CryptoBenchmark/Results/my-run
```

İkinci komut ayrı terminalde çalışan sunucuyu kullanır. Her mod dört yöntemin her biri için 10 kayıt ve ortalama üretir. Farklı bir sonuç klasörü seçme ve ölçüm kapsamı [benchmark rehberinde](CryptoBenchmark/README.md) açıklanır. Sunucuyu başka bilgisayarda ölçmek için `127.0.0.1` yerine sunucunun LAN adresini verin.

Her iki bilgisayarda `tcp port 6161` filtresiyle istemciler bağlanmadan önce yakalamayı başlatın. İki modda metin ve PDF iletin, PDF SHA-256 değerini karşılaştırın ve iki uçtaki kayıtları `.pcapng` olarak kaydedin. [Wireshark rehberi](Wireshark/README.md)

## Proje belgeleri

[Denetim ve 40 ham ölçüm](docs/PROJE-DENETIMI.md) · [Teknik rapor taslağı](output/pdf/KriptoChat-Teknik-Rapor.pdf) · [Yerel paket kayıtları ve görüntüler](Wireshark/loopback/README.md)
