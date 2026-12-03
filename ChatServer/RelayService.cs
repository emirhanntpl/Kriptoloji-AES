
using System.Security.Cryptography;
using ChatServer.Models;

namespace ChatServer.Services;

public sealed class RelayService
{
    private readonly string downloadDirectory =
        Path.Combine(AppContext.BaseDirectory, "ReceivedFiles");

    // Şifresi çözülen mesajı veya PDF dosyasını işler.
    public async Task ProcessPayloadAsync(
        RelayPayload payload,
        string senderId)
    {
        if (payload.Mode != "secure")
        {
            throw new InvalidDataException(
                "Geçersiz haberleşme modu.");
        }

        if (string.IsNullOrWhiteSpace(payload.Content))
        {
            throw new InvalidDataException(
                "Mesaj içeriği boş olamaz.");
        }

        switch (payload.Type)
        {
            case "text":
            {
                string message = string.Concat(
                    payload.Content.Select(c =>
                        char.IsControl(c) ? ' ' : c));

                Console.WriteLine(
                    $"[ÇÖZÜLEN MESAJ] {senderId}: {message}");

                break;
            }

            case "file":
            {
                string filePath = await SavePdfAsync(payload);

                Console.WriteLine(
                    $"[ÇÖZÜLEN PDF] {senderId} tarafından gönderildi.");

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
        if (string.IsNullOrWhiteSpace(payload.FileName))
        {
            throw new InvalidDataException(
                "Dosya adı belirtilmedi.");
        }

        string fileName = payload.FileName;

        if (fileName.Length > 180 ||
            fileName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
            fileName.IndexOfAny("/\\:*?\"<>|".ToCharArray()) >= 0 ||
            fileName.Any(char.IsControl))
        {
            throw new InvalidDataException(
                "Geçersiz dosya adı.");
        }

        if (!string.Equals(
                Path.GetExtension(fileName),
                ".pdf",
                StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException(
                "Yalnızca PDF dosyaları desteklenmektedir.");
        }

        byte[] fileBytes =
            Convert.FromBase64String(payload.Content!);

        try
        {
            if (!fileBytes.AsSpan().StartsWith("%PDF-"u8))
            {
                throw new InvalidDataException(
                    "Gönderilen veri PDF biçiminde değil.");
            }

            Directory.CreateDirectory(downloadDirectory);

            string uniqueFileName =
                $"{Guid.NewGuid():N}_{fileName}";

            string fullPath = Path.Combine(
                downloadDirectory, uniqueFileName);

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
