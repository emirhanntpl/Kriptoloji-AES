# KriptoChat proje denetimi

Denetim 14 Aralık 2026’da resmî üç sayfalık ödev PDF’si esas alınarak yapıldı. Çalışma başlamadan önce `main` ve `origin/main` `76c0a32` commit’indeydi. Çalışma ağacı ve staged diff boştu. Yedi uzak dal listelendi. `feature/key-exchange-benchmark` dalı `844ed88` commit’inde, `main` ile aynı dosya içeriğindeydi. `9550569` her iki dalın geçmişindeydi. Başlangıçta Wireshark rehberi ve geçmiş benchmark CSV’leri vardı. Git geçmişinde ödev PDF’si ve `.pcapng` dosyası bulunmadı.

## İlk denetim

| Bileşen | Mevcut durum | PDF gereksinimi | Eksik | Yapılacak işlem |
|---|---|---|---|---|
| Sunucu ve yönlendirme | KISMEN TAMAMLANDI | PDF §1–2, iki istemci ve sunucu aracılığı | Güvensiz alıcı ilk veri paketinden önce kaydolmuyordu. Kontrollü kapatma yoktu. | Güvensiz açılış paketi ve TCP kopma senaryolarını doğrula. |
| Güvensiz metin ve PDF | KISMEN TAMAMLANDI | PDF §1–2, iki veri türü ve açık trafik | Sunucu güvensiz yükü işlemeksizin iletiyordu. Windows istemcinin başlık okuması tek okumaya dayanıyordu. | Açık yükü sunucuda işle, PDF’yi kaydet ve istemcinin çerçeve okumasını düzelt. |
| Güvenli metin ve PDF | KISMEN TAMAMLANDI | PDF §2, AES-128 ve şifreli dosya parçaları | Anahtar oturuma özeldi ve yeniden şifreleme vardı. PDF tek çerçeveydi. | Dosya parçalarını doğrula, diskte birleştir ve alıcıya yeniden şifrele. |
| Anahtar dağıtımı | TAMAMLANDI | PDF §3, RSA-2048, DH-2048, ECC ve ML-KEM-768 | Kodda DH zaten RFC 7919 ffdhe2048 idi. | Dört yöntemi ve ACK’yi yeniden test et. |
| Benchmark | TAMAMLANDI | PDF §3 ve §8, üç ölçüm ve yöntem başına on tekrar | Önceki ölçümler kaydedilmişti. | Yeni oturumda ölçümleri yeniden al ve ham sonuçları sakla. |
| Manuel AES | KISMEN TAMAMLANDI | PDF §5 ve §8, manuel kod ve kütüphane karşılaştırması | Manuel blok CTR içinde kullanılıyordu. Doğrudan .NET ve bilinen vektör karşılaştırması eksikti. | FIPS 197 vektörü, .NET ve CTR testi ekle. |
| Wireshark | TAMAMLANMADI | PDF §5 ve §7, iki uçtan yakalama ve her mod için kayıt | Rehber vardı, kayıt ve ekran görüntüsü yoktu. | Gerçek yerel kanıtı hazırla ve fiziksel deneyi raporda açık bırak. |
| README ve teknik rapor | TAMAMLANMADI | PDF §7–8, kurulum, çalıştırma ve 6–10 sayfalık rapor | Kök README kısa açıklamadan oluşuyordu. | Rehberi ve ölçümlere dayalı rapor taslağını hazırla. |

## Sonuç ve teslim kontrolü

| PDF | Gereksinim ve sonuç | Durum |
|---|---|---|
| §1 | Bir sunucu ve iki istemci aynı TCP portunda çift yönlü çalıştı. İstemciler sunucu üzerinden haberleşti. | TAMAMLANDI |
| §1 | Windows Forms arayüzünden PDF seçme ve iki fiziksel bilgisayarda uygulamayı çalıştırma. Windows projeleri Fedora’da derlendi. Windows çalıştırması ve LAN deneyi bekliyor. | DOĞRULANAMADI |
| §1–2 | Her iki modda metin ve PDF. Alıcıya ulaşan baytlar ve sunucu kaydı eşleşti. Güvenli PDF parçaları ayrı zarflarla işlendi. | TAMAMLANDI |
| §2–3 | Ayrı AES-128 oturumları, yeniden şifreleme, dört algoritma ve ACK. | TAMAMLANDI |
| §3, §8 | Her yöntem için 10 yerel anahtar üretimi ve 10 TCP handshake ölçümü. Üç istenen metrik, ham CSV ve ortalamalar hazır. | TAMAMLANDI |
| §5 | Manuel AES, bilinen vektör, .NET blok/CTR karşılaştırması ve şifre çözme. | TAMAMLANDI |
| §5, §7 | Her mod için gerçek loopback pcapng ve Wireshark görüntüsü var. İki farklı bilgisayardaki arayüzlerden yakalama bekliyor. | KISMEN TAMAMLANDI |
| §6 | Grup bilgi formu, fiziksel sunum ve soru-cevap. | DOĞRULANAMADI |
| §7 | Mevcut sunucu, istemciler ve manuel algoritma GitHub’da. Güncellenen kaynak, test ve belgeler yerel dalda. | KISMEN TAMAMLANDI |
| §7–8 | Teknik rapor gerekli sıra ve sayfa sayısıyla hazırlandı. Grup bilgileri, görev dağılımı, gerçek LAN adresleri ve LAN gözlemleri bekliyor. | KISMEN TAMAMLANDI |

Başlangıç ve son derlemeler Fedora 44, .NET SDK 10.0.405 ve Release yapılandırmasıyla yapıldı. Linux’ta tüm çözüm için Windows hedefleme gerekti. Ağ erişimi sınırlı olduğundan doğrulama mevcut NuGet önbelleğiyle yürütüldü. İlk Release testi 8/8 geçti. Son Debug ve Release çalıştırmalarının ikisi de 17/17 geçti. İki yapılandırmada sunucu Ctrl+C ile 0 çıkış kodu verdi. `cryptology.sln` Debug ve Release, `ChatClient.slnx` Release derlemelerinde 0 hata ve 0 uyarı görüldü. [Son test çıktısı](yerel-test-sonuclari.txt)

## Ölçüm koşulları

Sunucu ve benchmark ayrı süreçlerde aynı Fedora 44/i5-12500H bilgisayarında çalıştı. TCP hedefi `127.0.0.1:6161`. Anahtar üretme süresi public export işlemini de kapsar. DH ve ECDH için iki anahtar çifti, RSA ve ML-KEM için alıcı tarafındaki anahtar çifti ölçülür. TCP süresi bağlantı kurulduktan sonra ilk protokol mesajından ACK kanıtı doğrulanana kadar geçen süredir. Bayt sayısı iki yöndeki dört UTF-8 JSON çerçevesini ve dört adet 4 baytlık öneki kapsar. TCP/IP başlıkları bu toplama dahil edilmez. Üretim ve ağ sütunları iki bağımsız deneyden gelir. [Ölçüm açıklaması](../CryptoBenchmark/README.md) · [Yakalama kanıtları](../Wireshark/loopback/README.md)

| Yöntem | Üretim ort. (ms) | TCP değişimi ort. (ms) | TCP uygulama verisi ort. (B) |
|---|---:|---:|---:|
| RSA-2048 | 37,564 | 106,184 | 1401,5 |
| DH-2048 | 5,171 | 96,415 | 1295,5 |
| ECDH P-256 | 0,058 | 83,186 | 808,5 |
| ML-KEM-768 | 0,274 | 84,247 | 3793,0 |

## Ham ölçümler

Her satır iki bağımsız serinin aynı sıra numaralı ölçümlerini gösterir. [Yerel ham CSV](../CryptoBenchmark/Results/2026-12-14-loopback/algorithm-raw-results.csv) · [TCP ham CSV](../CryptoBenchmark/Results/2026-12-14-loopback/network-raw-results.csv)

| Yöntem | Tur | Üretim (ms) | TCP handshake (ms) | TCP uygulama (B) |
|---|---:|---:|---:|---:|
| RSA-2048 | 1 | 13,1370 | 111,7063 | 1411 |
| RSA-2048 | 2 | 32,7812 | 98,6132 | 1411 |
| RSA-2048 | 3 | 8,5926 | 112,6535 | 1391 |
| RSA-2048 | 4 | 38,1096 | 99,7145 | 1411 |
| RSA-2048 | 5 | 38,2803 | 110,8742 | 1371 |
| RSA-2048 | 6 | 34,1730 | 108,0967 | 1386 |
| RSA-2048 | 7 | 31,8911 | 87,6884 | 1436 |
| RSA-2048 | 8 | 71,9364 | 112,9047 | 1406 |
| RSA-2048 | 9 | 71,9049 | 108,4470 | 1396 |
| RSA-2048 | 10 | 34,8388 | 111,1442 | 1396 |
| DH-2048 | 1 | 5,2192 | 103,5502 | 1313 |
| DH-2048 | 2 | 5,1737 | 97,5280 | 1303 |
| DH-2048 | 3 | 5,0838 | 94,8302 | 1293 |
| DH-2048 | 4 | 5,2339 | 96,6555 | 1288 |
| DH-2048 | 5 | 5,4382 | 98,8894 | 1318 |
| DH-2048 | 6 | 5,4172 | 100,3211 | 1273 |
| DH-2048 | 7 | 5,0031 | 93,8134 | 1303 |
| DH-2048 | 8 | 5,1080 | 90,6689 | 1303 |
| DH-2048 | 9 | 5,2173 | 94,8227 | 1288 |
| DH-2048 | 10 | 4,8172 | 93,0753 | 1273 |
| ECDH P-256 | 1 | 0,0741 | 83,6234 | 797 |
| ECDH P-256 | 2 | 0,0581 | 82,6290 | 807 |
| ECDH P-256 | 3 | 0,0566 | 83,1284 | 832 |
| ECDH P-256 | 4 | 0,0570 | 82,5340 | 817 |
| ECDH P-256 | 5 | 0,0568 | 83,3849 | 807 |
| ECDH P-256 | 6 | 0,0542 | 82,9780 | 817 |
| ECDH P-256 | 7 | 0,0629 | 82,9491 | 817 |
| ECDH P-256 | 8 | 0,0544 | 82,6034 | 787 |
| ECDH P-256 | 9 | 0,0536 | 84,7502 | 802 |
| ECDH P-256 | 10 | 0,0553 | 83,2816 | 802 |
| ML-KEM-768 | 1 | 0,3257 | 84,7990 | 3804 |
| ML-KEM-768 | 2 | 0,2957 | 84,5369 | 3769 |
| ML-KEM-768 | 3 | 0,2856 | 84,7873 | 3764 |
| ML-KEM-768 | 4 | 0,2732 | 84,5844 | 3779 |
| ML-KEM-768 | 5 | 0,2817 | 85,7898 | 3869 |
| ML-KEM-768 | 6 | 0,2593 | 84,7457 | 3759 |
| ML-KEM-768 | 7 | 0,2537 | 83,9400 | 3829 |
| ML-KEM-768 | 8 | 0,2521 | 82,4880 | 3774 |
| ML-KEM-768 | 9 | 0,2504 | 83,8637 | 3784 |
| ML-KEM-768 | 10 | 0,2672 | 82,9317 | 3799 |

## Değişen dosyalar

| Dosya | Değişiklik |
|---|---|
| `ChatClient/MainForm.cs` | Bağlantıyı kesme, yeniden bağlanma ve dosya veya bağlantı hatalarını kullanıcıya gösterme. |
| `ChatClient/Services/FileServices.cs` | PDF boyutu ve imzası kontrolü, güvenli ve benzersiz kayıt adı. |
| `ChatClient/Services/NetworkService.cs` | Oturum açılış paketi, tam çerçeve okuma, seri yazma ve bağlantıya bağlı temizleme. |
| `ChatServer/Models/KeyExchangePacket.cs` | PDF parça desteğinin isteğe bağlı bildirilmesi. |
| `ChatServer/Models/RelayPayload.cs` | Aktarım kimliği, parça sırası ve toplam parça sayısı. |
| `ChatServer/PdfTransfer.cs` | Parçalı okuma, sıra ve sınır doğrulama, diskte birleştirme, yarım dosya temizliği. |
| `ChatServer/RelayService.cs` | Güvensiz ve güvenli yüklerin işlenmesi, ortak PDF doğrulaması ve sunucu kaydı. |
| `ChatServer/SecureChatServer.cs` | Güvensiz oturum yanıtı, kontrollü kapatma ve güvenli parçaların alıcı anahtarıyla iletilmesi. |
| `SecureChatConsole/Program.cs` | Güvenli PDF parça gönderimi, kaydetme ve eski sunucuya tek çerçeveli aktarım. |
| `ChatServerTest/Program.cs` | Dört yöntem için ortak test anahtar değişimi, test adları ve yakalama koşuları. |
| `ChatServerTest/RelayIntegrationTests.cs` | Dört yöntemde çift yönlü mesaj ve parçalı PDF testleri. Açık trafik, TCP framing, yeniden bağlanma, yarım aktarım ve eski istemci uyumluluğu testleri. |
| `ChatServerTest/ManualAesTests.cs` | FIPS 197 vektörü, .NET blok ve CTR karşılaştırması, şifre çözme. |
| `CryptoBenchmark/README.md`, `CryptoBenchmark/REPORT.md` | Güncel ölçüm bağlantısı ve tarihsel koşunun commit kaydı. |
| `algorithm-raw-results.csv`, `algorithm-summary.csv`, `algorithm-environment.json` | Yeni 40 yerel kriptografi turu, özet ve ortam bilgileri. Dosyalar `CryptoBenchmark/Results/2026-12-14-loopback/` altında. |
| `network-raw-results.csv`, `network-summary.csv`, `network-environment.json` | Yeni 40 TCP handshake turu, özet ve ortam bilgileri. Dosyalar aynı ölçüm dizininde. |
| `Wireshark/README.md`, `Wireshark/loopback/README.md` | Fiziksel yakalama adımları ve yerelde gözlenen protokol ayrıntıları. |
| `unsecure-mode.pcapng`, `secure-mode.pcapng`, `unsecure-wireshark.png`, `secure-wireshark.png` | `Wireshark/loopback/` altında iki gerçek yakalama ve bunlardan alınmış ekran görüntüleri. |
| `README.md` | Windows ve Fedora kurulum, derleme, çalıştırma, test, gönderim, ölçüm ve yakalama rehberi. |
| `docs/PROJE-DENETIMI.md`, `docs/yerel-test-sonuclari.txt` | PDF gereksinim tablosu, yapılan işler, ham ölçüm dökümü ve test çıktısı. |
| `output/pdf/KriptoChat-Teknik-Rapor.pdf` | Ödev sırasındaki 11 başlığı ve yerel kanıtları içeren sekiz sayfalık teknik rapor taslağı. |
