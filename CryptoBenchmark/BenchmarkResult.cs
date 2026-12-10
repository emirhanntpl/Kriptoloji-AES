namespace CryptoBenchmark;

// Yalnızca yerel kriptografik işlemler; ağ süreleri ayrı modelde tutulur.
public sealed class BenchmarkResult
{
    public string AlgorithmName { get; init; } = "";
    public int Iteration { get; init; }
    public double KeyGenerationTimeMs { get; init; }
    public double KeyExchangeTimeMs { get; init; }
    public int PublicKeySizeBytes { get; init; }
    public int ResponsePayloadSizeBytes { get; init; }
    public int SaltSizeBytes { get; init; }
    public int ExchangePayloadSizeBytes =>
        PublicKeySizeBytes + ResponsePayloadSizeBytes + SaltSizeBytes;
}
