using ChatClient.Models;

namespace ChatClient.Services;

public class FileService
{
    private const int MaxPdfSize = 20 * 1024 * 1024;

    public static async Task<NetworkPacket> PreparePdfPacketAsync(string filePath)
    {
        await using var input = File.OpenRead(filePath);
        if (input.Length < 5 || input.Length > MaxPdfSize)
        {
            throw new InvalidDataException("PDF boyutu geçersiz. Üst sınır 20 MiB.");
        }

        byte[] fileBytes = new byte[(int)input.Length];
        await input.ReadExactlyAsync(fileBytes);
        ValidatePdf(fileBytes);
        string base64Content = Convert.ToBase64String(fileBytes); //veriyi base64(metin) formatına çeviriyoruz
        string fileName = Path.GetFileName(filePath);

        return new NetworkPacket
        {
            Type = "file",
            Mode = "unsecure",
            FileName = fileName,
            Content = base64Content
        };
    }

    public static async Task<string> SaveReceivedPdfAsync(string base64Content)
    {
        if (base64Content.Length > ((MaxPdfSize + 2) / 3) * 4)
        {
            throw new InvalidDataException("PDF en fazla 20 MiB olabilir.");
        }

        byte[] fileBytes = Convert.FromBase64String(base64Content);
        ValidatePdf(fileBytes);
        string downloadDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Downloads");

        Directory.CreateDirectory(downloadDir);
        string fullPath = Path.Combine(downloadDir, $"gelen_{Guid.NewGuid():N}.pdf");
        await File.WriteAllBytesAsync(fullPath, fileBytes);

        return fullPath;
    }
    private static void ValidatePdf(byte[] bytes)
    {
        if (bytes.Length > MaxPdfSize || !bytes.AsSpan().StartsWith("%PDF-"u8))
        {
            throw new InvalidDataException("Geçersiz PDF verisi.");
        }
    }
}
