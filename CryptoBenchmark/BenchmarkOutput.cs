using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;

namespace CryptoBenchmark;

public static class BenchmarkOutput
{
    public static void SaveAlgorithm(string directory, List<BenchmarkResult> results, DateTimeOffset startedAt)
    {
        Directory.CreateDirectory(directory);
        string runId = Guid.NewGuid().ToString("N");
        using (var writer = CreateCsv(directory, "algorithm-raw-results.csv"))
        {
            WriteRow(writer, "RunId", "AlgorithmName", "Iteration", "KeyGenerationTimeMs", "KeyExchangeTimeMs",
                "PublicKeySizeBytes", "ResponsePayloadSizeBytes", "SaltSizeBytes", "ExchangePayloadSizeBytes");
            foreach (var r in results)
            {
                WriteRow(writer, runId, r.AlgorithmName, r.Iteration, r.KeyGenerationTimeMs, r.KeyExchangeTimeMs,
                    r.PublicKeySizeBytes, r.ResponsePayloadSizeBytes, r.SaltSizeBytes, r.ExchangePayloadSizeBytes);
            }
        }

        using (var writer = CreateCsv(directory, "algorithm-summary.csv"))
        {
            WriteRow(writer, "RunId", "AlgorithmName", "Iterations", "KeyGenerationMeanMs", "KeyGenerationMinMs",
                "KeyGenerationMaxMs", "KeyExchangeMeanMs", "KeyExchangeMinMs", "KeyExchangeMaxMs",
                "PublicKeyMeanBytes", "ResponsePayloadMeanBytes", "SaltMeanBytes", "ExchangePayloadMeanBytes");
            foreach (var g in results.GroupBy(r => r.AlgorithmName))
            {
                WriteRow(writer, runId, g.Key, g.Count(), g.Average(r => r.KeyGenerationTimeMs),
                    g.Min(r => r.KeyGenerationTimeMs), g.Max(r => r.KeyGenerationTimeMs),
                    g.Average(r => r.KeyExchangeTimeMs), g.Min(r => r.KeyExchangeTimeMs), g.Max(r => r.KeyExchangeTimeMs),
                    g.Average(r => r.PublicKeySizeBytes), g.Average(r => r.ResponsePayloadSizeBytes),
                    g.Average(r => r.SaltSizeBytes), g.Average(r => r.ExchangePayloadSizeBytes));
            }
        }
        SaveEnvironment(directory, "algorithm", runId, startedAt, null, null);
    }

    public static void SaveNetwork(string directory, List<NetworkBenchmarkResult> results,
        DateTimeOffset startedAt, string host, int port)
    {
        Directory.CreateDirectory(directory);
        string runId = Guid.NewGuid().ToString("N");
        using (var writer = CreateCsv(directory, "network-raw-results.csv"))
        {
            WriteRow(writer, "RunId", "AlgorithmName", "Iteration", "TcpConnectTimeMs", "HandshakeTimeMs",
                "BytesSent", "BytesReceived", "TotalHandshakeBytes", "InitMessageBytes", "PublicMessageBytes",
                "ResponseMessageBytes", "AckMessageBytes");
            foreach (var r in results)
            {
                WriteRow(writer, runId, r.AlgorithmName, r.Iteration, r.TcpConnectTimeMs, r.HandshakeTimeMs,
                    r.BytesSent, r.BytesReceived, r.TotalHandshakeBytes, r.InitMessageBytes, r.PublicMessageBytes,
                    r.ResponseMessageBytes, r.AckMessageBytes);
            }
        }

        using (var writer = CreateCsv(directory, "network-summary.csv"))
        {
            WriteRow(writer, "RunId", "AlgorithmName", "Iterations", "HandshakeMeanMs", "HandshakeMinMs",
                "HandshakeMaxMs", "TcpConnectMeanMs", "TcpConnectMinMs", "TcpConnectMaxMs",
                "BytesSentMean", "BytesReceivedMean", "TotalHandshakeMeanBytes",
                "InitMessageMeanBytes", "PublicMessageMeanBytes", "ResponseMessageMeanBytes", "AckMessageMeanBytes");
            foreach (var g in results.GroupBy(r => r.AlgorithmName))
            {
                WriteRow(writer, runId, g.Key, g.Count(), g.Average(r => r.HandshakeTimeMs),
                    g.Min(r => r.HandshakeTimeMs), g.Max(r => r.HandshakeTimeMs),
                    g.Average(r => r.TcpConnectTimeMs), g.Min(r => r.TcpConnectTimeMs), g.Max(r => r.TcpConnectTimeMs),
                    g.Average(r => r.BytesSent), g.Average(r => r.BytesReceived), g.Average(r => r.TotalHandshakeBytes),
                    g.Average(r => r.InitMessageBytes), g.Average(r => r.PublicMessageBytes),
                    g.Average(r => r.ResponseMessageBytes), g.Average(r => r.AckMessageBytes));
            }
        }
        SaveEnvironment(directory, "network", runId, startedAt, host, port);
    }

    public static string DefaultResultsDirectory()
    {
        // dotnet run, çalışma dizininden bağımsız olarak proje altına yazar.
        for (DirectoryInfo? directory = new(AppContext.BaseDirectory);
             directory != null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "CryptoBenchmark.csproj")))
            {
                return Path.Combine(directory.FullName, "Results");
            }
        }
        return Path.Combine(Directory.GetCurrentDirectory(), "Results");
    }

    private static StreamWriter CreateCsv(string directory, string name)
    {
        return new StreamWriter(Path.Combine(directory, name), false, new UTF8Encoding(false));
    }

    private static void WriteRow(StreamWriter writer, params object[] values)
    {
        writer.WriteLine(string.Join(",", values.Select(value =>
        {
            string text = Convert.ToString(value, CultureInfo.InvariantCulture) ?? "";
            return text.IndexOfAny([',', '"', '\r', '\n']) >= 0
                ? "\"" + text.Replace("\"", "\"\"") + "\"" : text;
        })));
    }

    private static void SaveEnvironment(string directory, string mode, string runId,
        DateTimeOffset startedAt, string? host, int? port)
    {
#if DEBUG
        const string configuration = "Debug";
#else
        const string configuration = "Release";
#endif
        var environment = new
        {
            RunId = runId,
            StartedAtUtc = startedAt,
            CompletedAtUtc = DateTimeOffset.UtcNow,
            MeasurementMode = mode == "algorithm" ? "Local cryptographic operations" : "TCP application handshake",
            ClientOperatingSystem = RuntimeInformation.OSDescription,
            LinuxDistribution = OperatingSystem.IsLinux() && File.Exists("/etc/os-release")
                ? File.ReadLines("/etc/os-release").FirstOrDefault(line => line.StartsWith("PRETTY_NAME=")) : null,
            ClientProcessor = GetProcessorName(),
            ClientLogicalProcessorCount = Environment.ProcessorCount,
            ClientArchitecture = RuntimeInformation.ProcessArchitecture.ToString(),
            DotNetRuntime = RuntimeInformation.FrameworkDescription,
            BuildConfiguration = configuration,
            IterationsPerAlgorithm = KeyExchangeBenchmark.IterationCount,
            WarmupIterationsPerAlgorithm = 1,
            Stopwatch.IsHighResolution,
            Stopwatch.Frequency,
            ServerHost = host,
            ServerPort = port,
            ServerEnvironment = host == null ? null : "Not collected by the protocol; document separately.",
            TcpNoDelay = host == null ? (bool?)null : false,
            Scope = mode == "algorithm"
                ? "Key generation includes public export; DH/ECDH: two key pairs, RSA/ML-KEM: one. Exchange includes both endpoints and KDF where used."
                : "After TCP connect, before init serialization through validated ACK proof. UTF-8 JSON plus 4-byte prefixes; excludes TCP/IP/link headers. Not pure network latency."
        };
        File.WriteAllText(Path.Combine(directory, $"{mode}-environment.json"),
            JsonSerializer.Serialize(environment, new JsonSerializerOptions { WriteIndented = true }) + Environment.NewLine);
    }

    private static string GetProcessorName()
    {
        if (OperatingSystem.IsLinux() && File.Exists("/proc/cpuinfo"))
        {
            string? line = File.ReadLines("/proc/cpuinfo")
                .FirstOrDefault(value => value.StartsWith("model name") || value.StartsWith("Hardware"));
            if (line != null)
            {
                return line[(line.IndexOf(':') + 1)..].Trim();
            }
        }
        return Environment.GetEnvironmentVariable("PROCESSOR_IDENTIFIER") ?? "Unavailable";
    }
}
