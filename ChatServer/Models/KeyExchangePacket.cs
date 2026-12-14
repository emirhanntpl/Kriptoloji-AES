using System.Text.Json.Serialization;

namespace ChatServer.Models;

public sealed class KeyExchangePacket
{
    public string Type { get; set; } = "";

    public string Mode { get; set; } = "secure";

    public string? Method { get; set; }

    public string? Content { get; set; }

    public string? Salt { get; set; }

    public string? Proof { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool SupportsPdfChunks { get; set; }
}