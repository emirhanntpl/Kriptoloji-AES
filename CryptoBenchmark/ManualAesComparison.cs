using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using CryptoKeyExchange.Algorithms;

namespace CryptoBenchmark;

/// <summary>
/// Sıfırdan yazılan ManualAes128 ile System.Security.Cryptography.Aes çıktılarının
/// padding, çalışma modu (ECB/CBC/CTR) ve IV açısından karşılaştırmasını çalıştırır.
/// </summary>
public static class ManualAesComparison
{
    public static void Run()
    {
        Console.WriteLine("=== 1. NIST FIPS 197 TEST VEKTÖRÜ DOĞRULAMASI ===");
        byte[] fipsKey = Convert.FromHexString("2B7E151628AED2A6ABF7158809CF4F3C");
        byte[] fipsPlain = Convert.FromHexString("3243F6A8885A308D313198A2E0370734");
        byte[] fipsExpected = Convert.FromHexString("3925841D02DC09FBDC118597196A0B32");
        byte[] fipsActual = ManualAes128.EncryptBlock(fipsPlain, fipsKey);

        bool fipsMatch = fipsActual.SequenceEqual(fipsExpected);
        Console.WriteLine($"Beklenen (FIPS 197) : {Convert.ToHexString(fipsExpected)}");
        Console.WriteLine($"ManualAes128 Çıktı  : {Convert.ToHexString(fipsActual)}");
        Console.WriteLine($"Eşleşti mi?         : {fipsMatch}\n");
        if (!fipsMatch)
            throw new CryptographicException("ManualAes128 FIPS 197 test vektörüyle eşleşmedi.");

        byte[] key = Encoding.UTF8.GetBytes("KriptolojiAnahtr");   // 16 bayt (AES-128)
        byte[] plain16 = Encoding.UTF8.GetBytes("GuvenliMesaj1234"); // Tam 16 bayt (1 blok)

        Console.WriteLine("=== 2. AYNI GİRDİ: MANUEL vs KÜTÜPHANE (ECB + Padding Yok) ===");
        byte[] manualEcb = ManualAes128.EncryptBlock(plain16, key);
        byte[] libEcbNone = EncryptWithLibrary(plain16, key, CipherMode.ECB, PaddingMode.None);
        bool ecbNoneMatch = manualEcb.SequenceEqual(libEcbNone);

        Console.WriteLine($"Girdi (16 bayt)           : {Convert.ToHexString(plain16)}");
        Console.WriteLine($"ManualAes128 (ECB/None)   : {Convert.ToHexString(manualEcb)} ({manualEcb.Length} B)");
        Console.WriteLine($"Aes.Create (ECB/None)     : {Convert.ToHexString(libEcbNone)} ({libEcbNone.Length} B)");
        Console.WriteLine($"Birebir aynı mı?          : {ecbNoneMatch}\n");
        if (!ecbNoneMatch)
            throw new CryptographicException("ManualAes128 ECB/None sonucu kütüphaneyle eşleşmedi.");

        Console.WriteLine("=== 3. PADDING FARKI (None vs PKCS7) ===");
        byte[] libEcbPkcs7 = EncryptWithLibrary(plain16, key, CipherMode.ECB, PaddingMode.PKCS7);
        byte[] shortPlain = Encoding.UTF8.GetBytes("Merhaba"); // 7 bayt
        byte[] shortLibPkcs7 = EncryptWithLibrary(shortPlain, key, CipherMode.ECB, PaddingMode.PKCS7);

        Console.WriteLine($"16 B Girdi -> ManualAes128 (Padding Yok) : {manualEcb.Length} B -> {Convert.ToHexString(manualEcb)}");
        Console.WriteLine($"16 B Girdi -> Aes.Create (ECB/PKCS7)     : {libEcbPkcs7.Length} B -> {Convert.ToHexString(libEcbPkcs7)}");
        Console.WriteLine($"İlk 16 bayt aynı mı?                     : {manualEcb.SequenceEqual(libEcbPkcs7[..16])}");
        Console.WriteLine($"7 B Girdi (\"Merhaba\") -> Aes.Create      : {shortLibPkcs7.Length} B -> {Convert.ToHexString(shortLibPkcs7)}");
        Console.WriteLine("Neden: PKCS#7, eksik baytları dolgu değeriyle tamamlar; girdi tam 16 B olsa bile sona 16 adet 0x10 baytlık tam bir blok daha ekler.\n");

        Console.WriteLine("=== 4. ÇALIŞMA MODU FARKI (TEKRARLI BLOKLAR: ECB vs CBC vs CTR) ===");
        byte[] repeated32 = Encoding.UTF8.GetBytes("BLOK_AYNI_123456BLOK_AYNI_123456");
        byte[] manualBlock1 = ManualAes128.EncryptBlock(repeated32[..16], key);
        byte[] manualBlock2 = ManualAes128.EncryptBlock(repeated32[16..], key);

        byte[] iv1 = RandomNumberGenerator.GetBytes(16);
        byte[] libCbcPkcs7 = EncryptWithLibrary(repeated32, key, CipherMode.CBC, PaddingMode.PKCS7, iv1);

        byte[] nonce12 = RandomNumberGenerator.GetBytes(12);
        byte[] manualCtr = EncryptManualCtr(repeated32, key, nonce12);

        Console.WriteLine($"Manuel ECB Blok 1 : {Convert.ToHexString(manualBlock1)}");
        Console.WriteLine($"Manuel ECB Blok 2 : {Convert.ToHexString(manualBlock2)} (Blok1 == Blok2: {manualBlock1.SequenceEqual(manualBlock2)})");
        Console.WriteLine($"Kütüphane CBC B1  : {Convert.ToHexString(libCbcPkcs7[..16])}");
        Console.WriteLine($"Kütüphane CBC B2  : {Convert.ToHexString(libCbcPkcs7[16..32])} (Blok1 == Blok2: {libCbcPkcs7[..16].SequenceEqual(libCbcPkcs7[16..32])}, Toplam: {libCbcPkcs7.Length} B)");
        Console.WriteLine($"Manuel CTR B1     : {Convert.ToHexString(manualCtr[..16])}");
        Console.WriteLine($"Manuel CTR B2     : {Convert.ToHexString(manualCtr[16..32])} (Blok1 == Blok2: {manualCtr[..16].SequenceEqual(manualCtr[16..32])}, Toplam: {manualCtr.Length} B)");
        Console.WriteLine("Neden: ECB her bloğu bağımsız şifrelediği için aynı blokları aynı çıkarır. CBC önceki şifreli blokla zincirler; CTR ise her blokta sayacı artırıp XOR'ladığı için aynı bloklar farklı çıkar ve padding gerekmez.\n");

        Console.WriteLine("=== 5. IV FARKI VE MANUEL CBC+PKCS7 EŞLEŞME DOĞRULAMASI ===");
        byte[] iv2 = RandomNumberGenerator.GetBytes(16);
        byte[] libRun1 = EncryptWithLibrary(plain16, key, CipherMode.CBC, PaddingMode.PKCS7, iv1);
        byte[] libRun2 = EncryptWithLibrary(plain16, key, CipherMode.CBC, PaddingMode.PKCS7, iv2);
        byte[] manualCbcPkcs7 = EncryptManualCbcPkcs7(plain16, key, iv1);
        bool cbcMatch = manualCbcPkcs7.SequenceEqual(libRun1);

        Console.WriteLine($"IV-1 ({Convert.ToHexString(iv1)}) -> {Convert.ToHexString(libRun1)}");
        Console.WriteLine($"IV-2 ({Convert.ToHexString(iv2)}) -> {Convert.ToHexString(libRun2)}");
        Console.WriteLine($"Farklı IV çıktıları aynı mı?       : {libRun1.SequenceEqual(libRun2)}");
        Console.WriteLine($"Manuel CBC+PKCS7 (IV-1 ile)        : {Convert.ToHexString(manualCbcPkcs7)}");
        Console.WriteLine($"Manuel CBC+PKCS7 == Kütüphane CBC? : {cbcMatch}");
        if (!cbcMatch)
            throw new CryptographicException("Manuel CBC+PKCS7 sonucu kütüphaneyle eşleşmedi.");
    }

    private static byte[] EncryptWithLibrary(
        byte[] data, byte[] key, CipherMode mode, PaddingMode padding, byte[]? iv = null)
    {
        using var aes = Aes.Create();
        aes.Key = key;
        aes.Mode = mode;
        aes.Padding = padding;
        if (iv != null) aes.IV = iv;

        using var encryptor = aes.CreateEncryptor();
        return encryptor.TransformFinalBlock(data, 0, data.Length);
    }

    private static byte[] EncryptManualCbcPkcs7(byte[] data, byte[] key, byte[] iv)
    {
        int padLen = 16 - (data.Length % 16);
        byte[] padded = new byte[data.Length + padLen];
        Array.Copy(data, padded, data.Length);
        Array.Fill(padded, (byte)padLen, data.Length, padLen);

        byte[] result = new byte[padded.Length];
        byte[] prevBlock = (byte[])iv.Clone();

        for (int offset = 0; offset < padded.Length; offset += 16)
        {
            byte[] xored = new byte[16];
            for (int i = 0; i < 16; i++)
                xored[i] = (byte)(padded[offset + i] ^ prevBlock[i]);

            byte[] cipherBlock = ManualAes128.EncryptBlock(xored, key);
            Array.Copy(cipherBlock, 0, result, offset, 16);
            prevBlock = cipherBlock;
        }

        return result;
    }

    private static byte[] EncryptManualCtr(byte[] data, byte[] key, byte[] nonce12)
    {
        byte[] output = new byte[data.Length];
        byte[] counterBlock = new byte[16];
        nonce12.CopyTo(counterBlock, 0);

        uint counter = 0;
        for (int offset = 0; offset < data.Length; offset += 16)
        {
            BinaryPrimitives.WriteUInt32BigEndian(counterBlock.AsSpan(12, 4), counter++);
            byte[] keyStream = ManualAes128.EncryptBlock(counterBlock, key);
            int count = Math.Min(16, data.Length - offset);
            for (int i = 0; i < count; i++)
                output[offset + i] = (byte)(data[offset + i] ^ keyStream[i]);
        }

        return output;
    }
}
