# KriptoChat

KriptoChat, Windows üzerinde çalışan bir metin ve PDF paylaşım uygulamasıdır. İstemciler TCP üzerinden bir sunucuya bağlanır. Standart modda bağlantılar AES-128-CTR ve HMAC-SHA256 kullanır. Anahtar kurulumu için RSA-2048, DH-2048, ECDH P-256 ve ML-KEM-768 seçenekleri bulunur.

**[Güncel teknik rapor (PDF, 10 sayfa)](docs/KriptoChat.pdf)**

Karadeniz Teknik Üniversitesi · Of Teknoloji Fakültesi · Yazılım Mühendisliği Bölümü<br>
Kriptoloji grup projesi, 2026–2027<br>
Emirhan Topal, Furkan Aloğlu ve Nurten Kaval

## Rapordaki deneyler

| Deney | Rapordaki yer |
| --- | --- |
| İki fiziksel bilgisayarın Wi-Fi topolojisi | s. 2 |
| Standart modda anahtar kurulumu ve sunucunun iletim akışı | s. 3 |
| Dört yöntem için 10 ölçümün ortalaması | s. 4 ve 10 |
| Manuel AES ile .NET çıktılarının karşılaştırması | s. 5 |
| Güvensiz ve Standart modun Wireshark karşılaştırması | s. 6–8 |
| Sunucu ve istemci yakalamalarının dosya adları ve kare numaraları | s. 7 ve 10 |

İki bilgisayarlı deneylerde aynı örnek metin ve 430 baytlık PDF, Güvensiz modda ve dört Standart oturumun her birinde alıcıya ulaştı. Wireshark yakalamaları her bilgisayarın Wi-Fi arayüzünde ayrı ayrı alındı. Tam ve oturum bazında ayrılmış `.pcapng` dosyaları, ekran görüntüleri ve ölçüm CSV’leri PDF’nin dosya eklerinde bulunur. Ekleri görmek için PDF’yi indirip dosya eklerini gösteren bir PDF okuyucuda açın.

## Kurulum ve ilk deneme

Windows Forms istemcisi için Windows ve [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10) gerekir. Sunucu Windows veya Linux üzerinde çalışabilir. Komutları depo kökünde çalıştırın.

```powershell
git clone https://github.com/emirhanntpl/Kriptoloji-AES.git
cd Kriptoloji-AES
dotnet restore cryptology.sln -m:1
dotnet build cryptology.sln -c Release --no-restore -m:1
```

Tek bilgisayarda hızlı deneme için [start.bat](start.bat) ile Standart modda veya [start-secure.bat](start-secure.bat) ile Uçtan uca modda iki istemci açın. Her istemciye farklı bir ad verip `127.0.0.1:6161` adresine bağlanın.

Sunucu ve istemciyi aşağıdaki komutlarla ayrı başlatabilirsiniz.

```powershell
# Sunucu
dotnet run --project ChatServer -c Release --no-build

# Her istemci için ayrı bir terminal
dotnet run --project SecureChatConsole -c Release --no-build -- --standard
```

Yalnızca sunucunun kurulacağı bilgisayarda `dotnet build ChatServer/ChatServer.csproj -c Release` yeterlidir. **Genel sohbet** aynı moddaki kullanıcılara ulaşır. Birebir konuşmak için soldan bir kullanıcı seçin. **+ PDF** düğmesi etkin konuşmaya dosya gönderir. Dosya sınırı 20 MiB’dir.

## İki bilgisayarda çalıştırma

| Bilgisayar | Uygulamalar | İstemcinin bağlanacağı adres |
| --- | --- | --- |
| A | Bir sunucu, gönderen istemci ve Wireshark | `127.0.0.1:6161` |
| B | Alıcı istemci ve Wireshark | A’nın yerel IPv4 adresi, port `6161` |

İki bilgisayarı aynı yerel ağa bağlayın. A’da `ipconfig` ile etkin Wi-Fi veya Ethernet arayüzünün IPv4 adresini bulun. B’de, aşağıdaki örnek IP’yi A’nın adresiyle değiştirerek bağlantıyı kontrol edin.

```powershell
Test-NetConnection 192.168.1.10 -Port 6161
```

Bağlantı kurulmazsa A’da sunucunun açık olduğunu, IP adresini ve uygulamaya özel ağda güvenlik duvarı izni verildiğini kontrol edin.

## Çalışma modları

| Mod | Ağdaki veri | Sunucunun görevi |
| --- | --- | --- |
| **Güvensiz** | UTF-8 metin ve ham PDF baytları | İçeriği iletir. Bütünlük kontrolü uygulanmaz. |
| **Standart** | AES-128-CTR ve HMAC-SHA256 ile korunan uygulama paketleri | Göndericinin paketini açar. PDF’yi kaydeder ve içeriği alıcının bağlantısı için yeniden şifreler. |
| **Uçtan uca** | Bağlantı korumasına ek olarak alıcıya özel AES-256-GCM ve ECDSA imzası | Uçtan uca şifreli zarfı iletir. Oturumları, boyutları ve zamanlamayı görür. |

**Mod değiştir** menüsü bağlantıyı yeniler ve oturumun sohbet geçmişi ile taslaklarını temizler. Güvensiz modu kontrollü bir ağda örnek verilerle kullanın. Bu modda anahtar kurulumu yapılmaz.

Uçtan uca modu komut satırından açmak için `dotnet run --project SecureChatConsole -c Release --no-build -- --secure` komutunu kullanın. İki istemcide de farklı profiller seçin. Karşı tarafı seçip **Kodu doğrula** penceresindeki 32 haneli kodları kimliği doğrulanmış ayrı bir kanaldan karşılaştırın. Aynı profille yeniden bağlanıldığında uygulama yeni oturum anahtarlarının imzasını kayıtlı kimlikle denetler. Kimlik değişikliği uyarısında kodları tekrar karşılaştırın. Profil anahtarları Windows DPAPI ile korunur. Alınan PDF’ler istemcinin `Downloads` klasöründe açık biçimde saklanır.

## Wireshark ile deneyin tekrarı

1. İki bilgisayarda etkin ağ arayüzünü seçin. Bağlantıyı kurmadan önce `tcp port 6161` yakalama filtresiyle kaydı başlatın.
2. Güvensiz modda örnek metni ve PDF’yi gönderin. Alıcının ikisini de aldığını doğrulayın.
3. Standart modda RSA, DH, ECC ve KYBER için ayrı bağlantılar açıp aynı metni ve PDF’yi gönderin. Arayüzdeki KYBER seçeneği ML-KEM-768 kullanır.
4. Her bilgisayarın kaydını ayrı `.pcapng` dosyası olarak saklayın. Wireshark’ta `tcp.port == 6161` görüntüleme filtresi uygulayın.
5. Güvensiz oturumda örnek metni ve `%PDF-` başlığını inceleyin. Standart oturumda anahtar değişimi, uygulama onayı (`key-exchange-ack`) ve `secure-data` paketlerini bulun.

Tek bilgisayarlı denemede yerel bağlantıyı yakalamak için Npcap Loopback arayüzünü seçin. Raporda yerel deney ile iki bilgisayarlı Wi-Fi yakalamaları ayrı etiketlenmiştir.

## AES karşılaştırması ve testler

İstemcide **AES Karşılaştır** düğmesi veya **Alt+A** ile manuel AES-128 ve .NET çıktıları karşılaştırılabilir. Aynı anahtar, girdi ve parametrelerle alınan çıktıların eşleşmesi kontrol edilir. Örnekler blok modu, dolgu ve IV farklarını gösterir.

```powershell
# AES karşılaştırma penceresi
dotnet run --project SecureChatConsole -c Release --no-build -- --aes

# Konsolda AES test vektörleri ve mod karşılaştırması
dotnet run --project CryptoBenchmark -c Release --no-build -- manual-aes

# ChatServer 6161 portunda çalışırken entegrasyon testleri
dotnet run --project ChatServerTest -c Release --no-build
```

[Manuel AES-128](CryptoKeyExchange/Algorithms/ManualAes128.cs) ve [karşılaştırma kodu](CryptoKeyExchange/Algorithms/AesComparison.cs) depoda bulunur.

## Anahtar kurulumu ölçümleri

Yerel ve TCP ölçümlerinde her yöntem için bir ısınma turu ve on ölçüm çalıştırılır.

```powershell
dotnet run --project CryptoBenchmark -c Release --no-build -- algorithm ./olcumler/yerel

# ChatServer açıkken
dotnet run --project CryptoBenchmark -c Release --no-build -- network 127.0.0.1 6161 ./olcumler/tcp
```

Yerel ölçüm anahtar üretimi ve değişimini ayrı raporlar. TCP ölçümü uygulamanın ilk mesajından doğrulanmış ACK’ye kadar geçen süreyi ve iki yöndeki uygulama baytlarını ölçer. TCP/IP başlıkları bayt sayısına dahil edilmez. Ayrıntılar [ölçüm rehberinde](CryptoBenchmark/README.md) ve [ölçüm sonuçlarında](CryptoBenchmark/Results) bulunur.

## Depo yapısı

| Dizin | İçerik |
| --- | --- |
| [ChatServer](ChatServer) | TCP sunucusu ve mesaj/PDF yönlendirme |
| [SecureChatConsole](SecureChatConsole) | Güncel Windows Forms istemcisi |
| [CryptoKeyExchange](CryptoKeyExchange) | Anahtar kurulumu, HKDF ve manuel AES |
| [ChatServerTest](ChatServerTest) | Sunucu entegrasyon testleri |
| [CryptoBenchmark](CryptoBenchmark) | AES doğrulaması ile süre ve bayt ölçümleri |
| [ChatClient](ChatClient) | Eski JSON istemcisi |
| [docs](docs) | Teknik rapor ve PDF içine gömülü deney kanıtları |
