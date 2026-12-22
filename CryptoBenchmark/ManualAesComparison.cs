using System.Security.Cryptography;
using System.Text;
using CryptoKeyExchange.Algorithms;

namespace CryptoBenchmark;

/// <summary>Manuel AES-128 ile .NET AES karşılaştırmasını konsolda gösterir.</summary>
public static class ManualAesComparison
{
    public static void Run()
    {
        Console.WriteLine("=== 1. NIST FIPS 197 TEST VEKTÖRÜ DOĞRULAMASI ===");
        var fips = AesComparison.Compare(Convert.FromHexString(AesComparison.FipsPlainHex),
            Convert.FromHexString(AesComparison.FipsKeyHex), AesComparisonMode.Ecb, PaddingMode.None);
        bool fipsMatch = fips.Matches && Convert.ToHexString(fips.Manual) == AesComparison.FipsExpectedHex;
        Console.WriteLine($"Beklenen (FIPS 197) : {AesComparison.FipsExpectedHex}");
        Console.WriteLine($"ManualAes128 Çıktı  : {Convert.ToHexString(fips.Manual)}");
        Console.WriteLine($"Aes.Create Çıktı    : {Convert.ToHexString(fips.Library)}");
        Console.WriteLine($"Eşleşti mi?         : {fipsMatch}\n");
        if (!fipsMatch)
            throw new CryptographicException("AES çıktıları FIPS 197 test vektörüyle eşleşmedi.");

        byte[] key = Encoding.UTF8.GetBytes(AesComparison.DemoKey);
        byte[] plain16 = Encoding.UTF8.GetBytes(AesComparison.DemoText);

        Console.WriteLine("=== 2. AYNI GİRDİ: MANUEL vs KÜTÜPHANE (ECB + Padding Yok) ===");
        var ecb = Compare(plain16, key, AesComparisonMode.Ecb, PaddingMode.None);
        Console.WriteLine($"Girdi (16 bayt)           : {Convert.ToHexString(plain16)}");
        Console.WriteLine($"ManualAes128 (ECB/None)   : {Convert.ToHexString(ecb.Manual)} ({ecb.Manual.Length} B)");
        Console.WriteLine($"Aes.Create (ECB/None)     : {Convert.ToHexString(ecb.Library)} ({ecb.Library.Length} B)");
        Console.WriteLine($"Birebir aynı mı?          : {ecb.Matches}\n");

        Console.WriteLine("=== 3. PADDING FARKI (None vs PKCS7) ===");
        var padded = Compare(plain16, key, AesComparisonMode.Ecb, PaddingMode.PKCS7);
        var shortPadded = Compare("Merhaba"u8.ToArray(), key, AesComparisonMode.Ecb, PaddingMode.PKCS7);
        Console.WriteLine($"16 B Girdi -> ManualAes128 (Padding Yok) : {ecb.Manual.Length} B -> {Convert.ToHexString(ecb.Manual)}");
        Console.WriteLine($"16 B Girdi -> Aes.Create (ECB/PKCS7)     : {padded.Library.Length} B -> {Convert.ToHexString(padded.Library)}");
        Console.WriteLine($"İlk 16 bayt aynı mı?                     : {ecb.Manual.SequenceEqual(padded.Library[..16])}");
        Console.WriteLine($"7 B Girdi (\"Merhaba\") -> Aes.Create      : {shortPadded.Library.Length} B -> {Convert.ToHexString(shortPadded.Library)}");
        Console.WriteLine("PKCS#7 eksik baytları dolgu değeriyle tamamlar. Tam 16 baytlık girdiye de 16 adet 0x10 baytı ekler.\n");

        Console.WriteLine("=== 4. ÇALIŞMA MODU FARKI (TEKRARLI BLOKLAR: ECB vs CBC vs CTR) ===");
        byte[] repeated = Encoding.UTF8.GetBytes(AesComparison.RepeatedText);
        byte[] iv1 = RandomNumberGenerator.GetBytes(16);
        byte[] nonce = RandomNumberGenerator.GetBytes(12);
        var repeatedEcb = Compare(repeated, key, AesComparisonMode.Ecb, PaddingMode.None);
        var repeatedCbc = Compare(repeated, key, AesComparisonMode.Cbc, PaddingMode.PKCS7, iv1);
        var repeatedCtr = Compare(repeated, key, AesComparisonMode.Ctr, PaddingMode.None, nonce);
        PrintBlocks("Manuel ECB", repeatedEcb.Manual);
        PrintBlocks("Kütüphane CBC", repeatedCbc.Library);
        PrintBlocks("Manuel CTR", repeatedCtr.Manual);
        Console.WriteLine($"CTR, .NET AES-ECB ile şifrelenen sayaç bloklarıyla eşleşti mi? {repeatedCtr.Matches}");
        Console.WriteLine("ECB aynı blokları aynı şifreler. CBC önceki şifreli blokla zincirler. CTR her blok için yeni sayaç değeri kullanır ve dolgu gerektirmez.\n");

        Console.WriteLine("=== 5. IV FARKI VE MANUEL CBC+PKCS7 EŞLEŞME DOĞRULAMASI ===");
        byte[] iv2 = RandomNumberGenerator.GetBytes(16);
        var run1 = Compare(plain16, key, AesComparisonMode.Cbc, PaddingMode.PKCS7, iv1);
        var run2 = Compare(plain16, key, AesComparisonMode.Cbc, PaddingMode.PKCS7, iv2);
        Console.WriteLine($"IV-1 ({Convert.ToHexString(iv1)}) -> {Convert.ToHexString(run1.Library)}");
        Console.WriteLine($"IV-2 ({Convert.ToHexString(iv2)}) -> {Convert.ToHexString(run2.Library)}");
        Console.WriteLine($"Farklı IV çıktıları aynı mı?       : {run1.Library.SequenceEqual(run2.Library)}");
        Console.WriteLine($"Manuel CBC+PKCS7 (IV-1 ile)        : {Convert.ToHexString(run1.Manual)}");
        Console.WriteLine($"Manuel CBC+PKCS7 == Kütüphane CBC? : {run1.Matches}");
        Console.WriteLine("CBC ilk bloğu IV ile birleştirir. Aynı metin ve anahtar için IV değişince çıktı da değişir.");
    }

    private static AesComparisonResult Compare(byte[] data, byte[] key, AesComparisonMode mode,
        PaddingMode padding, byte[]? vector = null)
    {
        var result = AesComparison.Compare(data, key, mode, padding, vector);
        if (!result.Matches)
            throw new CryptographicException($"Manuel AES {mode}/{padding} sonucu kütüphaneyle eşleşmedi.");
        return result;
    }

    private static void PrintBlocks(string label, byte[] output)
    {
        Console.WriteLine($"{label} B1 : {Convert.ToHexString(output[..16])}");
        Console.WriteLine($"{label} B2 : {Convert.ToHexString(output[16..32])} " +
            $"(Blok1 == Blok2: {output[..16].SequenceEqual(output[16..32])}, Toplam: {output.Length} B)");
    }
}
