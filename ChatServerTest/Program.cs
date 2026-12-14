
using System.Buffers.Binary;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using CryptoKeyExchange;
using ChatServer.Models;

string[] methods = { "RSA", "DH", "ECC", "KYBER" };

var relay = new RelayIntegrationTests(ConnectSecureAsync);
if (args is ["--capture-unsecure"])
{
    await RelayIntegrationTests.TestUnsecureAsync();
    return 0;
}

if (args is ["--capture-secure"])
{
    await relay.TestChunkedAsync("RSA");
    return 0;
}

var tests = new List<(string Name, Func<Task> Run)>();
foreach (string method in methods)
{
    tests.Add(($"{method} anahtar değişimi ve ACK", () => TestKeyExchangeAsync(method)));
}

tests.Add(("Hatalı kanıt reddi", () => TestKeyExchangeAsync("RSA", true)));
tests.AddRange(relay.GetTests(methods));
tests.Add(("NIST AES-128 ve .NET karşılaştırması", () =>
{
    ManualAesTests.Verify();
    return Task.CompletedTask;
}));

int passed = 0;
foreach (var (name, run) in tests)
{
    try
    {
        await run();
        Console.WriteLine($"[BAŞARILI] {name}");
        passed++;
    }
    catch (Exception ex)
    {
        Console.WriteLine($"[BAŞARISIZ] {name}: {ex.Message}");
    }
}

Console.WriteLine($"Test sonucu: {passed}/{tests.Count}");
return passed == tests.Count ? 0 : 1;

static async Task TestKeyExchangeAsync(string method, bool invalidProof = false)
{
    using var client = new TcpClient();
    byte[] key = await ConnectSecureAsync(client, method, false, default, invalidProof);
    CryptographicOperations.ZeroMemory(key);
}

static async Task<byte[]> ConnectSecureAsync(
    TcpClient client, string method, bool supportsChunks, CancellationToken cancellationToken,
    bool invalidProof = false)
{
    using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
    timeout.CancelAfter(TimeSpan.FromSeconds(15));

    CancellationToken token = timeout.Token;

    await client.ConnectAsync("127.0.0.1", 6161, token);

    NetworkStream stream = client.GetStream();

    await SendPacketAsync(stream, new KeyExchangePacket
    {
        Type = "key-exchange-init",
        Mode = "secure",
        Method = method,
        SupportsPdfChunks = supportsChunks
    }, token);

    KeyExchangePacket publicPacket =
        await ReadPacketAsync(stream, token);

    if (publicPacket.Type != "key-exchange-public" ||
        publicPacket.Method != method ||
        publicPacket.Mode != "secure")
    {
        throw new InvalidDataException(
            "Açık anahtar paketi geçersiz.");
    }

    byte[] salt = Convert.FromBase64String(
        publicPacket.Salt!);

    if (salt.Length != 32)
    {
        throw new InvalidDataException(
            "Salt uzunluğu geçersiz.");
    }

    byte[] aesKey;
    byte[] response;

    switch (method)
    {
        case "RSA":
        {
            using RSA rsa = RSA.Create();

            rsa.ImportFromPem(publicPacket.Content!);

            aesKey = RandomNumberGenerator.GetBytes(16);

            response = new RsaKeyExchange()
                .EncryptKey(aesKey, rsa);

            break;
        }

        case "DH":
        {
            var dh = new DhKeyExchange();

            byte[] serverPublicKey =
                Convert.FromBase64String(publicPacket.Content!);

            response = dh.ExportPublicKey();

            aesKey = dh.DeriveKey(serverPublicKey, salt);

            break;
        }

        case "ECC":
        {
            using var ecdh = new EcdhKeyExchange();

            byte[] serverPublicKey =
                Convert.FromBase64String(publicPacket.Content!);

            response = ecdh.ExportPublicKey();

            byte[] sharedSecret =
                ecdh.DeriveSharedSecret(serverPublicKey);

            try
            {
                aesKey = new KeyDerivationService()
                    .DeriveKey(sharedSecret, salt);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(sharedSecret);
            }

            break;
        }

        case "KYBER":
        {
            byte[] serverPublicKey =
                Convert.FromBase64String(publicPacket.Content!);

            var result =
                KyberKeyExchange.Encapsulate(serverPublicKey);

            response = result.Ciphertext;

            try
            {
                aesKey = new KeyDerivationService()
                    .DeriveKey(result.SharedSecret, salt);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(
                    result.SharedSecret);
            }

            break;
        }

        default:
            throw new NotSupportedException(method);
    }

    try
    {
        string proof = CreateProof(
            aesKey, salt, method, "client");

        if (invalidProof)
        {
            byte[] proofBytes =
                Convert.FromBase64String(proof);

            proofBytes[0] ^= 0xFF;

            proof = Convert.ToBase64String(proofBytes);
        }

        await SendPacketAsync(stream, new KeyExchangePacket
        {
            Type = "key-exchange-response",
            Mode = "secure",
            Method = method,
            Content = Convert.ToBase64String(response),
            Proof = proof
        }, token);

        KeyExchangePacket ack;

        try
        {
            ack = await ReadPacketAsync(stream, token);
        }
        catch (EndOfStreamException) when (invalidProof)
        {
            return [];
        }

        if (invalidProof)
        {
            throw new Exception(
                "Sunucu hatalı kanıtı reddetmedi.");
        }

        if (ack.Type != "key-exchange-ack" ||
            ack.Mode != "secure" ||
            ack.Method != method ||
            ack.Content != "OK" ||
            ack.SupportsPdfChunks != supportsChunks)
        {
            throw new Exception("ACK paketi geçersiz.");
        }

        byte[] expectedProof = Convert.FromBase64String(
            CreateProof(aesKey, salt, method, "server"));

        byte[] receivedProof =
            Convert.FromBase64String(ack.Proof!);

        if (!CryptographicOperations.FixedTimeEquals(
                expectedProof, receivedProof))
        {
            throw new Exception(
                "Sunucu anahtar doğrulaması başarısız.");
        }
        byte[] confirmedKey = aesKey;
        aesKey = [];
        return confirmedKey;
    }
    finally
    {
        CryptographicOperations.ZeroMemory(aesKey);
    }
}

static string CreateProof(
    byte[] aesKey,
    byte[] salt,
    string method,
    string role)
{
    using var hmac = new HMACSHA256(aesKey);

    string message =
        $"key-confirmation/v1:{method}:{role}:{Convert.ToBase64String(salt)}";

    byte[] data = Encoding.UTF8.GetBytes(message);

    return Convert.ToBase64String(
        hmac.ComputeHash(data));
}

static async Task SendPacketAsync(
    NetworkStream stream,
    KeyExchangePacket packet,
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

static async Task<KeyExchangePacket> ReadPacketAsync(
    NetworkStream stream,
    CancellationToken token)
{
    byte[] lengthBuffer = new byte[4];

    await stream.ReadExactlyAsync(lengthBuffer, token);

    int length =
        BinaryPrimitives.ReadInt32LittleEndian(lengthBuffer);

    if (length <= 0 || length > 64 * 1024)
    {
        throw new InvalidDataException(
            "Geçersiz paket boyutu.");
    }

    byte[] data = new byte[length];

    await stream.ReadExactlyAsync(data, token);

    return JsonSerializer.Deserialize<KeyExchangePacket>(data)
           ?? throw new Exception("Paket okunamadı.");
}
