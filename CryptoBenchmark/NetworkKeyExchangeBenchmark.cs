using System.Buffers.Binary;
using System.Diagnostics;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text.Json;
using ChatServer.Models;
using ChatServer.Services;
using CryptoKeyExchange;

namespace CryptoBenchmark;

public sealed class NetworkBenchmarkResult
{
    public string AlgorithmName { get; init; } = "";
    public int Iteration { get; init; }
    public double TcpConnectTimeMs { get; init; }
    public double HandshakeTimeMs { get; init; }
    public int InitMessageBytes { get; init; }
    public int PublicMessageBytes { get; init; }
    public int ResponseMessageBytes { get; init; }
    public int AckMessageBytes { get; init; }
    public long BytesSent => (long)InitMessageBytes + ResponseMessageBytes;
    public long BytesReceived => (long)PublicMessageBytes + AckMessageBytes;
    public long TotalHandshakeBytes => BytesSent + BytesReceived;
}

public sealed class NetworkKeyExchangeBenchmark
{
    private readonly KeyConfirmationService confirmation = new();

    public async Task<List<NetworkBenchmarkResult>> RunAsync(string host, int port)
    {
        var results = new List<NetworkBenchmarkResult>();
        var algorithms = new (string Method, string Name)[]
        {
            ("RSA", "RSA-2048"), ("DH", "DH-2048"),
            ("ECC", "ECDH P-256"), ("KYBER", "ML-KEM-768")
        };

        foreach (var algorithm in algorithms)
        {
            // Sunucu tarafını da ısıtmak için ayrı bir bağlantı açılır.
            _ = await RunHandshakeAsync(host, port, algorithm.Method, algorithm.Name, 0);
            for (int iteration = 1; iteration <= KeyExchangeBenchmark.IterationCount; iteration++)
            {
                results.Add(await RunHandshakeAsync(host, port, algorithm.Method, algorithm.Name, iteration));
            }
        }

        return results;
    }

    private async Task<NetworkBenchmarkResult> RunHandshakeAsync(
        string host, int port, string method, string name, int iteration)
    {
        using var client = new TcpClient();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        CancellationToken token = timeout.Token;

        var timer = Stopwatch.StartNew();
        await client.ConnectAsync(host, port, token);
        timer.Stop();
        double connectMs = timer.Elapsed.TotalMilliseconds;
        NetworkStream stream = client.GetStream();
        byte[]? aesKey = null;

        try
        {
            timer.Restart();
            int initBytes = await SendPacketAsync(stream, new KeyExchangePacket
            {
                Type = "key-exchange-init", Method = method
            }, token);

            var (publicPacket, publicBytes) = await ReadPacketAsync(stream, token);
            if (publicPacket.Type != "key-exchange-public" ||
                publicPacket.Mode != "secure" || publicPacket.Method != method ||
                string.IsNullOrWhiteSpace(publicPacket.Content) ||
                string.IsNullOrWhiteSpace(publicPacket.Salt))
            {
                throw new InvalidDataException("Açık anahtar paketi geçersiz.");
            }

            byte[] salt = Convert.FromBase64String(publicPacket.Salt);
            if (salt.Length != 32)
            {
                throw new InvalidDataException("Salt 32 bayt olmalıdır.");
            }

            byte[] response;
            switch (method)
            {
                case "RSA":
                    using (RSA rsa = RSA.Create())
                    {
                        rsa.ImportFromPem(publicPacket.Content);
                        aesKey = RandomNumberGenerator.GetBytes(16);
                        response = new RsaKeyExchange().EncryptKey(aesKey, rsa);
                    }
                    break;
                case "DH":
                    var dh = new DhKeyExchange();
                    response = dh.ExportPublicKey();
                    aesKey = dh.DeriveKey(Convert.FromBase64String(publicPacket.Content), salt);
                    break;
                case "ECC":
                    using (var ecdh = new EcdhKeyExchange())
                    {
                        response = ecdh.ExportPublicKey();
                        byte[] secret = ecdh.DeriveSharedSecret(Convert.FromBase64String(publicPacket.Content));
                        try
                        {
                            aesKey = new KeyDerivationService().DeriveKey(secret, salt);
                        }
                        finally
                        {
                            CryptographicOperations.ZeroMemory(secret);
                        }
                    }
                    break;
                case "KYBER":
                    var encapsulated = KyberKeyExchange.Encapsulate(Convert.FromBase64String(publicPacket.Content));
                    response = encapsulated.Ciphertext;
                    try
                    {
                        aesKey = new KeyDerivationService().DeriveKey(encapsulated.SharedSecret, salt);
                    }
                    finally
                    {
                        CryptographicOperations.ZeroMemory(encapsulated.SharedSecret);
                    }
                    break;
                default:
                    throw new NotSupportedException(method);
            }

            int responseBytes = await SendPacketAsync(stream, new KeyExchangePacket
            {
                Type = "key-exchange-response",
                Method = method,
                Content = Convert.ToBase64String(response),
                Proof = confirmation.CreateProof(aesKey, salt, method, "client")
            }, token);

            var (ack, ackBytes) = await ReadPacketAsync(stream, token);
            if (ack.Type != "key-exchange-ack" || ack.Mode != "secure" ||
                ack.Method != method || ack.Content != "OK" ||
                string.IsNullOrWhiteSpace(ack.Proof) ||
                !confirmation.VerifyProof(aesKey, salt, method, "server", ack.Proof))
            {
                throw new CryptographicException("Sunucu ACK kanıtı doğrulanamadı.");
            }
            timer.Stop();

            return new NetworkBenchmarkResult
            {
                AlgorithmName = name,
                Iteration = iteration,
                TcpConnectTimeMs = connectMs,
                HandshakeTimeMs = timer.Elapsed.TotalMilliseconds,
                InitMessageBytes = initBytes,
                PublicMessageBytes = publicBytes,
                ResponseMessageBytes = responseBytes,
                AckMessageBytes = ackBytes
            };
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException($"{name}, tur {iteration}: handshake başarısız ({host}:{port}).", ex);
        }
        finally
        {
            if (aesKey != null)
            {
                CryptographicOperations.ZeroMemory(aesKey);
            }
        }
    }

    private static async Task<int> SendPacketAsync(NetworkStream stream,
        KeyExchangePacket packet, CancellationToken token)
    {
        byte[] data = JsonSerializer.SerializeToUtf8Bytes(packet);
        byte[] prefix = new byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(prefix, data.Length);
        // Mevcut istemci gibi iki WriteAsync; NoDelay varsayılan değeri korunur.
        await stream.WriteAsync(prefix, token);
        await stream.WriteAsync(data, token);
        return prefix.Length + data.Length;
    }

    private static async Task<(KeyExchangePacket Packet, int Bytes)> ReadPacketAsync(
        NetworkStream stream, CancellationToken token)
    {
        byte[] prefix = new byte[4];
        await stream.ReadExactlyAsync(prefix, token);
        int length = BinaryPrimitives.ReadInt32LittleEndian(prefix);
        if (length <= 0 || length > 64 * 1024)
        {
            throw new InvalidDataException("Geçersiz handshake mesajı boyutu.");
        }

        byte[] data = new byte[length];
        await stream.ReadExactlyAsync(data, token);
        var packet = JsonSerializer.Deserialize<KeyExchangePacket>(data)
            ?? throw new InvalidDataException("Handshake mesajı okunamadı.");
        return (packet, prefix.Length + length);
    }
}
