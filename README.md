# Kriptoloji-AES

## KriptoChat

Windows ve .NET 10 SDK ile proje klasöründe sunucuyu çalıştırın.

```powershell
dotnet run --project ChatServer
```

Her kullanıcı için ayrı terminalde güvenli istemciyi başlatın.

```powershell
dotnet run --project SecureChatConsole
```

1. Görünen adı, sunucu adresini ve portu girin. Aynı bilgisayarda varsayılan adres 127.0.0.1 ve port 6161.
2. RSA, DH, ECC veya KYBER seçip **Bağlan** düğmesine basın. Yöntemi değiştirmek için yeniden bağlanın.
3. **Genel sohbet** tüm bağlı güvenli istemcilere gider. Birebir gönderim için soldan çevrimiçi bir oturum seçin. Adın yanındaki altı karakter oturumu ayırt eder. Adlar kimlik doğrulaması sağlamaz.
4. Enter ile mesaj gönderin. **+ PDF** seçilen PDF'yi hemen gönderir (en fazla 20 MB). Alınan dosyalar istemci uygulamasının Downloads dizinine kaydedilir.

Her sohbette son 100 ileti bellekte tutulur. Yeni bağlantıda geçmiş sıfırlanır. Çevrimdışı teslimat ve okundu bilgisi yoktur.

AES ve HMAC istemci ile sunucu arasındaki aktarımı korur. Sunucu içeriği çözer, metni konsola yazar ve PDF'leri ReceivedFiles dizinine kaydeder. Birebir iletiler de buna dahildir. HMAC etiketi alınan paketin bütünlüğünü belirtir. Uçtan uca şifreleme yoktur.
