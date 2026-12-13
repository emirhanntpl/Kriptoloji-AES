
using System.Buffers.Binary;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using ChatServer.Models;
using ChatServer.Services;
using CryptoKeyExchange;

public static class RelayIntegrationTests
{
    private static readonly AesEncryptionService aesService = new();

    public static async Task<int> RunAsync()
    {
        int passed = 0;

        var tests = new (string Name, Func<Task> Test)[]
        {
            ("Güvenli metin aktarımı", TestTextAsync),
            ("Güvenli PDF aktarımı", TestPdfAsync),
            ("Hatalı HMAC kontrolü", TestInvalidTagAsync)
        };

        foreach (var test in tests)
        {
            try
            {
                await test.Test();

                Console.WriteLine(
                    $"[BAŞARILI] {test.Name}");

                passed++;
            }
            catch (Exception ex)
            {
                Console.WriteLine(
                    $"[BAŞARISIZ] {test.Name}: {ex.Message}");
            }
        }

        return passed;
    }

    private static async Task TestTextAsync()
    {
        var payload = new RelayPayload
        {
            Type = "text",
            Mode = "secure",
            Content = "Kriptoloji AES güvenli mesaj testi."
        };

        await TestRelayAsync(payload);
    }

    private static async Task TestPdfAsync()
    {
        byte[] pdfBytes = CreateTestPdf();

        var payload = new RelayPayload
        {
            Type = "file",
            Mode = "secure",
            FileName = $"test_{Guid.NewGuid():N}.pdf",
            Content = Convert.ToBase64String(pdfBytes)
        };

        await TestRelayAsync(payload);

#if DEBUG
        const string configuration = "Debug";
#else
        const string configuration = "Release";
#endif

        string directory = Path.Combine(
            Directory.GetCurrentDirectory(),
            "ChatServer",
            "bin",
            configuration,
            "net10.0",
            "ReceivedFiles");

        if (!Directory.Exists(directory))
        {
            throw new Exception(
                "Sunucunun PDF kayıt klasörü bulunamadı.");
        }

        string[] files = Directory.GetFiles(
            directory, $"*_{payload.FileName}");

        if (files.Length != 1)
        {
            throw new Exception(
                "Sunucuda kaydedilen PDF bulunamadı.");
        }

        byte[] savedBytes =
            await File.ReadAllBytesAsync(files[0]);

        if (!pdfBytes.SequenceEqual(savedBytes))
        {
            throw new Exception(
                "Kaydedilen PDF verisi değişmiş.");
        }
    }

    private static async Task TestRelayAsync(
        RelayPayload payload)
    {
        using var timeout = new CancellationTokenSource(
            TimeSpan.FromSeconds(30));

        CancellationToken token = timeout.Token;

        using var receiver = new TcpClient();
        using var sender = new TcpClient();

        byte[] receiverKey =
            await ConnectSecureAsync(receiver, token);

        try
        {
            byte[] senderKey =
                await ConnectSecureAsync(sender, token);

            try
            {
                SecureRelayPacket encryptedPacket =
                    aesService.Encrypt(
                        payload,
                        senderKey,
                        AesEncryptionService.ClientToServer);

                await SendAsync(
                    sender.GetStream(),
                    encryptedPacket,
                    token);

                SecureRelayPacket receivedPacket =
                    await ReadAsync<SecureRelayPacket>(
                        receiver.GetStream(), token);

                RelayPayload receivedPayload =
                    aesService.Decrypt(
                        receivedPacket,
                        receiverKey,
                        AesEncryptionService.ServerToClient);

                if (receivedPayload.Type != payload.Type ||
                    receivedPayload.Mode != payload.Mode ||
                    receivedPayload.Content != payload.Content ||
                    receivedPayload.FileName != payload.FileName)
                {
                    throw new Exception(
                        "Alınan veri orijinal veriyle eşleşmiyor.");
                }

                // Gönderenin anahtarıyla alıcı paketi çözülememeli.
                bool wrongKeyRejected = false;

                try
                {
                    aesService.Decrypt(
                        receivedPacket,
                        senderKey,
                        AesEncryptionService.ServerToClient);
                }
                catch (CryptographicException)
                {
                    wrongKeyRejected = true;
                }

                if (!wrongKeyRejected)
                {
                    throw new Exception(
                        "Alıcıya özel şifreleme doğrulanamadı.");
                }
            }
            finally
            {
                CryptographicOperations.ZeroMemory(senderKey);
            }
        }
        finally
        {
            CryptographicOperations.ZeroMemory(receiverKey);
        }
    }

    private static async Task TestInvalidTagAsync()
    {
        using var timeout = new CancellationTokenSource(
            TimeSpan.FromSeconds(30));

        CancellationToken token = timeout.Token;

        using var client = new TcpClient();

        byte[] key =
            await ConnectSecureAsync(client, token);

        try
        {
            var payload = new RelayPayload
            {
                Type = "text",
                Mode = "secure",
                Content = "Hatalı HMAC testi."
            };

            SecureRelayPacket packet =
                aesService.Encrypt(
                    payload,
                    key,
                    AesEncryptionService.ClientToServer);

            byte[] tag =
                Convert.FromBase64String(packet.Tag!);

            // HMAC değerinin ilk baytını değiştirir.
            tag[0] ^= 0xFF;

            packet.Tag = Convert.ToBase64String(tag);

            await SendAsync(
                client.GetStream(), packet, token);

            try
            {
                await ReadAsync<SecureRelayPacket>(
                    client.GetStream(), token);
            }
            catch (EndOfStreamException)
            {
                // Sunucu bağlantıyı kapattı.
                return;
            }

            throw new Exception(
                "Hatalı HMAC içeren bağlantı kapatılmadı.");
        }
        finally
        {
            CryptographicOperations.ZeroMemory(key);
        }
    }

    private static async Task<byte[]> ConnectSecureAsync(
        TcpClient client,
        CancellationToken token)
    {
        await client.ConnectAsync(
            "127.0.0.1", 6161, token);

        NetworkStream stream = client.GetStream();

        await SendAsync(stream, new TestPacket
        {
            Type = "key-exchange-init",
            Mode = "secure",
            Method = "RSA"
        }, token);

        TestPacket publicPacket =
            await ReadAsync<TestPacket>(stream, token);

        if (publicPacket.Type != "key-exchange-public" ||
            publicPacket.Mode != "secure" ||
            publicPacket.Method != "RSA")
        {
            throw new Exception(
                "Açık anahtar paketi geçersiz.");
        }

        byte[] salt =
            Convert.FromBase64String(publicPacket.Salt!);

        if (salt.Length != 32)
        {
            throw new Exception("Geçersiz salt.");
        }

        using RSA rsa = RSA.Create();

        rsa.ImportFromPem(publicPacket.Content!);

        byte[] aesKey =
            RandomNumberGenerator.GetBytes(16);

        try
        {
            byte[] encryptedKey =
                new RsaKeyExchange().EncryptKey(aesKey, rsa);

            await SendAsync(stream, new TestPacket
            {
                Type = "key-exchange-response",
                Mode = "secure",
                Method = "RSA",
                Content = Convert.ToBase64String(encryptedKey),
                Proof = CreateProof(aesKey, salt, "client")
            }, token);

            TestPacket ack =
                await ReadAsync<TestPacket>(stream, token);

            if (ack.Type != "key-exchange-ack" ||
                ack.Mode != "secure" ||
                ack.Method != "RSA" ||
                ack.Content != "OK")
            {
                throw new Exception(
                    "ACK paketi geçersiz.");
            }

            byte[] expectedProof =
                Convert.FromBase64String(
                    CreateProof(aesKey, salt, "server"));

            byte[] actualProof =
                Convert.FromBase64String(ack.Proof!);

            if (!CryptographicOperations.FixedTimeEquals(
                    expectedProof, actualProof))
            {
                throw new Exception(
                    "Sunucu doğrulaması başarısız.");
            }

            return aesKey;
        }
        catch
        {
            CryptographicOperations.ZeroMemory(aesKey);
            throw;
        }
    }

    private static string CreateProof(
        byte[] key,
        byte[] salt,
        string role)
    {
        using var hmac = new HMACSHA256(key);

        string message =
            $"key-confirmation/v1:RSA:{role}:" +
            Convert.ToBase64String(salt);

        return Convert.ToBase64String(
            hmac.ComputeHash(
                Encoding.UTF8.GetBytes(message)));
    }

    private static async Task SendAsync<T>(
        NetworkStream stream,
        T packet,
        CancellationToken token)
    {
        byte[] data =
            JsonSerializer.SerializeToUtf8Bytes(packet);

        byte[] length = new byte[4];

        BinaryPrimitives.WriteInt32LittleEndian(
            length, data.Length);

        await stream.WriteAsync(length, token);
        await stream.WriteAsync(data, token);
    }

    private static async Task<T> ReadAsync<T>(
        NetworkStream stream,
        CancellationToken token) where T : class
    {
        byte[] lengthBuffer = new byte[4];

        await stream.ReadExactlyAsync(
            lengthBuffer, token);

        int length =
            BinaryPrimitives.ReadInt32LittleEndian(lengthBuffer);

        if (length <= 0 || length > 50 * 1024 * 1024)
        {
            throw new Exception(
                "Geçersiz paket boyutu.");
        }

        byte[] data = new byte[length];

        await stream.ReadExactlyAsync(data, token);

        return JsonSerializer.Deserialize<T>(data)
               ?? throw new Exception(
                   "Paket okunamadı.");
    }

    // Test için tek sayfalık küçük bir PDF oluşturur.
    private static byte[] CreateTestPdf()
    {
        using var stream = new MemoryStream();

        void Write(string value)
        {
            stream.Write(Encoding.ASCII.GetBytes(value));
        }

        Write("%PDF-1.4\n");

        string[] objects =
        {
            "<< /Type /Catalog /Pages 2 0 R >>",

            "<< /Type /Pages /Kids [3 0 R] /Count 1 >>",

            "<< /Type /Page /Parent 2 0 R " +
            "/MediaBox [0 0 300 300] /Resources << >> " +
            "/Contents 4 0 R >>",

            "<< /Length 0 >>\nstream\nendstream"
        };

        var offsets = new List<long>();

        for (int i = 0; i < objects.Length; i++)
        {
            offsets.Add(stream.Position);

            Write($"{i + 1} 0 obj\n");
            Write(objects[i] + "\nendobj\n");
        }

        long xrefOffset = stream.Position;

        Write($"xref\n0 {objects.Length + 1}\n");
        Write("0000000000 65535 f \n");

        foreach (long offset in offsets)
        {
            Write($"{offset:D10} 00000 n \n");
        }

        Write("trailer\n");
        Write($"<< /Size {objects.Length + 1} /Root 1 0 R >>\n");
        Write($"startxref\n{xrefOffset}\n%%EOF\n");

        return stream.ToArray();
    }
}
