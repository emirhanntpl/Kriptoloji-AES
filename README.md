# Kriptoloji-AES

## KriptoChat

Windows'ta iki başlatıcı da aynı arayüzden iki pencere açar. Sunucu zaten çalışıyorsa yeniden kullanılır.

- `start.bat` standart modda başlar. AES ve HMAC bağlantıyı korur. Sunucu içeriği okuyabilir, metni konsola yazar ve PDF dosyalarını kaydeder. Kod doğrulama gerekmez.
- `start-secure.bat` uçtan uca modda başlar. Aşağıdaki doğrulama adımları bu mod içindir.

Sol alttaki **Mod değiştir** düğmesi onayla birlikte geçmişi ve taslakları temizler. Bağlıysanız yeni modda tekrar bağlanır. Yalnızca aynı moddaki kişiler birbirini görür.

### Elle başlatma ve uçtan uca doğrulama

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
3. Soldan bir kişi seçip **Kodu doğrula** düğmesine basın. İki kişi de kendi ekranındaki 32 haneli kodu yüz yüze veya kimliği doğrulanmış başka bir kanaldan paylaşmalı ve diğerinin kodunu girmeli. Kod eşleşmezse göndermeyin. Her yeni bağlantıda doğrulamayı tekrarlayın.
4. İki taraf da doğrulamayı bitirdikten sonra Enter ile mesaj veya **+ PDF** ile en fazla 20 MB PDF gönderin. Doğrulanmamış göndericilerin iletileri atılır. Alınan PDF dosyaları istemcinin Downloads dizinine açık biçimde kaydedilir.
5. Genel sohbette gönderici çevrimiçi listedeki herkesin kodunu doğrulamalıdır. Her alıcıya ayrı bir şifreli kopya gider. Üyelik listesi sunucudan gelir. Sunucu bir üyeyi gizleyebilir veya iletileri düşürebilir. Teslim garantisi yoktur.

## Güvenlik kapsamı

SecureChatConsole uçtan uca moddaki her bağlantıda yeni anahtarlar üretir. Kod, oturum kimliği, ad ve açık anahtar paketinin SHA-256 özetinin ilk 128 bitidir. Gönderenin seçimi RSA-OAEP-SHA256, DH, ECDH veya KYBER ile alıcı başına sır oluşturur. HKDF-SHA256 ile türetilen anahtarla AES-GCM metni, PDF adını ve içeriğini korur. ECDSA P-256 imzası göndericiyi, hedefi, sohbet türünü ve şifreli veriyi bağlar. Tekrarlanan zarflar oturum içinde reddedilir. Bağlantı katmanında AES ve HMAC ayrıca çalışır.

Sunucu kullanıcı adlarını, açık anahtarları, gönderici ve alıcı kimliklerini, paket boyutlarını ve zamanlamayı görebilir. Bu istemcinin zarflarını açmaz veya PDF olarak kaydetmez. Eski istemci ve test protokolü ayrı tutulur ve uçtan uca koruma sunmaz.

Bu eğitim protokolü bağımsız güvenlik denetiminden geçmedi. Oturum boyunca alıcı anahtarları sabittir. Mesaj başına ileri gizlilik garantisi yoktur. KYBER seçilse de imza klasik ECDSA kullanır. Her sohbette son 100 ileti bellekte tutulur. Yeni bağlantıda geçmiş sıfırlanır.