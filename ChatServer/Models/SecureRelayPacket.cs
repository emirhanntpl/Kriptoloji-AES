namespace ChatServer.Models;

public sealed class SecureRelayPacket
{
    public string Type { get; set; } = "";

    public string Mode { get; set; } = "";

    public string? Content { get; set; }

    public string? Nonce { get; set; }

    public string? Tag { get; set; }
}