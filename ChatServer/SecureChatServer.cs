
using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text.Json;
using ChatServer.Models;
using ChatServer.Services;

namespace DefaultNamespace;

public class SecureChatServer
{
    private const int MaxPacketSize = 50 * 1024 * 1024;
    private const int MaxKeyExchangePacketSize = 64 * 1024;

    private static readonly ConcurrentDictionary<string, ConnectionState>
        connectedClients = new();

    private static readonly KeyExchangeService
        keyExchangeService = new();

    private static readonly KeyConfirmationService
        keyConfirmationService = new();

    private static readonly AesEncryptionService
        aesEncryptionService = new();

    private static readonly RelayService
        relayService = new();

    private sealed class ConnectionState
    {
        public ClientSession Session { get; }

        public NetworkStream Stream { get; }

        public SemaphoreSlim SendLock { get; } = new(1, 1);

        public string? Bundle { get; set; }
        public string? Name { get; set; }
        public string? Mode { get; set; }

        public ConnectionState(ClientSession session)
        {
            Session = session;
            Stream = session.Client.GetStream();
        }
    }

    static async Task Main(string[] args)
    {
        int port = 6161;

        TcpListener listener = new TcpListener(IPAddress.Any, port);

        listener.Start();

        Console.WriteLine(
            $"[SUNUCU] Başlatıldı. {port} portu dinleniyor...");

        Console.WriteLine(
            "[SUNUCU] İstemcilerin bağlanması bekleniyor...\n");

        while (true)
        {
            TcpClient client = await listener.AcceptTcpClientAsync();

            _ = HandleClientAsync(client);
        }
    }

    // İstemci bağlantısını ve oturumunu yönetir.
    private static async Task HandleClientAsync(TcpClient client)
    {
        using var session = new ClientSession(client);

        string clientId = session.ClientId;

        try
        {
            var connection = new ConnectionState(session);

            Console.WriteLine(
                $"[BAĞLANTI] Yeni istemci bağlandı. ID: {clientId}");

            while (true)
            {
                byte[] dataBuffer = await ReadFrameAsync(
                    connection.Stream, MaxPacketSize);

                if (PlainFrame.Matches(dataBuffer))
                {
                    await HandlePlainAsync(connection, PlainFrame.Decode(dataBuffer));
                    continue;
                }
                if (connection.Mode == "plain") throw new InvalidDataException("Oturum modu değiştirilemez.");

                KeyExchangePacket packet =
                    JsonSerializer.Deserialize<KeyExchangePacket>(dataBuffer)
                    ?? throw new InvalidDataException("Paket okunamadı.");

                // Anahtar değişimi isteğini normal mesajlardan ayırır.
                if (packet.Type == "key-exchange-init")
                {
                    if (connection.Mode != null)
                    {
                        throw new InvalidOperationException(
                            "Oturum modu zaten belirlenmiş.");
                    }

                    if (dataBuffer.Length > MaxKeyExchangePacketSize)
                    {
                        throw new InvalidDataException(
                            "Anahtar değişimi paketi çok büyük.");
                    }

                    await HandleKeyExchangeAsync(connection, packet);

                    connection.Mode = "secure";

                    connectedClients.TryAdd(clientId, connection);

                    Console.WriteLine(
                        $"[GÜVENLİ OTURUM] {clientId} hazır. " +
                        $"Algoritma: {session.KeyExchangeMethod}");

                    continue;
                }

                // Beklenmeyen anahtar değişimi paketlerini engeller.
                if (string.IsNullOrWhiteSpace(packet.Type) ||
                    packet.Type.StartsWith(
                        "key-exchange",
                        StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidDataException(
                        "Beklenmeyen paket türü.");
                }

                // Güvenli haberleşme kontrolü.
                if (packet.Mode == "secure")
                {
                    if (connection.Mode != "secure" ||
                        !session.IsSecure)
                    {
                        throw new InvalidOperationException(
                            "Önce anahtar değişimi yapılmalıdır.");
                    }

                    SecureRelayPacket securePacket =
                        JsonSerializer.Deserialize<SecureRelayPacket>(dataBuffer)
                        ?? throw new InvalidDataException(
                            "Şifreli paket okunamadı.");

                    await HandleSecureRelayAsync(
                        connection, securePacket);

                    continue;
                }

                if (packet.Mode != "unsecure")
                {
                    throw new InvalidDataException(
                        "Geçersiz haberleşme modu.");
                }

                // Güvenli oturumun güvensiz moda geçmesini engeller.
                if (connection.Mode == "secure")
                {
                    throw new InvalidOperationException(
                        "Güvenli oturumda şifresiz paket gönderilemez.");
                }

                // Güvensiz oturumu kaydeder.
                if (connection.Mode == null)
                {
                    connection.Mode = "unsecure";

                    connectedClients.TryAdd(clientId, connection);

                    Console.WriteLine(
                        $"[GÜVENSİZ OTURUM] {clientId} hazır.");
                }

                // Yalnızca oturum açmak için gönderilen paket.
                if (packet.Type == "session-init")
                {
                    continue;
                }

                Console.WriteLine(
                    $"[MESAJ] {clientId} istemcisinden " +
                    $"{dataBuffer.Length} bayt veri alındı.");

                await BroadcastToOtherClientsAsync(
                    clientId, dataBuffer);
            }
        }
        catch (EndOfStreamException)
        {
            Console.WriteLine(
                $"[BAĞLANTI] İstemci {clientId} bağlantıyı sonlandırdı.");
        }
        catch (Exception ex)
        {
            Console.WriteLine(
                $"[HATA] İstemci {clientId}: {ex.Message}");
        }
        finally
        {
            if (connectedClients.TryRemove(clientId, out var departed) && departed.Name != null)
                await (departed.Mode == "plain" ? PublishPlainAsync() : PublishMembersAsync());

            Console.WriteLine(
                $"[AYRILMA] İstemci bağlantısı kapatıldı. ID: {clientId}");
        }
    }

    // TCP üzerinden gelen paketi eksiksiz okur.
    private static async Task<byte[]> ReadFrameAsync(
        NetworkStream stream,
        int maxPacketSize,
        CancellationToken cancellationToken = default)
    {
        byte[] lengthBuffer = new byte[4];

        await stream.ReadExactlyAsync(
            lengthBuffer, cancellationToken);

        int dataLength =
            BinaryPrimitives.ReadInt32LittleEndian(lengthBuffer);

        if (dataLength <= 0 || dataLength > maxPacketSize)
        {
            throw new InvalidDataException(
                "Geçersiz paket boyutu.");
        }

        byte[] dataBuffer = new byte[dataLength];

        await stream.ReadExactlyAsync(
            dataBuffer, cancellationToken);

        return dataBuffer;
    }

    // İstemciden gelen anahtar değişimi paketini okur.
    private static async Task<KeyExchangePacket>
        ReadKeyExchangePacketAsync(
            NetworkStream stream,
            CancellationToken cancellationToken)
    {
        byte[] dataBuffer = await ReadFrameAsync(
            stream,
            MaxKeyExchangePacketSize,
            cancellationToken);

        return JsonSerializer.Deserialize<KeyExchangePacket>(dataBuffer)
               ?? throw new InvalidDataException(
                   "Anahtar değişimi paketi okunamadı.");
    }

    // TCP paketlerini eş zamanlı gönderimlere karşı korur.
    private static async Task SendFrameAsync(
        ConnectionState connection,
        byte[] data,
        CancellationToken cancellationToken = default)
    {
        await connection.SendLock.WaitAsync(cancellationToken);

        try
        {
            byte[] lengthPrefix = new byte[4];

            BinaryPrimitives.WriteInt32LittleEndian(
                lengthPrefix, data.Length);

            await connection.Stream.WriteAsync(
                lengthPrefix, cancellationToken);

            await connection.Stream.WriteAsync(
                data, cancellationToken);
        }
        catch
        {
            connection.Session.Client.Close();
            throw;
        }
        finally
        {
            connection.SendLock.Release();
        }
    }

    // Anahtar değişimi ve ACK paketlerini gönderir.
    private static async Task SendKeyExchangePacketAsync(
        ConnectionState connection,
        KeyExchangePacket packet,
        CancellationToken cancellationToken = default)
    {
        byte[] data =
            JsonSerializer.SerializeToUtf8Bytes(packet);

        await SendFrameAsync(
            connection, data, cancellationToken);
    }

    // İstemcinin seçtiği algoritmaya göre AES anahtarı elde eder.
    private static async Task HandleKeyExchangeAsync(
        ConnectionState connection,
        KeyExchangePacket request)
    {
        if (request.Type != "key-exchange-init" ||
            request.Mode != "secure")
        {
            throw new InvalidDataException(
                "Geçersiz anahtar değişimi isteği.");
        }

        string method = request.Method?.ToUpperInvariant()
                        ?? throw new InvalidDataException(
                            "Anahtar değişimi yöntemi belirtilmedi.");

        using var timeout = new CancellationTokenSource(
            TimeSpan.FromSeconds(30));

        CancellationToken cancellationToken = timeout.Token;

        byte[] salt = RandomNumberGenerator.GetBytes(32);

        byte[] aesKey;

        string clientProof;

        Console.WriteLine(
            $"[ANAHTAR DEĞİŞİMİ] {method} işlemi başlatıldı.");

        switch (method)
        {
            case "RSA":
            {
                using RSA rsa =
                    keyExchangeService.GenerateRsaKeys();

                string publicKey =
                    keyExchangeService.GetRsaPublicKey(rsa);

                var response = await ExchangePublicKeyAsync(
                    connection, method, publicKey,
                    salt, cancellationToken);

                clientProof = response.Proof;

                aesKey = keyExchangeService.DecryptRsaKey(
                    response.Content, rsa);

                break;
            }

            case "DH":
            {
                var dh =
                    keyExchangeService.GenerateDhKeys();

                string publicKey = Convert.ToBase64String(
                    keyExchangeService.GetDhPublicKey(dh));

                var response = await ExchangePublicKeyAsync(
                    connection, method, publicKey,
                    salt, cancellationToken);

                clientProof = response.Proof;

                aesKey = keyExchangeService.DeriveDhKey(
                    dh, response.Content, salt);

                break;
            }

            case "ECC":
            {
                using var ecdh =
                    keyExchangeService.GenerateEcdhKeys();

                string publicKey = Convert.ToBase64String(
                    keyExchangeService.GetEcdhPublicKey(ecdh));

                var response = await ExchangePublicKeyAsync(
                    connection, method, publicKey,
                    salt, cancellationToken);

                clientProof = response.Proof;

                aesKey = keyExchangeService.DeriveEcdhKey(
                    ecdh, response.Content, salt);

                break;
            }

            case "KYBER":
            {
                var kyber =
                    keyExchangeService.GenerateKyberKeys();

                string publicKey = Convert.ToBase64String(
                    keyExchangeService.GetKyberPublicKey(kyber));

                var response = await ExchangePublicKeyAsync(
                    connection, method, publicKey,
                    salt, cancellationToken);

                clientProof = response.Proof;

                aesKey = keyExchangeService.DeriveKyberKey(
                    kyber, response.Content, salt);

                break;
            }

            default:
                throw new NotSupportedException(
                    $"Desteklenmeyen algoritma: {method}");
        }

        try
        {
            if (aesKey.Length != 16)
            {
                throw new CryptographicException(
                    "AES anahtarı 16 bayt olmalıdır.");
            }

            // İstemcinin aynı AES anahtarına sahip olduğunu doğrular.
            bool isVerified =
                keyConfirmationService.VerifyProof(
                    aesKey,
                    salt,
                    method,
                    "client",
                    clientProof);

            if (!isVerified)
            {
                throw new CryptographicException(
                    "İstemci anahtar doğrulaması başarısız.");
            }

            // Doğrulanan AES anahtarını istemci oturumuna kaydeder.
            connection.Session.SetAesKey(aesKey, method);

            // Sunucunun doğrulama kanıtını oluşturur.
            string serverProof =
                keyConfirmationService.CreateProof(
                    aesKey,
                    salt,
                    method,
                    "server");

            // ACK paketini istemciye gönderir.
            var ackPacket = new KeyExchangePacket
            {
                Type = "key-exchange-ack",
                Mode = "secure",
                Method = method,
                Content = "OK",
                Proof = serverProof
            };

            await SendKeyExchangePacketAsync(
                connection, ackPacket, cancellationToken);

            Console.WriteLine(
                $"[BAŞARILI] {method} anahtar değişimi tamamlandı.");

            Console.WriteLine(
                "[ACK] Anahtar doğrulaması başarılı.");

            Console.WriteLine(
                "[AES] AES-128 oturum anahtarı oluşturuldu.");
        }
        finally
        {
            // Oturumda saklanan kopya dışındaki anahtarı temizler.
            CryptographicOperations.ZeroMemory(aesKey);
        }
    }

    // Açık anahtarı gönderir ve istemcinin cevabını alır.
    private static async Task<(byte[] Content, string Proof)>
        ExchangePublicKeyAsync(
            ConnectionState connection,
            string method,
            string publicKey,
            byte[] salt,
            CancellationToken cancellationToken)
    {
        var publicKeyPacket = new KeyExchangePacket
        {
            Type = "key-exchange-public",
            Mode = "secure",
            Method = method,
            Content = publicKey,
            Salt = Convert.ToBase64String(salt)
        };

        await SendKeyExchangePacketAsync(
            connection, publicKeyPacket, cancellationToken);

        KeyExchangePacket response =
            await ReadKeyExchangePacketAsync(
                connection.Stream, cancellationToken);

        if (response.Type != "key-exchange-response" ||
            response.Mode != "secure" ||
            response.Method != method ||
            string.IsNullOrWhiteSpace(response.Content) ||
            string.IsNullOrWhiteSpace(response.Proof))
        {
            throw new InvalidDataException(
                "Geçersiz anahtar değişimi cevabı.");
        }

        return (
            Convert.FromBase64String(response.Content),
            response.Proof
        );
    }

    // Güvensiz mesajları diğer güvensiz istemcilere yönlendirir.
    private static async Task BroadcastToOtherClientsAsync(
        string senderId,
        byte[] data)
    {
        foreach (var kvp in connectedClients)
        {
            if (kvp.Key == senderId)
            {
                continue;
            }

            if (kvp.Value.Mode != "unsecure")
            {
                continue;
            }

            try
            {
                await SendFrameAsync(kvp.Value, data);

                Console.WriteLine(
                    $"[YÖNLENDİRME] Veri {senderId} adresinden " +
                    $"{kvp.Key} adresine iletildi.");
            }
            catch (Exception ex)
            {
                Console.WriteLine(
                    $"[YÖNLENDİRME HATASI] {kvp.Key}: {ex.Message}");
            }
        }
    }

    // Gönderenin oturum anahtarıyla şifreyi çözer.

    private static async Task HandleSecureRelayAsync(
        ConnectionState connection,
        SecureRelayPacket packet)
    {
        byte[] senderKey =
            connection.Session.GetAesKeyCopy()
            ?? throw new CryptographicException(
                "Gönderenin AES anahtarı bulunamadı.");

        RelayPayload payload;

        try
        {
            payload = aesEncryptionService.Decrypt(
                packet,
                senderKey,
                AesEncryptionService.ClientToServer);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(senderKey);
        }

        string senderId = connection.Session.ClientId;

        Console.WriteLine(
            $"[ŞİFRE ÇÖZÜLDÜ] {senderId}");

        if (payload.Type is "join" or "join-standard")
        {
            string name = payload.DisplayName?.Trim() ?? "";
            if (connection.Name != null || name.Length is < 1 or > 24 ||
                name.Any(c => !char.IsLetterOrDigit(c) && !" ._-".Contains(c)))
                throw new InvalidDataException("Geçersiz kullanıcı adı.");
            if (payload.Type == "join" && payload.Content is not { Length: > 0 and <= 8192 })
                throw new InvalidDataException("Uçtan uca anahtar paketi gerekli.");
            connection.Bundle = payload.Type == "join" ? payload.Content : "";
            connection.Name = name;
            await PublishMembersAsync();
            return;
        }
        if (payload.Type == "sealed")
        {
            if (string.IsNullOrEmpty(connection.Bundle) || payload.RecipientId == null ||
                payload.Data == null || payload.Content is not { Length: > 0 and <= 8192 })
                throw new InvalidDataException("Geçersiz zarf.");
            await BroadcastSecureAsync(senderId, new RelayPayload
            {
                Type = "sealed", Mode = "secure", SenderId = senderId,
                RecipientId = payload.RecipientId, Data = payload.Data, Content = payload.Content
            });
            return;
        }
        if (!string.IsNullOrEmpty(connection.Bundle)) throw new InvalidDataException("Şifreli zarf gerekli.");
        if (payload.Type is not ("text" or "file"))
            throw new InvalidDataException("Geçersiz ileti türü.");
        payload.SenderId = senderId;
        payload.DisplayName = connection.Name;
        payload.Members = null;
        await relayService.ProcessPayloadAsync(
            payload, senderId);

        await BroadcastSecureAsync(senderId, payload, connection.Name != null);
    }

    private static async Task HandlePlainAsync(ConnectionState connection, RelayPayload message)
    {
        string id = connection.Session.ClientId;
        if (message.Type == "join" && connection.Mode == null)
        {
            var name = message.DisplayName?.Trim() ?? "";
            if (name.Length is < 1 or > 24 || name.Any(c => !char.IsLetterOrDigit(c) && !" ._-".Contains(c)))
                throw new InvalidDataException("Geçersiz ad.");
            connection.Mode = "plain";
            connection.Name = name;
            connectedClients.TryAdd(id, connection);
            await PublishPlainAsync();
            return;
        }
        if (connection.Mode != "plain" || message.Type is not ("text" or "file"))
            throw new InvalidDataException("Önce güvensiz oturum açılmalı.");

        var frame = PlainFrame.Encode(new RelayPayload
        {
            Type = message.Type, Mode = PlainFrame.Mode, SenderId = id, DisplayName = connection.Name,
            RecipientId = message.RecipientId, FileName = message.FileName
        }, message.Data ?? System.Text.Encoding.UTF8.GetBytes(message.Content!));
        foreach (var (target, peer) in connectedClients)
        {
            if (peer.Mode == "plain" && target != id && (message.RecipientId == null || message.RecipientId == target))
                await SendPlainAsync(peer, frame);
        }
    }

    private static async Task SendPlainAsync(ConnectionState peer, byte[] frame)
    {
        try { await SendFrameAsync(peer, frame); }
        catch (Exception ex) when (ex is IOException or SocketException or ObjectDisposedException)
        {
            peer.Session.Client.Close();
        }
    }

    private static readonly SemaphoreSlim plainPresence = new(1, 1);

    private static async Task PublishPlainAsync()
    {
        await plainPresence.WaitAsync();
        try
        {
            var peers = connectedClients.Where(p => p.Value.Mode == "plain").ToArray();
            var roster = new RelayPayload
            {
                Mode = PlainFrame.Mode, Type = "members",
                Members = peers.ToDictionary(p => p.Key, p => p.Value.Name!),
                Bundles = peers.ToDictionary(p => p.Key, _ => "")
            };
            foreach (var (id, peer) in peers)
            {
                roster.RecipientId = id;
                await SendPlainAsync(peer, PlainFrame.Encode(roster));
            }
        }
        finally { plainPresence.Release(); }
    }

    private static readonly SemaphoreSlim presenceLock = new(1, 1);

    private static async Task PublishMembersAsync()
    {
        await presenceLock.WaitAsync();
        try
        {
            foreach (var snapshot in connectedClients.Where(x => x.Value.Name != null && x.Value.Mode == "secure")
                         .GroupBy(x => x.Value.Bundle == ""))
            {
                var members = snapshot.ToDictionary(x => x.Key, x => x.Value.Name!);
                await BroadcastSecureAsync("", new RelayPayload
                {
                    Mode = "secure", Type = "members", Members = members,
                    Bundles = snapshot.ToDictionary(x => x.Key, x => x.Value.Bundle!)
                });
            }
        }
        finally { presenceLock.Release(); }
    }

    // Her güvenli alıcı için veriyi yeniden şifreler.

    private static async Task BroadcastSecureAsync(
        string senderId,
        RelayPayload payload, bool standard = false)
    {
        foreach (var kvp in connectedClients)
        {
            if (kvp.Key == senderId)
            {
                continue;
            }

            ConnectionState recipient = kvp.Value;

            if (payload.Type == "members" && !payload.Members!.ContainsKey(kvp.Key))
                continue;
            if (payload.Type != "members" && payload.RecipientId != null && payload.RecipientId != kvp.Key)
                continue;

            // Keep legacy, standard and end-to-end sessions isolated.
            if (payload.Type != "members" &&
                (payload.Type == "sealed" ? string.IsNullOrEmpty(recipient.Bundle) :
                    (standard ? recipient.Bundle != "" : recipient.Bundle != null)))
                continue;
            if (recipient.Mode != "secure")
            {
                continue;
            }

            try
            {
                byte[]? recipientKey =
                    recipient.Session.GetAesKeyCopy();

                if (recipientKey == null)
                {
                    continue;
                }

                if (payload.Type == "members")
                    payload.RecipientId = kvp.Key;

                SecureRelayPacket encryptedPacket;

                try
                {
                    encryptedPacket =
                        aesEncryptionService.Encrypt(
                            payload,
                            recipientKey,
                            AesEncryptionService.ServerToClient);
                }
                finally
                {
                    CryptographicOperations.ZeroMemory(
                        recipientKey);
                }

                byte[] data =
                    JsonSerializer.SerializeToUtf8Bytes(
                        encryptedPacket);

                if (data.Length > MaxPacketSize)
                {
                    throw new InvalidDataException(
                        "Şifreli paket boyutu sınırı aşıldı.");
                }

                await SendFrameAsync(recipient, data);

                Console.WriteLine(
                    $"[YENİDEN ŞİFRELENDİ] {senderId} -> {kvp.Key}");

                Console.WriteLine(
                    "[GÜVENLİ YÖNLENDİRME] Veri başarıyla iletildi.");
            }
            catch (Exception ex)
            {
                Console.WriteLine(
                    $"[GÜVENLİ YÖNLENDİRME HATASI] " +
                    $"{kvp.Key}: {ex.Message}");
            }
        }
    }
}
