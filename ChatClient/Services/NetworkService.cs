using System.Buffers.Binary;
using System.Net.Sockets;
using System.Text.Json;
using ChatClient.Models;

namespace ChatClient.Services;

public class NetworkService
{
    private const int MaxPacketSize = 50 * 1024 * 1024;
    private readonly SemaphoreSlim sendLock = new(1, 1);
    private TcpClient? client;

    public bool IsConnected => client != null;

    public event Action<NetworkPacket>? OnPacketReceived;
    public event Action<string>? OnLog;
    public event Action? OnDisconnected;

    public async Task ConnectAsync(string ip, int port)
    {
        var connection = new TcpClient();
        NetworkStream stream;
        try
        {
            await connection.ConnectAsync(ip, port);
            stream = connection.GetStream();
            await WritePacketAsync(stream, new NetworkPacket { Type = "session-init" });
        }
        catch
        {
            connection.Dispose();
            throw;
        }

        client = connection;
        OnLog?.Invoke($"Sunucuya bağlanıldı: {ip}:{port}");
        _ = Task.Run(() => ReceiveLoopAsync(connection, stream));
    }

    public async Task SendPacketAsync(NetworkPacket packet)
    {
        TcpClient connection = client
            ?? throw new InvalidOperationException("Sunucu bağlantısı aktif değil.");

        await sendLock.WaitAsync();
        try
        {
            await WritePacketAsync(connection.GetStream(), packet);
        }
        catch (IOException)
        {
            Disconnect(connection);
            throw;
        }
        finally
        {
            sendLock.Release();
        }
    }

    private static async Task WritePacketAsync(NetworkStream stream, NetworkPacket packet)
    {
        byte[] data = JsonSerializer.SerializeToUtf8Bytes(packet);
        if (data.Length > MaxPacketSize)
        {
            throw new InvalidDataException("Paket boyutu sınırı aşıldı.");
        }

        byte[] prefix = new byte[sizeof(int)];
        BinaryPrimitives.WriteInt32LittleEndian(prefix, data.Length);
        await stream.WriteAsync(prefix);
        await stream.WriteAsync(data);
    }

    private async Task ReceiveLoopAsync(TcpClient connection, NetworkStream stream)
    {
        byte[] prefix = new byte[sizeof(int)];
        try
        {
            while (true)
            {
                await stream.ReadExactlyAsync(prefix);
                int length = BinaryPrimitives.ReadInt32LittleEndian(prefix);
                if (length <= 0 || length > MaxPacketSize)
                {
                    throw new InvalidDataException("Geçersiz paket boyutu.");
                }

                byte[] data = new byte[length];
                await stream.ReadExactlyAsync(data);
                NetworkPacket packet = JsonSerializer.Deserialize<NetworkPacket>(data)
                    ?? throw new InvalidDataException("Paket okunamadı.");
                OnPacketReceived?.Invoke(packet);
            }
        }
        catch (EndOfStreamException)
        {
        }
        catch (Exception ex)
        {
            if (ReferenceEquals(connection, client))
            {
                OnLog?.Invoke($"[HATA] Ağ bağlantısı koptu: {ex.Message}");
            }
        }
        finally
        {
            Disconnect(connection);
        }
    }

    public void Disconnect()
    {
        if (client is { } connection)
        {
            Disconnect(connection);
        }
    }

    private void Disconnect(TcpClient connection)
    {
        if (Interlocked.CompareExchange(ref client, null, connection) != connection)
        {
            return;
        }

        connection.Dispose();
        OnDisconnected?.Invoke();
        OnLog?.Invoke("Sunucu bağlantısı sonlandırıldı.");
    }
}
