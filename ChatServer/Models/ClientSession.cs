
using System.Net.Sockets;
using System.Security.Cryptography;

namespace ChatServer.Models;

public sealed class ClientSession : IDisposable
{
    private readonly object keyLock = new();

    private byte[]? aesKey;

    private bool disposed;

    public string ClientId { get; }

    public TcpClient Client { get; }

    public string? KeyExchangeMethod { get; private set; }

    public bool IsSecure
    {
        get
        {
            lock (keyLock)
            {
                return !disposed && aesKey != null;
            }
        }
    }

    public ClientSession(TcpClient client)
    {
        Client = client;

        ClientId = Guid.NewGuid().ToString();
    }

    public void SetAesKey(byte[] key, string method)
    {
        ArgumentNullException.ThrowIfNull(key);

        if (key.Length != 16)
        {
            throw new ArgumentException(
                "AES anahtarı 16 bayt olmalıdır.");
        }

        lock (keyLock)
        {
            if (disposed)
            {
                throw new ObjectDisposedException(
                    nameof(ClientSession));
            }

            if (aesKey != null)
            {
                throw new InvalidOperationException(
                    "Oturum anahtarı zaten oluşturulmuş.");
            }

            aesKey = (byte[])key.Clone();

            KeyExchangeMethod = method;
        }
    }

    // AES anahtarının güvenli bir kopyasını döndürür.
    public byte[]? GetAesKeyCopy()
    {
        lock (keyLock)
        {
            if (disposed || aesKey == null)
            {
                return null;
            }

            return (byte[])aesKey.Clone();
        }
    }

    public void Dispose()
    {
        lock (keyLock)
        {
            if (disposed)
            {
                return;
            }

            disposed = true;

            if (aesKey != null)
            {
                CryptographicOperations.ZeroMemory(aesKey);

                aesKey = null;
            }
        }

        Client.Dispose();
    }
}
