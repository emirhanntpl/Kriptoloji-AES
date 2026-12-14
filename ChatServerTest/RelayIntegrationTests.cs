
using System.Buffers.Binary;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using ChatServer.Models;
using ChatServer.Services;


public sealed class RelayIntegrationTests(
    Func<TcpClient, string, bool, CancellationToken, bool, Task<byte[]>> connectSecure)
{
    private static readonly AesEncryptionService aesService = new();

    public IEnumerable<(string Name, Func<Task> Run)> GetTests(string[] methods)
    {
        yield return ("Güvenli metin aktarımı", TestTextAsync);
        yield return ("Tek çerçeveli güvenli PDF uyumluluğu", TestPdfAsync);
        yield return ("Hatalı HMAC kontrolü", TestInvalidTagAsync);
        yield return ("Güvensiz çift yönlü metin ve PDF bütünlüğü", TestUnsecureAsync);
        yield return ("TCP parçalı, bitişik ve eksik çerçeve, yeniden bağlantı", TestFramingAsync);
        yield return ("Parçalı PDF ile eski güvenli alıcı uyumluluğu", () => TestChunkedAsync("RSA", false));
        yield return ("Yarım PDF aktarımı geçici dosyayı temizler", TestInterruptedPdfAsync);

        foreach (string method in methods)
        {
            yield return ($"{method} çift yönlü metin ve parçalı PDF", () => TestChunkedAsync(method));
        }
    }

    private async Task TestTextAsync()
    {
        var payload = new RelayPayload
        {
            Type = "text",
            Mode = "secure",
            Content = "Kriptoloji AES güvenli mesaj testi."
        };

        await TestRelayAsync(payload);
    }

    private async Task TestPdfAsync()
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

        await AssertServerPdfAsync(payload.FileName!, pdfBytes);
    }

    public static async Task TestUnsecureAsync()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        CancellationToken token = timeout.Token;
        using var sender = await ConnectUnsecureAsync(token);
        using var receiver = await ConnectUnsecureAsync(token);

        await ExpectPlainTextAsync(sender, receiver, "WIRESHARK_UNSECURE_METIN_01", token);
        await ExpectPlainTextAsync(receiver, sender, "GUVENSIZ_YANIT", token);

        byte[] bytes = CreateTestPdf();
        string name = $"unsecure_{Guid.NewGuid():N}.pdf";
        await SendAsync(sender.GetStream(), new RelayPayload
        {
            Mode = "unsecure", Type = "file", FileName = name,
            Content = Convert.ToBase64String(bytes)
        }, token);

        var packet = await ReadAsync<RelayPayload>(receiver.GetStream(), token);
        if (packet.Type != "file" || packet.Mode != "unsecure" || packet.FileName != name ||
            !bytes.SequenceEqual(Convert.FromBase64String(packet.Content!)))
        {
            throw new InvalidDataException("Güvensiz PDF içeriği değişti.");
        }

        await AssertServerPdfAsync(name, bytes);
    }

    public async Task TestChunkedAsync(string method, bool receiverSupportsChunks = true)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        CancellationToken token = timeout.Token;
        using var sender = new TcpClient();
        using var receiver = new TcpClient();
        byte[] senderKey = await connectSecure(sender, method, true, token, false);
        byte[] receiverKey = [];
        string directory = Directory.CreateTempSubdirectory("cryptochat-pdf-").FullName;

        try
        {
            receiverKey = await connectSecure(receiver, method, receiverSupportsChunks, token, false);
            var text = new RelayPayload
            {
                Type = "text", Mode = "secure", Content = "WIRESHARK_SECURE_METIN_01"
            };
            await SendSecureAsync(sender, senderKey, text, token);
            var receivedText = await ReadSecureAsync(receiver, receiverKey, token);
            if (receivedText.Content != text.Content)
            {
                throw new InvalidDataException("Güvenli metin eşleşmedi.");
            }

            text.Content = "GUVENLI_YANIT";
            await SendSecureAsync(receiver, receiverKey, text, token);
            if ((await ReadSecureAsync(sender, senderKey, token)).Content != text.Content)
            {
                throw new InvalidDataException("Güvenli yanıt eşleşmedi.");
            }

            byte[] bytes = CreateTestPdf(large: true);
            string name = $"chunked_{Guid.NewGuid():N}.pdf";
            string source = Path.Combine(directory, name);
            await File.WriteAllBytesAsync(source, bytes, token);

            int count = 0;
            await foreach (var chunk in PdfTransfer.ReadChunksAsync(source, name, token))
            {
                await SendSecureAsync(sender, senderKey, chunk, token);
                count++;
            }

            if (count < 2)
            {
                throw new InvalidDataException("Deneme PDF'si birden fazla parça içermiyor.");
            }

            byte[] receivedBytes;
            if (receiverSupportsChunks)
            {
                string? receivedPath = null;
                await using var output = new PdfTransfer(directory);
                for (int index = 0; index < count; index++)
                {
                    RelayPayload chunk = await ReadSecureAsync(receiver, receiverKey, token);
                    receivedPath = await output.AppendAsync(chunk, token);
                    if (index < count - 1 && receivedPath != null)
                    {
                        throw new InvalidDataException("PDF eksik parçalarla tamamlandı.");
                    }
                }

                receivedBytes = await File.ReadAllBytesAsync(receivedPath
                    ?? throw new InvalidDataException("Parçalı PDF tamamlanamadı."), token);
            }
            else
            {
                RelayPayload legacy = await ReadSecureAsync(receiver, receiverKey, token);
                if (legacy.Type != "file" || legacy.FileName != name)
                {
                    throw new InvalidDataException("Eski alıcının PDF paketi geçersiz.");
                }

                receivedBytes = Convert.FromBase64String(legacy.Content!);
            }

            if (!bytes.AsSpan().SequenceEqual(receivedBytes))
            {
                throw new InvalidDataException("Parçalı PDF içeriği değişti.");
            }

            await AssertServerPdfAsync(name, bytes);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(senderKey);
            CryptographicOperations.ZeroMemory(receiverKey);
            Directory.Delete(directory, recursive: true);
        }
    }

    private static async Task TestFramingAsync()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        CancellationToken token = timeout.Token;
        using var sender = await ConnectUnsecureAsync(token);
        using var receiver = await ConnectUnsecureAsync(token);

        byte[] first = Frame(new RelayPayload { Type = "text", Mode = "unsecure", Content = "ilk" });
        byte[] second = Frame(new RelayPayload { Type = "text", Mode = "unsecure", Content = "ikinci" });
        NetworkStream stream = sender.GetStream();
        await stream.WriteAsync(first.AsMemory(0, 2), token);
        await Task.Delay(20, token);
        byte[] remainder = [.. first.AsSpan(2), .. second];
        await stream.WriteAsync(remainder, token);

        if ((await ReadAsync<RelayPayload>(receiver.GetStream(), token)).Content != "ilk" ||
            (await ReadAsync<RelayPayload>(receiver.GetStream(), token)).Content != "ikinci")
        {
            throw new InvalidDataException("Çerçeveler doğru sırayla ayrıştırılmadı.");
        }

        await stream.WriteAsync(first.AsMemory(0, 6), token);
        sender.Client.Shutdown(SocketShutdown.Send);
        await ExpectClosedAsync(stream, token);

        using var invalid = await ConnectUnsecureAsync(token);
        await invalid.GetStream().WriteAsync(new byte[4], token);
        await ExpectClosedAsync(invalid.GetStream(), token);

        using var reconnected = await ConnectUnsecureAsync(token);
        await ExpectPlainTextAsync(reconnected, receiver, "yeniden bağlantı", token);
    }

    private async Task TestInterruptedPdfAsync()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        CancellationToken token = timeout.Token;
        string name = $"interrupted_{Guid.NewGuid():N}.pdf";
        using var sender = new TcpClient();
        byte[] key = await connectSecure(sender, "RSA", true, token, false);

        try
        {
            byte[] first = CreateTestPdf(large: true)[..PdfTransfer.ChunkSize];
            await SendSecureAsync(sender, key, new RelayPayload
            {
                Mode = "secure", Type = PdfTransfer.PacketType, FileName = name,
                TransferId = Guid.NewGuid(), ChunkCount = 2, ChunkIndex = 0,
                Content = Convert.ToBase64String(first)
            }, token);

            string directory = ServerPdfDirectory();
            while (!Directory.EnumerateFiles(directory, $"*_{name}.part").Any())
            {
                await Task.Delay(20, token);
            }

            NetworkStream stream = sender.GetStream();
            sender.Client.Shutdown(SocketShutdown.Send);
            await ExpectClosedAsync(stream, token);
            while (Directory.EnumerateFiles(directory, $"*_{name}.part").Any())
            {
                await Task.Delay(20, token);
            }

            if (Directory.EnumerateFiles(directory, $"*_{name}").Any())
            {
                throw new InvalidDataException("Yarım PDF tamamlanmış görünüyor.");
            }
        }
        finally
        {
            CryptographicOperations.ZeroMemory(key);
        }
    }

    private static async Task ExpectClosedAsync(NetworkStream stream, CancellationToken token)
    {
        if (await stream.ReadAsync(new byte[1], token) != 0)
        {
            throw new InvalidDataException("Bağlantı kapanmadı.");
        }
    }

    private static async Task<TcpClient> ConnectUnsecureAsync(CancellationToken token)
    {
        var client = new TcpClient();
        try
        {
            await client.ConnectAsync("127.0.0.1", 6161, token);
            NetworkStream stream = client.GetStream();
            await SendAsync(stream, new RelayPayload { Type = "session-init", Mode = "unsecure" }, token);
            if ((await ReadAsync<RelayPayload>(stream, token)).Type != "session-ready")
            {
                throw new InvalidDataException("Güvensiz oturum kaydı doğrulanmadı.");
            }

            return client;
        }
        catch
        {
            client.Dispose();
            throw;
        }
    }

    private static async Task ExpectPlainTextAsync(TcpClient sender, TcpClient receiver,
        string content, CancellationToken token)
    {
        await SendAsync(sender.GetStream(), new RelayPayload
        {
            Type = "text", Mode = "unsecure", Content = content
        }, token);
        if ((await ReadAsync<RelayPayload>(receiver.GetStream(), token)).Content != content)
        {
            throw new InvalidDataException("Güvensiz metin eşleşmedi.");
        }
    }

    private static Task SendSecureAsync(TcpClient client, byte[] key,
        RelayPayload payload, CancellationToken token) =>
        SendAsync(client.GetStream(),
            aesService.Encrypt(payload, key, AesEncryptionService.ClientToServer), token);

    private static async Task<RelayPayload> ReadSecureAsync(TcpClient client, byte[] key,
        CancellationToken token) =>
        aesService.Decrypt(await ReadAsync<SecureRelayPacket>(client.GetStream(), token),
            key, AesEncryptionService.ServerToClient);

    private static string ServerPdfDirectory()
    {
#if DEBUG
        const string configuration = "Debug";
#else
        const string configuration = "Release";
#endif
        return Path.Combine(Directory.GetCurrentDirectory(), "ChatServer", "bin",
            configuration, "net10.0", "ReceivedFiles");
    }

    private static async Task AssertServerPdfAsync(string name, byte[] expected)
    {
        string file = Directory.EnumerateFiles(ServerPdfDirectory(), $"*_{name}").Single();
        byte[] saved = await File.ReadAllBytesAsync(file);
        if (!expected.SequenceEqual(saved))
        {
            throw new InvalidDataException("Sunucudaki PDF içeriği değişti.");
        }
    }

    private async Task TestRelayAsync(
        RelayPayload payload)
    {
        using var timeout = new CancellationTokenSource(
            TimeSpan.FromSeconds(30));

        CancellationToken token = timeout.Token;

        using var receiver = new TcpClient();
        using var sender = new TcpClient();

        byte[] receiverKey =
            await connectSecure(receiver, "RSA", false, token, false);

        try
        {
            byte[] senderKey =
                await connectSecure(sender, "RSA", false, token, false);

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

    private async Task TestInvalidTagAsync()
    {
        using var timeout = new CancellationTokenSource(
            TimeSpan.FromSeconds(30));

        CancellationToken token = timeout.Token;

        using var client = new TcpClient();

        byte[] key =
            await connectSecure(client, "RSA", false, token, false);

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

    private static byte[] Frame<T>(T packet)
    {
        byte[] data = JsonSerializer.SerializeToUtf8Bytes(packet);
        byte[] frame = new byte[sizeof(int) + data.Length];
        BinaryPrimitives.WriteInt32LittleEndian(frame, data.Length);
        data.CopyTo(frame, sizeof(int));
        return frame;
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
    private static byte[] CreateTestPdf(bool large = false)
    {
        using var stream = new MemoryStream();

        void Write(string value)
        {
            stream.Write(Encoding.ASCII.GetBytes(value));
        }

        Write("%PDF-1.4\n");
        if (large)
        {
            string comment = "%" + new string(' ', 96) + "\n";
            for (int i = 0; i < 700; i++)
            {
                Write(comment);
            }
        }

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
