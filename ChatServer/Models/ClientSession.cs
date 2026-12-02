using System.Net.Sockets;
using System.Security.Cryptography;

namespace ChatServer.Models;

public sealed class ClientSession : IDisposable
{
    public string ClientId { get; }

    public TcpClient Client { get; }

    public string? KeyExchangeMethod { get; private set; }

    public byte[]? AesKey { get; private set; }

    public bool IsSecure => AesKey != null;

    public ClientSession(TcpClient client)
    {
        Client = client;
        ClientId = Guid.NewGuid().ToString();
    }

    public void SetAesKey(byte[] aesKey, string method)
    {
        ArgumentNullException.ThrowIfNull(aesKey);

        if (aesKey.Length != 16)
        {
            throw new ArgumentException(
                "AES anahtarı 16 bayt olmalıdır.");
        }

        if (AesKey != null)
        {
            throw new InvalidOperationException(
                "Oturum anahtarı zaten oluşturulmuş.");
        }

        AesKey = (byte[])aesKey.Clone();
        KeyExchangeMethod = method;
    }

    public void Dispose()
    {
        if (AesKey != null)
        {
            CryptographicOperations.ZeroMemory(AesKey);
            AesKey = null;
        }

        Client.Dispose();
    }
}