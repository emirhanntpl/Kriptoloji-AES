using System.Text.Json.Serialization;

namespace ChatServer.Models;

public sealed class RelayPayload
{
    public string Type { get; set; } = "";

    public string Mode { get; set; } = "";

    public string? FileName { get; set; }

    public string? Content { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Guid? TransferId { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? ChunkIndex { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? ChunkCount { get; set; }
}