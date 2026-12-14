
using System.Buffers.Binary;
using System.Drawing;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Windows.Forms;
using ChatServer.Models;
using ChatServer.Services;
using CryptoKeyExchange;

namespace SecureChatConsole;

internal static class Program
{
    [STAThread]
    static void Main()
    {
        ApplicationConfiguration.Initialize();
        Application.Run(new SecureChatForm());
    }
}

public sealed class SecureChatForm : Form
{
    private const int MaxPacketSize = 50 * 1024 * 1024;

    private readonly TextBox ipBox = new()
    {
        Text = "127.0.0.1",
        Width = 120
    };

    private readonly NumericUpDown portBox = new()
    {
        Minimum = 1,
        Maximum = 65535,
        Value = 6161,
        Width = 75
    };

    private readonly ComboBox algorithmBox = new()
    {
        DropDownStyle = ComboBoxStyle.DropDownList,
        Width = 100
    };

    private readonly Button connectButton = new()
    {
        Text = "Bağlan",
        Width = 110
    };

    private readonly RichTextBox logBox = new()
    {
        Dock = DockStyle.Fill,
        ReadOnly = true,
        BackColor = Color.White
    };

    private readonly TextBox messageBox = new()
    {
        Dock = DockStyle.Fill,
        Enabled = false
    };

    private readonly Button sendButton = new()
    {
        Text = "Gönder",
        Dock = DockStyle.Fill,
        Enabled = false
    };

    private readonly Button pdfButton = new()
    {
        Text = "PDF Dosyası Seç ve Güvenli Gönder",
        Dock = DockStyle.Fill,
        BackColor = Color.LightSkyBlue,
        Enabled = false
    };

    private readonly AesEncryptionService aesService = new();

    private TcpClient? client;
    private NetworkStream? stream;
    private byte[]? aesKey;
    private CancellationTokenSource? lifetime;
    private Task? activeSend;

    private bool chunkedPdf;
    private bool connected;
    private bool closing;

    public SecureChatForm()
    {
        Text = "Kriptoloji Güvenli İstemci";

        Size = new Size(850, 600);
        MinimumSize = new Size(720, 450);

        StartPosition = FormStartPosition.CenterScreen;

        algorithmBox.Items.AddRange(
            new object[] { "RSA", "DH", "ECC", "KYBER" });

        algorithmBox.SelectedIndex = 0;

        CreateInterface();

        connectButton.Click += async (_, _) =>
        {
            if (lifetime != null)
            {
                connectButton.Enabled = false;
                StopConnection();
                return;
            }

            await ConnectAsync();
        };

        sendButton.Click += (_, _) => StartSend(false);

        pdfButton.Click += (_, _) => StartSend(true);

        messageBox.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                StartSend(false);
            }
        };

        FormClosing += (_, e) =>
        {
            if (lifetime != null)
            {
                e.Cancel = true;
                closing = true;
                StopConnection();
            }
        };
    }

    // Grafik arayüzü oluşturur.
    private void CreateInterface()
    {
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 4,
            Padding = new Padding(8)
        };

        layout.ColumnStyles.Add(
            new ColumnStyle(SizeType.Percent, 100));

        layout.RowStyles.Add(
            new RowStyle(SizeType.Absolute, 50));

        layout.RowStyles.Add(
            new RowStyle(SizeType.Percent, 100));

        layout.RowStyles.Add(
            new RowStyle(SizeType.Absolute, 38));

        layout.RowStyles.Add(
            new RowStyle(SizeType.Absolute, 42));

        var connectionPanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(0, 8, 0, 0)
        };

        connectionPanel.Controls.Add(
            new Label
            {
                Text = "IP:",
                AutoSize = true
            });

        connectionPanel.Controls.Add(ipBox);

        connectionPanel.Controls.Add(
            new Label
            {
                Text = "Port:",
                AutoSize = true
            });

        connectionPanel.Controls.Add(portBox);

        connectionPanel.Controls.Add(
            new Label
            {
                Text = "Algoritma:",
                AutoSize = true
            });

        connectionPanel.Controls.Add(algorithmBox);
        connectionPanel.Controls.Add(connectButton);

        var messagePanel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1
        };

        messagePanel.ColumnStyles.Add(
            new ColumnStyle(SizeType.Percent, 80));

        messagePanel.ColumnStyles.Add(
            new ColumnStyle(SizeType.Percent, 20));

        messagePanel.Controls.Add(messageBox, 0, 0);
        messagePanel.Controls.Add(sendButton, 1, 0);

        layout.Controls.Add(connectionPanel, 0, 0);
        layout.Controls.Add(logBox, 0, 1);
        layout.Controls.Add(messagePanel, 0, 2);
        layout.Controls.Add(pdfButton, 0, 3);

        Controls.Add(layout);
    }

    // Sunucuya bağlanır ve güvenli oturum oluşturur.
    private async Task ConnectAsync()
    {
        string ip = ipBox.Text.Trim();
        int port = (int)portBox.Value;

        string method =
            algorithmBox.SelectedItem?.ToString() ?? "RSA";

        if (string.IsNullOrWhiteSpace(ip))
        {
            ip = "127.0.0.1";
        }

        using var connection = new TcpClient();
        using var cancellation = new CancellationTokenSource();

        client = connection;
        lifetime = cancellation;

        connectButton.Enabled = false;
        ipBox.Enabled = false;
        portBox.Enabled = false;
        algorithmBox.Enabled = false;

        try
        {
            Log($"Sunucuya bağlanılıyor: {ip}:{port}");

            using (var timeout =
                   CancellationTokenSource.CreateLinkedTokenSource(
                       cancellation.Token))
            {
                timeout.CancelAfter(TimeSpan.FromSeconds(30));

                await connection.ConnectAsync(
                    ip, port, timeout.Token);

                stream = connection.GetStream();

                Log("[BAĞLANTI] Sunucuya bağlanıldı.");

                (aesKey, chunkedPdf) = await ExchangeKeyAsync(
                    stream, method, timeout.Token);
            }

            connected = true;

            connectButton.Text = "Bağlantıyı kes";
            connectButton.Enabled = true;

            SetMessageControls(true);

            Log($"[BAŞARILI] {method} anahtar değişimi tamamlandı.");
            Log("[ACK] Anahtar doğrulandı.");
            Log("[AES] Güvenli oturum oluşturuldu.");

            await ReceiveAsync(
                stream!,
                aesKey!,
                cancellation.Token);
        }
        catch (OperationCanceledException)
            when (cancellation.IsCancellationRequested)
        {
            // Kullanıcı bağlantıyı kapattı.
        }
        catch (Exception ex)
        {
            Log($"[HATA] {ex.Message}");
        }
        finally
        {
            connected = false;

            SetMessageControls(false);

            connectButton.Enabled = false;

            cancellation.Cancel();
            connection.Close();

            if (activeSend != null)
            {
                await activeSend;
            }

            activeSend = null;

            if (aesKey != null)
            {
                CryptographicOperations.ZeroMemory(aesKey);
                aesKey = null;
            }

            stream = null;
            client = null;
            lifetime = null;

            connectButton.Text = "Bağlan";
            connectButton.Enabled = true;

            ipBox.Enabled = true;
            portBox.Enabled = true;
            algorithmBox.Enabled = true;

            Log("[BAĞLANTI] Oturum kapatıldı.");

            if (closing)
            {
                Close();
            }
        }
    }

    private void StopConnection()
    {
        lifetime?.Cancel();
        client?.Close();
    }

    private void SetMessageControls(bool enabled)
    {
        messageBox.Enabled = enabled;
        sendButton.Enabled = enabled;
        pdfButton.Enabled = enabled;
    }

    // Metin veya PDF gönderimini başlatır.
    private void StartSend(bool isFile)
    {
        if (!connected ||
            stream == null ||
            aesKey == null ||
            lifetime == null)
        {
            return;
        }

        if (activeSend is { IsCompleted: false })
        {
            return;
        }

        string content = messageBox.Text;
        string? filePath = null;

        if (isFile)
        {
            using var dialog = new OpenFileDialog
            {
                Filter = "PDF Dosyaları (*.pdf)|*.pdf",
                Title = "Gönderilecek PDF dosyasını seç"
            };

            if (dialog.ShowDialog(this) != DialogResult.OK)
            {
                return;
            }

            filePath = dialog.FileName;
        }
        else if (string.IsNullOrWhiteSpace(content))
        {
            return;
        }

        if (!connected ||
            stream == null ||
            aesKey == null ||
            lifetime == null)
        {
            return;
        }

        SetMessageControls(false);

        activeSend = SendPayloadAsync(
            stream,
            aesKey,
            content,
            filePath,
            lifetime.Token);
    }

    // Veriyi AES ile şifreleyip sunucuya gönderir.
    private async Task SendPayloadAsync(
        NetworkStream networkStream,
        byte[] key,
        string content,
        string? filePath,
        CancellationToken token)
    {
        byte[]? fileBytes = null;
        bool transferStarted = false;

        try
        {
            if (filePath != null && chunkedPdf)
            {
                await foreach (var chunk in PdfTransfer.ReadChunksAsync(
                    filePath, Path.GetFileName(filePath), token))
                {
                    transferStarted = true;
                    await SendEncryptedAsync(networkStream, chunk, key, token);
                }

                Log($"Ben (Şifreli PDF): {Path.GetFileName(filePath)}");
                return;
            }

            RelayPayload payload;

            if (filePath != null)
            {
                if (new FileInfo(filePath).Length > PdfTransfer.MaxSize)
                {
                    throw new InvalidDataException(
                        "PDF en fazla 20 MB olabilir.");
                }

                fileBytes = await File.ReadAllBytesAsync(
                    filePath, token);

                if (fileBytes.Length > PdfTransfer.MaxSize ||
                    !fileBytes.AsSpan().StartsWith("%PDF-"u8))
                {
                    throw new InvalidDataException(
                        "Geçersiz PDF dosyası.");
                }

                payload = new RelayPayload
                {
                    Type = "file",
                    Mode = "secure",
                    FileName = Path.GetFileName(filePath),
                    Content = Convert.ToBase64String(fileBytes)
                };
            }
            else
            {
                payload = new RelayPayload
                {
                    Type = "text",
                    Mode = "secure",
                    Content = content
                };
            }

            await SendEncryptedAsync(networkStream, payload, key, token);

            if (filePath != null)
            {
                Log($"Ben (Şifreli PDF): {payload.FileName}");
            }
            else
            {
                Log($"Ben (Şifreli Metin): {content}");
                messageBox.Clear();
            }

            Log("[AES] Veri şifrelenerek sunucuya gönderildi.");
        }
        catch (OperationCanceledException)
            when (token.IsCancellationRequested)
        {
        }
        catch (Exception ex)
        {
            Log($"[GÖNDERİM HATASI] {ex.Message}");

            if (transferStarted || ex is IOException ||
                ex is SocketException ||
                ex is ObjectDisposedException)
            {
                StopConnection();
            }
        }
        finally
        {
            if (fileBytes != null)
            {
                CryptographicOperations.ZeroMemory(fileBytes);
            }

            SetMessageControls(
                connected && !token.IsCancellationRequested);
        }
    }

    private async Task SendEncryptedAsync(
        NetworkStream networkStream, RelayPayload payload, byte[] key, CancellationToken token)
    {
        SecureRelayPacket packet = await Task.Run(
            () => aesService.Encrypt(payload, key, AesEncryptionService.ClientToServer),
            token);

        await SendAsync(networkStream, packet, token);
    }

    // Gelen şifreli verilerin şifresini çözer.
    private async Task ReceiveAsync(
        NetworkStream networkStream,
        byte[] key,
        CancellationToken token)
    {
        await using var pdfTransfer = new PdfTransfer(
            Path.Combine(AppContext.BaseDirectory, "Downloads"));

        while (!token.IsCancellationRequested)
        {
            SecureRelayPacket packet =
                await ReadAsync<SecureRelayPacket>(
                    networkStream, token);

            RelayPayload payload = await Task.Run(
                () => aesService.Decrypt(
                    packet,
                    key,
                    AesEncryptionService.ServerToClient),
                token);

            if (payload.Mode != "secure")
            {
                throw new InvalidDataException(
                    "Geçersiz haberleşme modu.");
            }

            if (payload.Type == "text")
            {
                Log($"Karşı Taraf (Çözülen Metin): {payload.Content}");
            }
            else if (payload.Type == "file")
            {
                await SaveReceivedPdfAsync(payload, token);
            }
            else if (payload.Type == PdfTransfer.PacketType)
            {
                string? path = await pdfTransfer.AppendAsync(payload, token);
                if (path != null)
                {
                    Log($"[PDF ALINDI] {payload.FileName}");
                    Log($"[KAYDEDİLDİ] {path}");
                }
            }
            else
            {
                throw new InvalidDataException(
                    "Desteklenmeyen paket türü.");
            }
        }
    }

    // Gelen PDF dosyasını istemcide kaydeder.
    private async Task SaveReceivedPdfAsync(
        RelayPayload payload,
        CancellationToken token)
    {
        byte[] bytes = Convert.FromBase64String(
            payload.Content ?? "");

        try
        {
            if (!bytes.AsSpan().StartsWith("%PDF-"u8))
            {
                throw new InvalidDataException(
                    "Geçersiz PDF verisi.");
            }

            string directory = Path.Combine(
                AppContext.BaseDirectory, "Downloads");

            Directory.CreateDirectory(directory);

            string fileName =
                $"gelen_{Guid.NewGuid():N}.pdf";

            string path = Path.Combine(directory, fileName);

            await File.WriteAllBytesAsync(path, bytes, token);

            Log($"[PDF ALINDI] {payload.FileName}");
            Log($"[KAYDEDİLDİ] {path}");
        }
        finally
        {
            CryptographicOperations.ZeroMemory(bytes);
        }
    }

    // RSA, DH, ECC ve KYBER anahtar değişimi.
    private static async Task<(byte[] Key, bool SupportsPdfChunks)> ExchangeKeyAsync(
        NetworkStream networkStream,
        string method,
        CancellationToken token)
    {
        await SendAsync(networkStream, new KeyExchangePacket
        {
            Type = "key-exchange-init",
            Mode = "secure",
            Method = method,
            SupportsPdfChunks = true
        }, token);

        KeyExchangePacket publicPacket =
            await ReadAsync<KeyExchangePacket>(
                networkStream, token, 64 * 1024);

        if (publicPacket.Type != "key-exchange-public" ||
            publicPacket.Mode != "secure" ||
            publicPacket.Method != method)
        {
            throw new InvalidDataException(
                "Açık anahtar paketi geçersiz.");
        }

        byte[] salt = Convert.FromBase64String(
            publicPacket.Salt!);

        if (salt.Length != 32)
        {
            throw new InvalidDataException("Geçersiz salt.");
        }

        byte[]? key = null;

        try
        {
            byte[] response;

            switch (method)
            {
                case "RSA":
                {
                    using RSA rsa = RSA.Create();

                    rsa.ImportFromPem(publicPacket.Content!);

                    key = RandomNumberGenerator.GetBytes(16);

                    response = new RsaKeyExchange()
                        .EncryptKey(key, rsa);

                    break;
                }

                case "DH":
                {
                    var dh = new DhKeyExchange();

                    byte[] serverPublicKey =
                        Convert.FromBase64String(
                            publicPacket.Content!);

                    response = dh.ExportPublicKey();

                    key = dh.DeriveKey(serverPublicKey, salt);

                    break;
                }

                case "ECC":
                {
                    using var ecdh = new EcdhKeyExchange();

                    byte[] serverPublicKey =
                        Convert.FromBase64String(
                            publicPacket.Content!);

                    response = ecdh.ExportPublicKey();

                    byte[] sharedSecret =
                        ecdh.DeriveSharedSecret(serverPublicKey);

                    try
                    {
                        key = new KeyDerivationService()
                            .DeriveKey(sharedSecret, salt);
                    }
                    finally
                    {
                        CryptographicOperations.ZeroMemory(
                            sharedSecret);
                    }

                    break;
                }

                case "KYBER":
                {
                    byte[] serverPublicKey =
                        Convert.FromBase64String(
                            publicPacket.Content!);

                    var result =
                        KyberKeyExchange.Encapsulate(
                            serverPublicKey);

                    response = result.Ciphertext;

                    try
                    {
                        key = new KeyDerivationService()
                            .DeriveKey(
                                result.SharedSecret, salt);
                    }
                    finally
                    {
                        CryptographicOperations.ZeroMemory(
                            result.SharedSecret);
                    }

                    break;
                }

                default:
                    throw new NotSupportedException(method);
            }

            if (key == null || key.Length != 16)
            {
                throw new CryptographicException(
                    "Geçersiz AES anahtarı.");
            }

            string proof = CreateProof(
                key, salt, method, "client");

            await SendAsync(networkStream, new KeyExchangePacket
            {
                Type = "key-exchange-response",
                Mode = "secure",
                Method = method,
                Content = Convert.ToBase64String(response),
                Proof = proof
            }, token);

            KeyExchangePacket ack =
                await ReadAsync<KeyExchangePacket>(
                    networkStream, token, 64 * 1024);

            if (ack.Type != "key-exchange-ack" ||
                ack.Method != method ||
                ack.Mode != "secure" ||
                ack.Content != "OK")
            {
                throw new CryptographicException(
                    "ACK doğrulaması başarısız.");
            }

            byte[] expectedProof =
                Convert.FromBase64String(
                    CreateProof(key, salt, method, "server"));

            byte[] actualProof =
                Convert.FromBase64String(ack.Proof!);

            if (!CryptographicOperations.FixedTimeEquals(
                    expectedProof, actualProof))
            {
                throw new CryptographicException(
                    "Sunucu doğrulaması başarısız.");
            }

            return (key, ack.SupportsPdfChunks);
        }
        catch
        {
            if (key != null)
            {
                CryptographicOperations.ZeroMemory(key);
            }

            throw;
        }
    }

    // Anahtar doğrulama kanıtı oluşturur.
    private static string CreateProof(
        byte[] key,
        byte[] salt,
        string method,
        string role)
    {
        using var hmac = new HMACSHA256(key);

        string message =
            $"key-confirmation/v1:{method}:{role}:" +
            Convert.ToBase64String(salt);

        return Convert.ToBase64String(
            hmac.ComputeHash(
                Encoding.UTF8.GetBytes(message)));
    }

    // TCP üzerinden paket gönderir.
    private static async Task SendAsync<T>(
        NetworkStream networkStream,
        T packet,
        CancellationToken token)
    {
        byte[] data =
            JsonSerializer.SerializeToUtf8Bytes(packet);

        if (data.Length > MaxPacketSize)
        {
            throw new InvalidDataException(
                "Paket boyutu sınırı aşıldı.");
        }

        byte[] length = new byte[4];

        BinaryPrimitives.WriteInt32LittleEndian(
            length, data.Length);

        try
        {
            await networkStream.WriteAsync(length, token);
            await networkStream.WriteAsync(data, token);
        }
        catch
        {
            networkStream.Close();
            throw;
        }
    }

    // TCP üzerinden gelen paketi eksiksiz okur.
    private static async Task<T> ReadAsync<T>(
        NetworkStream networkStream,
        CancellationToken token,
        int maxPacketSize = MaxPacketSize) where T : class
    {
        byte[] lengthBuffer = new byte[4];

        await networkStream.ReadExactlyAsync(
            lengthBuffer, token);

        int length =
            BinaryPrimitives.ReadInt32LittleEndian(
                lengthBuffer);

        if (length <= 0 || length > maxPacketSize)
        {
            throw new InvalidDataException(
                "Geçersiz paket boyutu.");
        }

        byte[] data = new byte[length];

        await networkStream.ReadExactlyAsync(data, token);

        return JsonSerializer.Deserialize<T>(data)
               ?? throw new InvalidDataException(
                   "Paket okunamadı.");
    }

    // Mesajları grafik arayüzde görüntüler.
    private void Log(string message)
    {
        logBox.AppendText(
            $"[{DateTime.Now:HH:mm:ss}] {message}" +
            Environment.NewLine);

        logBox.SelectionStart = logBox.TextLength;
        logBox.ScrollToCaret();
    }
}
