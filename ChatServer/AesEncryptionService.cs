
using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using ChatServer.Models;
using CryptoKeyExchange.Algorithms;

namespace ChatServer.Services;

public sealed class AesEncryptionService
{
    private const int KeySize = 16;
    private const int BlockSize = 16;
    private const int NonceSize = 12;
    private const int TagSize = 32;

    public const string ClientToServer = "client-to-server";
    public const string ServerToClient = "server-to-client";

    // Veriyi şifreler ve doğrulama etiketi oluşturur.
    public SecureRelayPacket Encrypt(
        RelayPayload payload,
        byte[] sessionKey,
        string direction)
    {
        byte[] derivedKeys = DeriveKeys(sessionKey, direction);

        byte[] aesKey = derivedKeys[..KeySize];
        byte[] macKey = derivedKeys[KeySize..];

        byte[] plainData = Array.Empty<byte>();

        try
        {
            plainData = JsonSerializer.SerializeToUtf8Bytes(payload);

            byte[] nonce =
                RandomNumberGenerator.GetBytes(NonceSize);

            byte[] encryptedData =
                TransformCtr(plainData, aesKey, nonce);

            byte[] tag =
                ComputeTag(encryptedData, nonce, macKey);

            return new SecureRelayPacket
            {
                Type = "secure-data",
                Mode = "secure",
                Content = Convert.ToBase64String(encryptedData),
                Nonce = Convert.ToBase64String(nonce),
                Tag = Convert.ToBase64String(tag)
            };
        }
        finally
        {
            CryptographicOperations.ZeroMemory(derivedKeys);
            CryptographicOperations.ZeroMemory(aesKey);
            CryptographicOperations.ZeroMemory(macKey);
            CryptographicOperations.ZeroMemory(plainData);
        }
    }

    // Gelen paketi doğrular ve şifresini çözer.
    public RelayPayload Decrypt(
        SecureRelayPacket packet,
        byte[] sessionKey,
        string direction)
    {
        if (packet.Type != "secure-data" ||
            packet.Mode != "secure")
        {
            throw new InvalidDataException(
                "Geçersiz güvenli paket.");
        }

        if (string.IsNullOrWhiteSpace(packet.Content) ||
            string.IsNullOrWhiteSpace(packet.Nonce) ||
            string.IsNullOrWhiteSpace(packet.Tag))
        {
            throw new InvalidDataException(
                "Şifreli paket eksik bilgi içeriyor.");
        }

        byte[] encryptedData =
            Convert.FromBase64String(packet.Content);

        byte[] nonce =
            Convert.FromBase64String(packet.Nonce);

        byte[] receivedTag =
            Convert.FromBase64String(packet.Tag);

        if (nonce.Length != NonceSize)
        {
            throw new CryptographicException(
                "Nonce 12 bayt olmalıdır.");
        }

        if (receivedTag.Length != TagSize)
        {
            throw new CryptographicException(
                "Doğrulama etiketi 32 bayt olmalıdır.");
        }

        byte[] derivedKeys = DeriveKeys(sessionKey, direction);

        byte[] aesKey = derivedKeys[..KeySize];
        byte[] macKey = derivedKeys[KeySize..];

        byte[] plainData = Array.Empty<byte>();

        try
        {
            byte[] expectedTag =
                ComputeTag(encryptedData, nonce, macKey);

            bool isValid =
                CryptographicOperations.FixedTimeEquals(
                    expectedTag, receivedTag);

            if (!isValid)
            {
                throw new CryptographicException(
                    "Mesaj bütünlüğü doğrulanamadı.");
            }

            // Yalnızca doğrulanan verinin şifresi çözülür.
            plainData =
                TransformCtr(encryptedData, aesKey, nonce);

            return JsonSerializer.Deserialize<RelayPayload>(plainData)
                   ?? throw new InvalidDataException(
                       "Mesaj içeriği okunamadı.");
        }
        finally
        {
            CryptographicOperations.ZeroMemory(derivedKeys);
            CryptographicOperations.ZeroMemory(aesKey);
            CryptographicOperations.ZeroMemory(macKey);
            CryptographicOperations.ZeroMemory(plainData);
        }
    }

    // AES-128 CTR modunda şifreleme ve şifre çözme işlemi.
    private static byte[] TransformCtr(
        byte[] input,
        byte[] aesKey,
        byte[] nonce)
    {
        byte[] output = new byte[input.Length];

        byte[] counterBlock = new byte[BlockSize];

        nonce.CopyTo(counterBlock, 0);

        uint counter = 0;

        int offset = 0;

        while (offset < input.Length)
        {
            BinaryPrimitives.WriteUInt32BigEndian(
                counterBlock.AsSpan(NonceSize, 4),
                counter);

            // Arkadaşımızın manuel AES algoritması.
            byte[] keyStream =
                ManualAes128.EncryptBlock(counterBlock, aesKey);

            int count = Math.Min(
                BlockSize, input.Length - offset);

            for (int i = 0; i < count; i++)
            {
                output[offset + i] =
                    (byte)(input[offset + i] ^ keyStream[i]);
            }

            CryptographicOperations.ZeroMemory(keyStream);

            offset += count;

            counter++;
        }

        return output;
    }

    // HMAC-SHA256 doğrulama etiketi oluşturur.
    private static byte[] ComputeTag(
        byte[] encryptedData,
        byte[] nonce,
        byte[] macKey)
    {
        using var hmac = IncrementalHash.CreateHMAC(
            HashAlgorithmName.SHA256, macKey);

        hmac.AppendData("secure-data/v1"u8);
        hmac.AppendData(nonce);
        hmac.AppendData(encryptedData);

        return hmac.GetHashAndReset();
    }

    // AES ve HMAC için birbirinden ayrı anahtarlar türetir.
    private static byte[] DeriveKeys(
        byte[] sessionKey,
        string direction)
    {
        ArgumentNullException.ThrowIfNull(sessionKey);

        if (sessionKey.Length != KeySize)
        {
            throw new ArgumentException(
                "Oturum anahtarı 16 bayt olmalıdır.");
        }

        if (direction != ClientToServer &&
            direction != ServerToClient)
        {
            throw new ArgumentException(
                "Geçersiz haberleşme yönü.");
        }

        byte[] info = Encoding.UTF8.GetBytes(
            $"secure-relay/v1/{direction}");

        return HKDF.DeriveKey(
            HashAlgorithmName.SHA256,
            sessionKey,
            KeySize + TagSize,
            null,
            info);
    }
}
