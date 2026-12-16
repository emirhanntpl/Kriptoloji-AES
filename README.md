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
3. Soldan bir kişi seçip **Kodu doğrula** düğmesine basın. İki kişi de kendi ekranındaki 32 haneli kodu yüz yüze veya kimliği doğrulanmış başka bir kanaldan paylaşmalı ve diğerinin kodunu girmeli. Kod eşleşmezse göndermeyin. Bu adım ilk tanışmada ve kimlik değiştiğinde gerekir. Sonraki bağlantılarda üstteki açılır listeden aynı profili seçin. Rastgele Misafir adıyla yeni profil açarsanız doğrulama tekrarlanır.
4. İki taraf da doğrulamayı bitirdikten sonra Enter ile mesaj veya **+ PDF** ile en fazla 20 MB PDF gönderin. Doğrulanmamış göndericilerin iletileri atılır. Alınan PDF dosyaları istemcinin Downloads dizinine açık biçimde kaydedilir.
5. Genel sohbette gönderici çevrimiçi listedeki herkesin kodunu doğrulamalıdır. Her alıcıya ayrı bir şifreli kopya gider. Üyelik listesi sunucudan gelir. Sunucu bir üyeyi gizleyebilir veya iletileri düşürebilir. Teslim garantisi yoktur.

## Güvenlik kapsamı

### Otomatik kişi doğrulama

İlk görüşmede iki taraf kalıcı kimlik kodlarını bağımsız bir kanaldan karşılaştırır. Daha sonra uygulama her bağlantıda yeni oturum anahtarları üretir. Kalıcı ECDSA anahtarı profil adını ve oturumun açık anahtarlarını birlikte imzalar. Alıcı imzayı ve kayıtlı kimlik anahtarının özetini kontrol eder. Böylece RSA, DH, ECC veya KYBER seçimi değişse bile aynı kişi yeniden kod girmeden doğrulanır.

- İlk doğrulama kodu profil adı ve kimlik anahtarının SHA-256 özeti kullanılarak üretilen 128 bitlik bir değerdir. Aynı adla farklı anahtar gelirse **Kimlik değişti** uyarısı çıkar. Yeni kod doğrulanana kadar o kişiyle mesajlaşma engellenir. İmzası geçersiz bir paket kod girilerek onaylanamaz.
- Windows DPAPI, özel anahtarı ve doğrulanmış kişi kayıtlarını geçerli Windows hesabına bağlı olarak `%LOCALAPPDATA%\KriptoChat\Profiles` altında korur. Profiller aynı Windows hesabını kullanan kişiler arasında güvenlik sınırı oluşturmaz. İki yerel test penceresinde farklı adlar kullanın. Profil adı büyük/küçük harfe duyarlıdır.
- Uçtan uca modda iki tarafın da bu sürümü kullanması gerekir. Önceki sürümdeki geçici kimlikler için ilk doğrulama yeniden yapılır.

### Mesaj koruması

 Gönderenin seçimi RSA-OAEP-SHA256, DH, ECDH veya KYBER ile alıcı başına sır oluşturur. HKDF-SHA256 ile türetilen anahtarla AES-GCM metni, PDF adını ve içeriğini korur. ECDSA P-256 imzası göndericiyi, hedefi, sohbet türünü ve şifreli veriyi bağlar. Tekrarlanan zarflar oturum içinde reddedilir. Bağlantı katmanında AES ve HMAC ayrıca çalışır.

Sunucu kullanıcı adlarını, açık anahtarları, gönderici ve alıcı kimliklerini, paket boyutlarını ve zamanlamayı görebilir. Bu istemcinin zarflarını açmaz veya PDF olarak kaydetmez. Eski istemci ve test protokolü ayrı tutulur ve uçtan uca koruma sunmaz.

Bu eğitim protokolü bağımsız güvenlik denetiminden geçmedi. Oturum boyunca alıcı anahtarları sabittir. Mesaj başına ileri gizlilik garantisi yoktur. KYBER seçilse de imza klasik ECDSA kullanır. Her sohbette son 100 ileti bellekte tutulur. Yeni bağlantıda geçmiş sıfırlanır.