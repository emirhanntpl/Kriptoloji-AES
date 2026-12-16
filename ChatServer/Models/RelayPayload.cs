namespace ChatServer.Models;

public sealed class RelayPayload
{
    public byte[]? Data { get; set; }
    public Dictionary<string, string>? Bundles { get; set; }
    public string? SenderId { get; set; }
    public string? RecipientId { get; set; }
    public string? DisplayName { get; set; }
    public Dictionary<string, string>? Members { get; set; }

    public string Type { get; set; } = "";

    public string Mode { get; set; } = "";

    public string? FileName { get; set; }

    public string? Content { get; set; }
}