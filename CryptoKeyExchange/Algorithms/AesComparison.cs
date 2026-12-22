using System.Security.Cryptography;

namespace CryptoKeyExchange.Algorithms;

public enum AesComparisonMode { Ecb, Cbc }

public sealed record AesComparisonResult(byte[] Manual, byte[] Library)
{
    public bool Matches => CryptographicOperations.FixedTimeEquals(Manual, Library);
}

/// <summary>Manuel AES-128 ile .NET AES çıktılarının eğitim amaçlı karşılaştırması.</summary>
public static class AesComparison
{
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
}
