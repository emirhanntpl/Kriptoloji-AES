using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using ChatServer.Models;

namespace ChatServer.Services;

public sealed class PdfTransfer(string directory) : IAsyncDisposable
{
    public const int ChunkSize = 64 * 1024;
    public const int MaxSize = 20 * 1024 * 1024;
    public const string PacketType = "file-chunk";

    private FileStream? output;
    private string? partialPath;
    private Guid? transferId;
    private string? fileName;
    private int chunkCount;
    private int nextChunk;

    public static async IAsyncEnumerable<RelayPayload> ReadChunksAsync(
        string path,
        string fileName,
        [EnumeratorCancellation] CancellationToken token = default)
    {
        fileName = ValidateFileName(fileName);
        await using var input = File.OpenRead(path);
        if (input.Length < 5 || input.Length > MaxSize)
        {
            throw new InvalidDataException("PDF boyutu geçersiz. Üst sınır 20 MiB.");
        }

        int remaining = (int)input.Length;
        int count = (remaining + ChunkSize - 1) / ChunkSize;
        var id = Guid.NewGuid();
        var buffer = new byte[ChunkSize];

        try
        {
            for (int index = 0; index < count; index++)
            {
                int length = Math.Min(remaining, ChunkSize);
                await input.ReadExactlyAsync(buffer.AsMemory(0, length), token);
                if (index == 0 && !buffer.AsSpan(0, length).StartsWith("%PDF-"u8))
                {
                    throw new InvalidDataException("Gönderilen veri PDF biçiminde değil.");
                }

                yield return new RelayPayload
                {
                    Mode = "secure",
                    Type = PacketType,
                    FileName = fileName,
                    TransferId = id,
                    ChunkIndex = index,
                    ChunkCount = count,
                    Content = Convert.ToBase64String(buffer, 0, length)
                };

                remaining -= length;
            }
        }
        finally
        {
            CryptographicOperations.ZeroMemory(buffer);
        }
    }

    // Tamamlanan dosyanın yolunu döndürür. Yarım dosya kapanışta silinir.
    public async Task<string?> AppendAsync(RelayPayload payload, CancellationToken token = default)
    {
        string name = ValidateFileName(payload.FileName);
        if (payload.Mode != "secure" || payload.Type != PacketType ||
            payload.TransferId is not { } id || id == Guid.Empty ||
            payload.ChunkCount is not (>= 1 and <= MaxSize / ChunkSize) ||
            payload.ChunkIndex != nextChunk || nextChunk >= payload.ChunkCount ||
            string.IsNullOrEmpty(payload.Content) ||
            payload.Content.Length > ((ChunkSize + 2) / 3) * 4)
        {
            throw new InvalidDataException("Geçersiz PDF parçası.");
        }

        if (output != null &&
            (id != transferId || name != fileName || payload.ChunkCount != chunkCount))
        {
            throw new InvalidDataException("PDF aktarım bilgileri değişti.");
        }

        int count = payload.ChunkCount.Value;
        bool last = nextChunk == count - 1;
        byte[] bytes = Convert.FromBase64String(payload.Content);

        try
        {
            if (bytes.Length == 0 || bytes.Length > ChunkSize ||
                (!last && bytes.Length != ChunkSize) ||
                (nextChunk == 0 && !bytes.AsSpan().StartsWith("%PDF-"u8)))
            {
                throw new InvalidDataException("PDF parçasının içeriği veya boyutu geçersiz.");
            }

            if (output == null)
            {
                Directory.CreateDirectory(directory);
                string path = Path.Combine(directory, $"{Guid.NewGuid():N}_{name}.part");
                output = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None,
                    bufferSize: 4096, useAsync: true);
                partialPath = path;
                transferId = id;
                fileName = name;
                chunkCount = count;
            }

            await output.WriteAsync(bytes, token);
            nextChunk++;

            if (!last)
            {
                return null;
            }

            await output.DisposeAsync();
            output = null;
            string completePath = partialPath![..^".part".Length];
            File.Move(partialPath, completePath);
            partialPath = null;
            nextChunk = 0;
            return completePath;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(bytes);
        }
    }

    public async ValueTask DisposeAsync()
    {
        try
        {
            if (output != null)
            {
                await output.DisposeAsync();
            }
        }
        finally
        {
            if (partialPath != null)
            {
                File.Delete(partialPath);
            }
        }
    }

    internal static string ValidateFileName(string? fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName) || fileName.Length > 180 ||
            fileName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
            fileName.AsSpan().ContainsAny("/\\:*?\"<>|") ||
            fileName.Any(char.IsControl) ||
            !string.Equals(Path.GetExtension(fileName), ".pdf", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException("Geçersiz PDF dosya adı.");
        }

        return fileName;
    }
}
