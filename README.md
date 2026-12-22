# KriptoChat — Güvenli Haberleşme Projesi

Karadeniz Teknik Üniversitesi · Of Teknoloji Fakültesi · Yazılım Mühendisliği Bölümü · Kriptoloji Dersi (2026–2027)

İki istemcinin merkezi bir TCP sunucusu (`6161` portu) üzerinden metin ve PDF dosyası paylaşabildiği, **güvensiz (şifresiz)**, **standart güvenli (AES-128 CTR + HMAC)** ve **uçtan uca şifreli (AES-256-GCM + ECDSA + DPAPI)** çalışma modlarını destekleyen .NET 10 uygulaması.

> **Önemli Mimari Not:** RSA-2048, Diffie-Hellman (2048-bit), ECDH (P-256) ve ML-KEM-768 (Kyber) doğrudan mesaj içeriğini değil, oturumun AES anahtarını paylaşmak için kullanılır. Uygulama düzeyindeki tüm metin ve PDF verileri AES ile şifrelenir.

---

## Proje Yapısı

| Proje / Klasör | Açıklama | Hedef Çatı |
|---|---|---|
| `ChatServer` | TCP `6161` dinleyicisi, 4 algoritmalı anahtar değişimi, HMAC kanıt doğrulama (`KeyConfirmationService`), AES-128 CTR + HMAC yönlendirme (`AesEncryptionService`) ve PDF kayıt servisi (`RelayService`). | `net10.0` |
| `CryptoKeyExchange` | `RsaKeyExchange`, `DhKeyExchange`, `EcdhKeyExchange`, `KyberKeyExchange` (ML-KEM-768), `KeyDerivationService` (HKDF-SHA256) ve kütüphanesiz [`ManualAes128`](CryptoKeyExchange/Algorithms/ManualAes128.cs). | `net10.0` |
| `SecureChatConsole` | Adına rağmen **Windows Forms** masaüstü uygulamasıdır (**KriptoChat**). İki mod destekler: Standart güvenli (`--standard`) ve Uçtan uca (`--secure`). | `net10.0-windows` |
| `ChatClient` | İlk güvensiz (`unsecure`) mod masaüstü istemcisi. Wireshark'ta şifresiz metin ve Base64 PDF trafiğini gözlemlemek için kullanılır. | `net10.0-windows` |
| `ChatServerTest` | 4 anahtar değişimi, hatalı HMAC reddi, güvenli metin/PDF aktarımı ve hatalı etiket kontrolünü içeren 8'li entegrasyon test projesi. | `net10.0` |
| `CryptoBenchmark` | 4 algoritmanın yerel ve TCP handshake süre/boyut ölçümlerini CSV/JSON olarak üreten benchmark ve `manual-aes` karşılaştırma aracı. | `net10.0` |
| `Wireshark` | İki fiziksel bilgisayarda 5 mod için `.pcapng` yakalama ve doğrulama rehberi. | Belge |

---

## Gereksinimler ve Kurulum

- **.NET 10 SDK** (Sunucu tarafı Fedora/Linux veya Windows üzerinde çalışabilir; masaüstü istemciler `net10.0-windows` hedefler ve çalıştırmak için Windows gerekir.)
- **NuGet Bağımlılığı:** `BouncyCastle.Cryptography` `2.7.0` (`CryptoKeyExchange` içinde RFC 7919 `ffdhe2048` DH ve FIPS 203 `ML-KEM-768` için kullanılır; RSA, ECDH, AES-GCM, HKDF, HMAC ve DPAPI için .NET standart kütüphaneleri kullanılır.)

### Derleme

Windows'ta depo kökünden (`cryptology.sln` tüm 6 projeyi içerir):

```powershell
dotnet build cryptology.sln -c Release
```

Linux / Fedora'da sunucu veya tüm çözümü (Windows hedefleme bayrağı ile) derlemek için:

```bash
dotnet build ChatServer/ChatServer.csproj -c Release
dotnet build cryptology.sln -c Release -p:EnableWindowsTargeting=true
```

---

## Çalıştırma Adımları

### A. Tek Bilgisayarda Hızlı Başlatma (Windows)

- **Standart Güvenli Mod (Sunucu + 2 KriptoChat penceresi):**
  ```bat
  start.bat
  ```
- **Uçtan Uca Şifreli Mod (Sunucu + 2 KriptoChat E2EE penceresi):**
  ```bat
  start-secure.bat
  ```
- **Güvensiz (`unsecure`) Mod (Wireshark karşılaştırması için):**
  Ayrı terminallerde sunucu ve 2 adet eski istemci başlatın:
  ```powershell
  dotnet run --project ChatServer/ChatServer.csproj -c Release
  dotnet run --project ChatClient/ChatClient.csproj -c Release
  dotnet run --project ChatClient/ChatClient.csproj -c Release
  ```
  *(Not: `ChatClient` ilk paket gönderildiğinde sunucuya kaydolduğu için iki pencere de bağlandıktan sonra her ikisinden birer ilk mesaj gönderin.)*

### B. İki Bilgisayarda Çalıştırma (Teslim / Wireshark Senaryosu)

1. **Bilgisayar A (Sunucu — Fedora veya Windows):**
   - Makinenin yerel ağ (LAN) IP adresini öğrenin (Windows: `ipconfig`, Linux: `ip -br address`).
   - Güvenlik duvarında **TCP `6161`** portuna izin verin.
   - Depo kökünden sunucuyu başlatın:
     ```bash
     dotnet run --project ChatServer/ChatServer.csproj -c Release
     ```
2. **Bilgisayar B (İstemciler — Windows):**
   - İki ayrı terminalde seçilen moda göre istemcileri başlatın:
     - Güvensiz mod: `dotnet run --project ChatClient/ChatClient.csproj -c Release`
     - Güvenli / E2EE mod: `dotnet run --project SecureChatConsole/SecureChatConsole.csproj -c Release` (standart mod için sonuna `-- --standard` eklenebilir)
   - Her iki pencerede de **IP** kutusuna Bilgisayar A'nın LAN IP adresini, **Port** kutusuna `6161` girin.
   - Güvenli istemcide yöntemlerden birini (**`RSA`**, **`DH`**, **`ECC`**, **`KYBER`**) seçip **Bağlan**'a basın.
3. **Doğrulama ve Mesajlaşma:**
   - **Standart modda:** Anahtar değişimi ve ACK doğrulaması tamamlandığında doğrudan metin veya **+ PDF** (en fazla 20 MB) gönderebilirsiniz. Sunucu içeriği çözer, konsola yazar ve PDF'leri `ReceivedFiles/` klasörüne kaydeder.
   - **Uçtan uca (E2EE) modda:** Soldan karşı kullanıcıyı seçip **Kodu doğrula** butonuna basın; iki taraf da kendi ekranındaki 32 haneli parmak izi kodunu doğruladıktan sonra mesajlaşabilir. Doğrulanan kimlikler `%LOCALAPPDATA%\KriptoChat\Profiles` altında Windows DPAPI ile saklanır; sonraki bağlantılarda aynı profil seçildiğinde otomatik doğrulanır. Alınan PDF'ler istemcide `Downloads/` klasörüne kaydedilir.

---

## Testler, Manuel AES ve Performans Ölçümleri

### 1. Entegrasyon Testleri (8/8)
Sunucu ayrı bir terminalde çalışırken:

```powershell
dotnet run --project ChatServerTest/ChatServerTest.csproj
```
- 4 algoritma (`RSA`, `DH`, `ECC`, `KYBER`) ile anahtar değişimi ve ACK doğrulaması
- Hatalı HMAC kanıtının reddi
- Güvenli metin aktarımı, güvenli PDF aktarımı ve hatalı HMAC etiketinin reddi

### 2. Sıfırdan Manuel AES-128 ve Kütüphane Karşılaştırması

Windows'ta KriptoChat'in sol alt köşesinde **Mod değiştir** düğmesinin altındaki **AES Karşılaştır** düğmesine tıklayın (Alt+A). İki sohbet modunda da sunucuya bağlanmadan açılır. Yalnızca deneme verisi kullanın. Pencere sohbet anahtarını kullanmaz ve girdileri sunucuya göndermez.

Yalnızca karşılaştırma penceresini başlatmak için aşağıdaki komutu çalıştırın.

```powershell
dotnet run --project SecureChatConsole -c Release -- --aes
```

| Deney | Ekranda kontrol edilecek sonuç |
|---|---|
| Tek blok | ECB ve dolgusuz girişte 16 baytlık çıktılar aynıdır. PKCS#7 seçildiğinde iki çıktı da 32 bayta çıkar. |
| Kısa metin | “Merhaba” 7 bayttır. PKCS#7 ile 9 bayt dolgu eklenir. |
| Tekrarlı bloklar | ECB'de ilk iki satır aynıdır. CBC'de **Yeni IV** ile iki sütun birlikte değişir. CTR'de iki uygulama aynı 12 baytlık nonce ve sayaç düzenini kullanır. |
| NIST FIPS 197 | HEX girdi ve anahtar sabittir. Her iki sonuç da yayımlanmış test değeriyle karşılaştırılır. |
| Özel giriş | Metin 1-64 UTF-8 baytı, deneme anahtarı 16 bayt olmalıdır. Dolgusuz ECB ve CBC için tam blok gerekir. |

Pencere ve konsol [aynı karşılaştırma kodunu](CryptoKeyExchange/Algorithms/AesComparison.cs) kullanır. CTR'de sayaç bloklarını bir tarafta [ManualAes128](CryptoKeyExchange/Algorithms/ManualAes128.cs), diğer tarafta .NET AES-ECB şifreler. Buradaki ayarlar sohbetin şifreleme biçimini değiştirmez.

Beş örneği konsolda çalıştırmak için aşağıdaki komutu kullanın.

```powershell
dotnet run --project CryptoBenchmark/CryptoBenchmark.csproj -- manual-aes
```

### 3. Anahtar Değişimi Performans Ölçümü (Benchmark)
Her algoritma için 1 ısınma + 10 ölçüm (toplam 40 tur) çalıştırıp sonuçları `CryptoBenchmark/Results/` altına CSV/JSON olarak kaydeder:

```powershell
# Yerel anahtar üretimi ve değişim süreleri
dotnet run --project CryptoBenchmark/CryptoBenchmark.csproj -c Release -- algorithm

# Gerçek TCP handshake süre ve boyutları (sunucu açıkken)
dotnet run --project CryptoBenchmark/CryptoBenchmark.csproj -c Release -- network 127.0.0.1 6161
```
Ayrıntılar için [CryptoBenchmark/README.md](CryptoBenchmark/README.md) ve [CryptoBenchmark/REPORT.md](CryptoBenchmark/REPORT.md) dosyalarına bakın.

### 4. Wireshark Paket Yakalama
İki bilgisayarda 5 mod için yakalama filtresi (`tcp port 6161`) ve kayıt adımları [Wireshark/README.md](Wireshark/README.md) dosyasındadır.

### 5. Teknik Rapor
Proje mimarisi, güvenli mod akışı, yöntem karşılaştırmaları, manuel AES doğrulaması ve görev dağılımı için [TEKNIK-RAPOR.md](TEKNIK-RAPOR.md) dosyasına bakın.
