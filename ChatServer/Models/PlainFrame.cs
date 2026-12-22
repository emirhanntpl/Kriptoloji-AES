using System.Text;
using System.Text.Json;
using System.Text.Encodings.Web;

namespace ChatServer.Models;

// The outer TCP length prefix is unchanged. A single JSON line precedes raw UTF-8 or PDF bytes.
public static class PlainFrame
{
    public const string Mode = "unsecure";
    private static ReadOnlySpan<byte> Prefix => "KC-PLAIN/1\n"u8;
    private static readonly JsonSerializerOptions Options = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
    public static bool Matches(byte[] frame) => frame.AsSpan().StartsWith(Prefix);

    public static byte[] Encode(RelayPayload packet, byte[]? body = null)
    {
        byte[] header = JsonSerializer.SerializeToUtf8Bytes(packet, Options);
        body ??= [];
        byte[] result = new byte[Prefix.Length + header.Length + 1 + body.Length];
        Prefix.CopyTo(result);
        header.CopyTo(result, Prefix.Length);
        result[Prefix.Length + header.Length] = (byte)'\n';
        body.CopyTo(result, Prefix.Length + header.Length + 1);
        return result;
    }

    public static RelayPayload Decode(byte[] data)
    {
        if (!Matches(data)) throw new InvalidDataException("Güvensiz mod paketi bekleniyor.");
        var frame = data.AsSpan(Prefix.Length);
        int end = frame.IndexOf((byte)'\n');
        if (end < 1 || end > 1024 * 1024) throw new InvalidDataException("Geçersiz başlık.");
        var packet = JsonSerializer.Deserialize<RelayPayload>(frame[..end]);
        if (packet?.Mode != Mode || packet.Content != null || packet.Data != null)
            throw new InvalidDataException("Geçersiz veri.");
        var body = frame[(end + 1)..];
        switch (packet.Type)
        {
            case "text" when body.Length is > 0 and <= 1048576:
                packet.Content = new UTF8Encoding(false, true).GetString(body);
                break;
            case "file" when body.Length <= 20 * 1024 * 1024 && body.StartsWith("%PDF-"u8)
                && packet.FileName is { Length: > 0 and <= 255 }:
                packet.Data = body.ToArray();
                break;
            case "join" or "members" when body.IsEmpty: break;
            default: throw new InvalidDataException("Geçersiz açık veri paketi.");
        }
        return packet;
    }
}
