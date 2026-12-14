using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using ChatServer.Models;
using ChatServer.Services;
using CryptoKeyExchange.Algorithms;

internal static class ManualAesTests
{
    public static void Verify()
    {
        // FIPS 197 (2001), Ek C.1. ECB burada yalnızca tek blok karşılaştırmasıdır.
        byte[] key = Convert.FromHexString("000102030405060708090A0B0C0D0E0F");
        byte[] plain = Convert.FromHexString("00112233445566778899AABBCCDDEEFF");
        byte[] expected = Convert.FromHexString("69C4E0D86A7B0430D8CDB78070B4C55A");

        using var reference = Aes.Create();
        reference.Key = key;
        byte[] manual = ManualAes128.EncryptBlock(plain, key);

        if (!manual.SequenceEqual(expected) ||
            !reference.EncryptEcb(plain, PaddingMode.None).SequenceEqual(expected) ||
            !reference.DecryptEcb(manual, PaddingMode.None).SequenceEqual(plain))
        {
            throw new CryptographicException("AES-128 blok test vektörü eşleşmedi.");
        }

        var service = new AesEncryptionService();
        var payload = new RelayPayload { Type = "text", Mode = "secure", Content = "AES-128 CTR karşılaştırması." };
        string direction = AesEncryptionService.ClientToServer;
        SecureRelayPacket packet = service.Encrypt(payload, key, direction);
        byte[] nonce = Convert.FromBase64String(packet.Nonce!);
        byte[] ciphertext = Convert.FromBase64String(packet.Content!);
        byte[] input = JsonSerializer.SerializeToUtf8Bytes(payload);
        byte[] derived = HKDF.DeriveKey(HashAlgorithmName.SHA256, key, 48, null,
            Encoding.UTF8.GetBytes($"secure-relay/v1/{direction}"));
        reference.Key = derived[..16];

        byte[] counter = new byte[16];
        nonce.CopyTo(counter, 0);

        for (int offset = 0; offset < input.Length; offset += counter.Length)
        {
            BinaryPrimitives.WriteUInt32BigEndian(counter.AsSpan(12), (uint)(offset / counter.Length));
            byte[] keyStream = reference.EncryptEcb(counter, PaddingMode.None);

            int count = Math.Min(counter.Length, input.Length - offset);
            for (int index = 0; index < count; index++)
            {
                input[offset + index] ^= keyStream[index];
            }
        }

        if (!input.SequenceEqual(ciphertext) || service.Decrypt(packet, key, direction).Content != payload.Content)
        {
            throw new CryptographicException("Kütüphaneli CTR karşılaştırması veya manuel çözme başarısız.");
        }
    }
}
