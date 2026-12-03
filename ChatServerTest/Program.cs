
using System.Buffers.Binary;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using CryptoKeyExchange;

string[] methods = { "RSA", "DH", "ECC", "KYBER" };

int passed = 0;

foreach (string method in methods)
{
    try
    {
        await TestKeyExchangeAsync(method);

        Console.WriteLine($"[BAŞARILI] {method}");
        passed++;
    }
    catch (Exception ex)
    {
        Console.WriteLine($"[BAŞARISIZ] {method}: {ex.Message}");
    }
}

Console.WriteLine("\n--- Hatalı Kanıt Testi ---");

try
{
    await TestKeyExchangeAsync("RSA", true);

    Console.WriteLine("[BAŞARILI] Hatalı kanıt reddedildi.");
    passed++;
}
catch (Exception ex)
{
    Console.WriteLine($"[BAŞARISIZ] {ex.Message}");
}

Console.WriteLine("\n--- Güvenli Mesajlaşma Testleri ---");

passed += await RelayIntegrationTests.RunAsync();

Console.WriteLine($"\nTest sonucu: {passed}/8");

Environment.ExitCode = passed == 8 ? 0 : 1;
static async Task TestKeyExchangeAsync(
    string method,
    bool invalidProof = false)
{
    using var client = new TcpClient();

    using var timeout = new CancellationTokenSource(
        TimeSpan.FromSeconds(15));

    CancellationToken token = timeout.Token;

    await client.ConnectAsync("127.0.0.1", 6161, token);

    NetworkStream stream = client.GetStream();

    await SendPacketAsync(stream, new TestPacket
    {
        Type = "key-exchange-init",
        Mode = "secure",
        Method = method
    }, token);

    TestPacket publicPacket =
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

        await SendPacketAsync(stream, new TestPacket
        {
            Type = "key-exchange-response",
            Mode = "secure",
            Method = method,
            Content = Convert.ToBase64String(response),
            Proof = proof
        }, token);

        TestPacket ack;

        try
        {
            ack = await ReadPacketAsync(stream, token);
        }
        catch (EndOfStreamException) when (invalidProof)
        {
            return;
        }

        if (invalidProof)
        {
            throw new Exception(
                "Sunucu hatalı kanıtı reddetmedi.");
        }

        if (ack.Type != "key-exchange-ack" ||
            ack.Mode != "secure" ||
            ack.Method != method ||
            ack.Content != "OK")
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
    TestPacket packet,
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

static async Task<TestPacket> ReadPacketAsync(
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

    return JsonSerializer.Deserialize<TestPacket>(data)
           ?? throw new Exception("Paket okunamadı.");
}

public sealed class TestPacket
{
    public string Type { get; set; } = "";

    public string Mode { get; set; } = "secure";

    public string? Method { get; set; }

    public string? Content { get; set; }

    public string? Salt { get; set; }

    public string? Proof { get; set; }
}
