namespace ChatServer.Models;

public sealed class RelayPayload
{
    public string Type { get; set; } = "";

    public string Mode { get; set; } = "";

    public string? FileName { get; set; }

    public string? Content { get; set; }
}