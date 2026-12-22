using System.Buffers.Binary;
using System.Security.Cryptography;

namespace CryptoKeyExchange.Algorithms;

public enum AesComparisonMode { Ecb, Cbc, Ctr }

public sealed record AesComparisonResult(byte[] Manual, byte[] Library)
{
    public bool Matches => CryptographicOperations.FixedTimeEquals(Manual, Library);
}

/// <summary>Manuel AES-128 ile .NET AES çıktılarının eğitim amaçlı karşılaştırması.</summary>
public static class AesComparison
{
    public const string DemoKey = "KriptolojiAnahtr";
    public const string DemoText = "GuvenliMesaj1234";
    public const string RepeatedText = "BLOK_AYNI_123456BLOK_AYNI_123456";
    public const string FipsKeyHex = "2B7E151628AED2A6ABF7158809CF4F3C";
    public const string FipsPlainHex = "3243F6A8885A308D313198A2E0370734";
    public const string FipsExpectedHex = "3925841D02DC09FBDC118597196A0B32";

    public static AesComparisonResult Compare(byte[] plaintext, byte[] key,
        AesComparisonMode mode, PaddingMode padding, byte[]? vector = null)
    {
        ArgumentNullException.ThrowIfNull(plaintext);
        ArgumentNullException.ThrowIfNull(key);
        if (key.Length != 16)
            throw new ArgumentException("AES-128 anahtarı 16 bayt olmalıdır.", nameof(key));
        if (padding is not (PaddingMode.None or PaddingMode.PKCS7))
            throw new ArgumentException("Yalnızca None ve PKCS#7 desteklenir.", nameof(padding));

        using var aes = Aes.Create();
        aes.Key = key;
        if (mode == AesComparisonMode.Ctr)
        {
            if (padding != PaddingMode.None)
                throw new ArgumentException("CTR modunda dolgu kullanılmaz.", nameof(padding));
            if (vector?.Length != 12)
                throw new ArgumentException("CTR için 12 baytlık nonce gerekir.", nameof(vector));

            // Her iki tarafta aynı sayaç düzeni, farklı AES blok şifreleyicileri.
            return new(TransformCtr(plaintext, vector, block => ManualAes128.EncryptBlock(block, key)),
                TransformCtr(plaintext, vector, block => aes.EncryptEcb(block, PaddingMode.None)));
        }

        if (mode is not (AesComparisonMode.Ecb or AesComparisonMode.Cbc))
            throw new ArgumentOutOfRangeException(nameof(mode), "Desteklenmeyen AES modu.");
        if (mode == AesComparisonMode.Ecb && vector is not null)
            throw new ArgumentException("ECB modunda IV kullanılmaz.", nameof(vector));
        if (mode == AesComparisonMode.Cbc && vector?.Length != 16)
            throw new ArgumentException("CBC için 16 baytlık IV gerekir.", nameof(vector));
        if (padding == PaddingMode.None && plaintext.Length % 16 != 0)
            throw new ArgumentException("Dolgu yokken girdi uzunluğu 16 baytın katı olmalıdır.", nameof(plaintext));

        byte[] manual = EncryptManualBlocks(plaintext, key, padding, vector);
        byte[] library = mode == AesComparisonMode.Ecb
            ? aes.EncryptEcb(plaintext, padding)
            : aes.EncryptCbc(plaintext, vector!, padding);
        return new(manual, library);
    }

    private static byte[] EncryptManualBlocks(byte[] data, byte[] key, PaddingMode padding, byte[]? iv)
    {
        int pad = padding == PaddingMode.PKCS7 ? 16 - data.Length % 16 : 0;
        byte[] result = new byte[data.Length + pad];
        data.CopyTo(result, 0);
        result.AsSpan(data.Length).Fill((byte)pad);

        byte[]? previous = iv;
        for (int offset = 0; offset < result.Length; offset += 16)
        {
            byte[] block = result[offset..(offset + 16)];
            if (previous != null)
                for (int i = 0; i < 16; i++)
                    block[i] ^= previous[i];

            byte[] encrypted = ManualAes128.EncryptBlock(block, key);
            encrypted.CopyTo(result, offset);
            if (iv != null) previous = encrypted;
        }
        return result;
    }

    private static byte[] TransformCtr(byte[] data, byte[] nonce, Func<byte[], byte[]> encryptBlock)
    {
        byte[] output = new byte[data.Length];
        byte[] counterBlock = new byte[16];
        nonce.CopyTo(counterBlock, 0);
        uint counter = 0;
        for (int offset = 0; offset < data.Length; offset += 16)
        {
            BinaryPrimitives.WriteUInt32BigEndian(counterBlock.AsSpan(12), counter++);
            byte[] stream = encryptBlock(counterBlock);
            int count = Math.Min(16, data.Length - offset);
            for (int i = 0; i < count; i++)
                output[offset + i] = (byte)(data[offset + i] ^ stream[i]);
            CryptographicOperations.ZeroMemory(stream);
        }
        return output;
    }
}
