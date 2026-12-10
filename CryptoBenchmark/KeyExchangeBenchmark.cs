using System.Diagnostics;
using System.Security.Cryptography;
using CryptoKeyExchange;

namespace CryptoBenchmark;

public sealed class KeyExchangeBenchmark
{
    public const int IterationCount = 10;

    public List<BenchmarkResult> Run()
    {
        var results = new List<BenchmarkResult>();
        Func<int, BenchmarkResult>[] benchmarks =
        {
            BenchmarkRsa, BenchmarkDh, BenchmarkEcdh, BenchmarkKyber
        };

        foreach (var benchmark in benchmarks)
        {
            _ = benchmark(0); // Isınma turu kaydedilmez.
            for (int iteration = 1; iteration <= IterationCount; iteration++)
            {
                results.Add(benchmark(iteration));
            }
        }

        return results;
    }

    public BenchmarkResult BenchmarkRsa(int iteration)
    {
        var service = new RsaKeyExchange();
        var timer = Stopwatch.StartNew();
        using RSA receiver = service.GenerateKeys();
        // İlk dışa aktarım, sağlayıcının ertelenmiş anahtar üretimini de tamamlar.
        string publicKey = service.ExportPublicKey(receiver);
        timer.Stop();
        double generationMs = timer.Elapsed.TotalMilliseconds;

        // PEM taşıma kodlamasından bağımsız DER SPKI boyutu.
        int publicKeySize = receiver.ExportSubjectPublicKeyInfo().Length;
        byte[]? originalKey = null;
        byte[]? receivedKey = null;
        try
        {
            timer.Restart();
            using RSA sender = RSA.Create();
            sender.ImportFromPem(publicKey);
            originalKey = RandomNumberGenerator.GetBytes(16);
            byte[] ciphertext = service.EncryptKey(originalKey, sender);
            receivedKey = service.DecryptKey(ciphertext, receiver);
            timer.Stop();

            VerifyKeys(originalKey, receivedKey);
            return CreateResult("RSA-2048", iteration, generationMs,
                timer.Elapsed.TotalMilliseconds, publicKeySize, ciphertext.Length, 0);
        }
        finally
        {
            Clear(originalKey);
            Clear(receivedKey);
        }
    }

    public BenchmarkResult BenchmarkDh(int iteration)
    {
        var timer = Stopwatch.StartNew();
        var server = new DhKeyExchange();
        var client = new DhKeyExchange();
        byte[] serverPublic = server.ExportPublicKey();
        byte[] clientPublic = client.ExportPublicKey();
        timer.Stop();
        double generationMs = timer.Elapsed.TotalMilliseconds;

        byte[]? serverKey = null;
        byte[]? clientKey = null;
        try
        {
            timer.Restart();
            byte[] salt = RandomNumberGenerator.GetBytes(DhKeyExchange.SaltSize);
            serverKey = server.DeriveKey(clientPublic, salt);
            clientKey = client.DeriveKey(serverPublic, salt);
            timer.Stop();

            VerifyKeys(serverKey, clientKey);
            return CreateResult("DH-2048", iteration, generationMs,
                timer.Elapsed.TotalMilliseconds, serverPublic.Length, clientPublic.Length, salt.Length);
        }
        finally
        {
            Clear(serverKey);
            Clear(clientKey);
        }
    }

    public BenchmarkResult BenchmarkEcdh(int iteration)
    {
        var timer = Stopwatch.StartNew();
        using var server = new EcdhKeyExchange();
        using var client = new EcdhKeyExchange();
        byte[] serverPublic = server.ExportPublicKey();
        byte[] clientPublic = client.ExportPublicKey();
        timer.Stop();
        double generationMs = timer.Elapsed.TotalMilliseconds;

        byte[]? serverKey = null;
        byte[]? clientKey = null;
        try
        {
            timer.Restart();
            byte[] salt = RandomNumberGenerator.GetBytes(32);
            serverKey = DeriveEcdhKey(server, clientPublic, salt);
            clientKey = DeriveEcdhKey(client, serverPublic, salt);
            timer.Stop();

            VerifyKeys(serverKey, clientKey);
            return CreateResult("ECDH P-256", iteration, generationMs,
                timer.Elapsed.TotalMilliseconds, serverPublic.Length, clientPublic.Length, salt.Length);
        }
        finally
        {
            Clear(serverKey);
            Clear(clientKey);
        }
    }

    public BenchmarkResult BenchmarkKyber(int iteration)
    {
        var timer = Stopwatch.StartNew();
        var receiver = KyberKeyExchange.KeyGen();
        byte[] publicKey = receiver.ExportPublicKey();
        timer.Stop();
        double generationMs = timer.Elapsed.TotalMilliseconds;

        byte[]? senderSecret = null;
        byte[]? receiverSecret = null;
        byte[]? senderKey = null;
        byte[]? receiverKey = null;
        try
        {
            timer.Restart();
            byte[] salt = RandomNumberGenerator.GetBytes(32);
            var encapsulated = KyberKeyExchange.Encapsulate(publicKey);
            senderSecret = encapsulated.SharedSecret;
            receiverSecret = receiver.Decapsulate(encapsulated.Ciphertext);
            var kdf = new KeyDerivationService();
            senderKey = kdf.DeriveKey(senderSecret, salt);
            receiverKey = kdf.DeriveKey(receiverSecret, salt);
            timer.Stop();

            VerifyKeys(senderKey, receiverKey);
            return CreateResult("ML-KEM-768", iteration, generationMs,
                timer.Elapsed.TotalMilliseconds, publicKey.Length, encapsulated.Ciphertext.Length, salt.Length);
        }
        finally
        {
            Clear(senderSecret);
            Clear(receiverSecret);
            Clear(senderKey);
            Clear(receiverKey);
        }
    }

    private static byte[] DeriveEcdhKey(EcdhKeyExchange key, byte[] peerPublic, byte[] salt)
    {
        byte[] secret = key.DeriveSharedSecret(peerPublic);
        try
        {
            return new KeyDerivationService().DeriveKey(secret, salt);
        }
        finally
        {
            Clear(secret);
        }
    }

    private static void VerifyKeys(byte[] first, byte[] second)
    {
        if (first.Length != 16 || second.Length != 16 ||
            !CryptographicOperations.FixedTimeEquals(first, second))
        {
            throw new CryptographicException("AES-128 oturum anahtarları eşleşmedi.");
        }
    }

    private static void Clear(byte[]? value)
    {
        if (value != null)
        {
            CryptographicOperations.ZeroMemory(value);
        }
    }

    private static BenchmarkResult CreateResult(string algorithm, int iteration,
        double generationMs, double exchangeMs, int publicKeyBytes, int responseBytes, int saltBytes)
    {
        return new BenchmarkResult
        {
            AlgorithmName = algorithm,
            Iteration = iteration,
            KeyGenerationTimeMs = generationMs,
            KeyExchangeTimeMs = exchangeMs,
            PublicKeySizeBytes = publicKeyBytes,
            ResponsePayloadSizeBytes = responseBytes,
            SaltSizeBytes = saltBytes
        };
    }
}
