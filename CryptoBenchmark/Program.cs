using System.Globalization;
using CryptoBenchmark;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

if (args.Length > 0 && args[0] is "--help" or "-h")
{
    PrintUsage();
    return;
}

try
{
    string mode = args.Length == 0 ? "algorithm" : args[0];
    if (mode == "algorithm" && args.Length <= 2)
    {
        string directory = args.Length == 2 ? args[1] : BenchmarkOutput.DefaultResultsDirectory();
        Console.WriteLine("Yerel ölçüm: 1 ısınma + algoritma başına 10 tur (toplam 40).");
        DateTimeOffset startedAt = DateTimeOffset.UtcNow;
        var results = new KeyExchangeBenchmark().Run();
        Console.WriteLine("Algoritma      Üretim ort/min/maks (ms)       Değişim ort/min/maks (ms)      Public / Yanıt / Toplam (B)");
        foreach (var g in results.GroupBy(r => r.AlgorithmName))
        {
            Console.WriteLine($"{g.Key,-13} " +
                $"{g.Average(r => r.KeyGenerationTimeMs),9:F3}/{g.Min(r => r.KeyGenerationTimeMs),9:F3}/{g.Max(r => r.KeyGenerationTimeMs),9:F3} " +
                $"{g.Average(r => r.KeyExchangeTimeMs),9:F3}/{g.Min(r => r.KeyExchangeTimeMs),9:F3}/{g.Max(r => r.KeyExchangeTimeMs),9:F3} " +
                $"{g.Average(r => r.PublicKeySizeBytes),7:F1} / {g.Average(r => r.ResponsePayloadSizeBytes),7:F1} / {g.Average(r => r.ExchangePayloadSizeBytes),7:F1}");
        }
        BenchmarkOutput.SaveAlgorithm(directory, results, startedAt);
        Console.WriteLine($"40/40 anahtar eşitliği doğrulandı. CSV ve ortam: {Path.GetFullPath(directory)}");
    }
    else if (mode == "network" && args.Length <= 4)
    {
        string host = args.Length > 1 ? args[1] : "127.0.0.1";
        int port = args.Length > 2 ? int.Parse(args[2], CultureInfo.InvariantCulture) : 6161;
        if (string.IsNullOrWhiteSpace(host) || port is < 1 or > 65535)
        {
            throw new ArgumentException("Geçerli bir sunucu adresi ve 1–65535 arası port belirtin.");
        }
        string directory = args.Length > 3 ? args[3] : BenchmarkOutput.DefaultResultsDirectory();
        Console.WriteLine($"TCP {host}:{port}: 1 ısınma + algoritma başına 10 ayrı handshake (toplam 40).");
        DateTimeOffset startedAt = DateTimeOffset.UtcNow;
        var results = await new NetworkKeyExchangeBenchmark().RunAsync(host, port);
        Console.WriteLine("Algoritma      Handshake ort/min/maks (ms)     Bağlantı ort (ms)   Gönderilen / Alınan / Toplam (B)");
        foreach (var g in results.GroupBy(r => r.AlgorithmName))
        {
            Console.WriteLine($"{g.Key,-13} " +
                $"{g.Average(r => r.HandshakeTimeMs),9:F3}/{g.Min(r => r.HandshakeTimeMs),9:F3}/{g.Max(r => r.HandshakeTimeMs),9:F3} " +
                $"{g.Average(r => r.TcpConnectTimeMs),17:F3} " +
                $"{g.Average(r => r.BytesSent),9:F1} / {g.Average(r => r.BytesReceived),9:F1} / {g.Average(r => r.TotalHandshakeBytes),9:F1}");
        }
        BenchmarkOutput.SaveNetwork(directory, results, startedAt, host, port);
        Console.WriteLine($"40/40 ACK doğrulandı. CSV ve ortam: {Path.GetFullPath(directory)}");
    }
    else if (mode == "manual-aes" && args.Length == 1)
    {
        ManualAesComparison.Run();
    }
    else
    {
        PrintUsage();
        Environment.ExitCode = 1;
    }
}
catch (Exception ex)
{
    Console.Error.WriteLine($"Benchmark başarısız: {ex.Message}");
    if (ex.InnerException != null)
    {
        Console.Error.WriteLine($"Neden: {ex.GetBaseException().Message}");
    }
    Environment.ExitCode = 1;
}

static void PrintUsage()
{
    Console.WriteLine("Yerel:      dotnet run --project CryptoBenchmark -c Release -- algorithm [çıktı-klasörü]");
    Console.WriteLine("TCP:        dotnet run --project CryptoBenchmark -c Release -- network [sunucu] [port] [çıktı-klasörü]");
    Console.WriteLine("Manuel AES: dotnet run --project CryptoBenchmark -c Release -- manual-aes");
    Console.WriteLine("Varsayılan: algorithm; TCP varsayılanı: 127.0.0.1:6161. Her çalıştırma ilgili CSV dosyalarını yeniler.");
}
