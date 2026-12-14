
using System.Security.Cryptography;
using ChatServer.Models;

namespace ChatServer.Services;

public sealed class RelayService
{
    internal string DownloadDirectory { get; } =
        Path.Combine(AppContext.BaseDirectory, "ReceivedFiles");

    // Şifresi çözülen mesajı veya PDF dosyasını işler.
    public async Task ProcessPayloadAsync(
        RelayPayload payload,
        string senderId,
        string mode)
    {
        if (payload.Mode != mode)
        {
            throw new InvalidDataException(
                "Geçersiz haberleşme modu.");
        }

        if (string.IsNullOrWhiteSpace(payload.Content))
        {
            throw new InvalidDataException(
                "Mesaj içeriği boş olamaz.");
        }

        string label = mode == "secure" ? "ÇÖZÜLEN" : "AÇIK";

        switch (payload.Type)
        {
            case "text":
            {
                string message = string.Concat(
                    payload.Content.Select(c =>
                        char.IsControl(c) ? ' ' : c));

                Console.WriteLine(
                    $"[{label} MESAJ] {senderId}: {message}");

                break;
            }

            case "file":
            {
                string filePath = await SavePdfAsync(payload);

                Console.WriteLine(
                    $"[{label} PDF] {senderId} tarafından gönderildi.");

                Console.WriteLine(
                    $"[DOSYA KAYDEDİLDİ] {filePath}");

                break;
            }

            default:
                throw new InvalidDataException(
                    $"Desteklenmeyen paket türü: {payload.Type}");
        }
    }

    // Şifresi çözülen PDF dosyasını sunucuda kaydeder.
    private async Task<string> SavePdfAsync(
        RelayPayload payload)
    {
        string fileName = PdfTransfer.ValidateFileName(payload.FileName);

        if (payload.Content!.Length > ((PdfTransfer.MaxSize + 2) / 3) * 4)
        {
            throw new InvalidDataException("PDF en fazla 20 MiB olabilir.");
        }

        byte[] fileBytes =
            Convert.FromBase64String(payload.Content!);

        try
        {
            if (fileBytes.Length > PdfTransfer.MaxSize ||
                !fileBytes.AsSpan().StartsWith("%PDF-"u8))
            {
                throw new InvalidDataException(
                    "Gönderilen veri PDF biçiminde değil.");
            }

            Directory.CreateDirectory(DownloadDirectory);

            string uniqueFileName =
                $"{Guid.NewGuid():N}_{fileName}";

            string fullPath = Path.Combine(
                DownloadDirectory, uniqueFileName);

            await File.WriteAllBytesAsync(
                fullPath, fileBytes);

            return fullPath;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(fileBytes);
        }
    }
}
