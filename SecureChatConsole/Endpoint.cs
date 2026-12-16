using System.Security.Cryptography;
using System.Text.Json;
using System.Text;
using CryptoKeyExchange;
using ChatServer.Models;

namespace SecureChatConsole;

internal sealed record PublicKeys(byte[] Signing, byte[] Rsa, byte[] Dh, byte[] Ec, byte[] Kyber);
internal sealed record SignedKeys(PublicKeys Keys, byte[] Identity, byte[] Signature);
internal sealed record Header(string Protocol, string From, string To, bool Group, string Method,
    byte[] Material, byte[] Salt, byte[] Nonce);
internal sealed record Envelope(Header Header, byte[] Tag, byte[] Signature);

internal sealed class Endpoint : IDisposable
{
    private readonly RSA rsa = RSA.Create(3072);
    private readonly ECDsa signer = ECDsa.Create(ECCurve.NamedCurves.nistP256);
    private readonly DhKeyExchange dh = new();
    private readonly EcdhKeyExchange ec = new();
    private readonly KyberKeyExchange kyber = KyberKeyExchange.KeyGen();
    private readonly HashSet<string> seen = new();
    public IdentityProfile Profile { get; }
    public string Bundle { get; }

    public Endpoint(string name)
    {
        var keys = new PublicKeys(signer.ExportSubjectPublicKeyInfo(),
            rsa.ExportSubjectPublicKeyInfo(), dh.ExportPublicKey(), ec.ExportPublicKey(), kyber.ExportPublicKey());
        Profile = new IdentityProfile(name);
        Bundle = JsonSerializer.Serialize(new SignedKeys(keys, Profile.PublicKey, Profile.Sign(SignedData(name, keys))));
    }

    private static byte[] SignedData(string name, PublicKeys keys) =>
        JsonSerializer.SerializeToUtf8Bytes(new { Protocol = "KriptoChat/session/v2", Name = name, Keys = keys });

    public static string VerifyIdentity(string name, string bundle)
    {
        var signed = JsonSerializer.Deserialize<SignedKeys>(bundle) ?? throw new InvalidDataException();
        using var verifier = ECDsa.Create();
        verifier.ImportSubjectPublicKeyInfo(signed.Identity, out int read);
        if (read != signed.Identity.Length || verifier.ExportParameters(false).Curve.Oid.Value != ECCurve.NamedCurves.nistP256.Oid.Value ||
            !verifier.VerifyData(SignedData(name, signed.Keys), signed.Signature, HashAlgorithmName.SHA256))
            throw new CryptographicException("Oturum imzası geçersiz.");
        return Convert.ToHexString(SHA256.HashData(signed.Identity));
    }

    public static string Fingerprint(string name, string key) =>
        Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new[] { "KriptoChat/contact/v2", name, key })))[..32];

    private static byte[] SignatureHash(byte[] context, byte[] tag, byte[] data)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        hash.AppendData(context);
        hash.AppendData(tag);
        hash.AppendData(data);
        return hash.GetHashAndReset();
    }

    private static AesGcm Cipher(byte[] secret, Header header, byte[] context)
    {
        try
        {
            Span<byte> key = stackalloc byte[32];
            HKDF.DeriveKey(HashAlgorithmName.SHA256, secret, key, header.Salt, context);
            try { return new AesGcm(key, 16); }
            finally { CryptographicOperations.ZeroMemory(key); }
        }
        finally { CryptographicOperations.ZeroMemory(secret); }
    }

    public RelayPayload Seal(string from, string to, string bundle, string method, bool group,
        string? filename, byte[] data)
    {
        var peer = JsonSerializer.Deserialize<SignedKeys>(bundle)!.Keys;
        byte[] salt = RandomNumberGenerator.GetBytes(32);
        byte[] material = [];
        byte[] secret;
        switch (method)
        {
            case "RSA":
                using (var target = RSA.Create())
                {
                    target.ImportSubjectPublicKeyInfo(peer.Rsa, out _);
                    secret = RandomNumberGenerator.GetBytes(32);
                    material = target.Encrypt(secret, RSAEncryptionPadding.OaepSHA256);
                }
                break;
            case "DH":
                var ephemeral = new DhKeyExchange();
                material = ephemeral.ExportPublicKey();
                secret = ephemeral.DeriveKey(peer.Dh, salt);
                break;
            case "ECC":
                using (var ephemeralEc = new EcdhKeyExchange())
                {
                    material = ephemeralEc.ExportPublicKey();
                    secret = ephemeralEc.DeriveSharedSecret(peer.Ec);
                }
                break;
            case "KYBER":
                (material, secret) = KyberKeyExchange.Encapsulate(peer.Kyber);
                break;
            default: throw new CryptographicException();
        }
        var header = new Header("KC/1", from, to, group, method, material, salt, RandomNumberGenerator.GetBytes(12));
        var context = JsonSerializer.SerializeToUtf8Bytes(header);
        using var cipher = Cipher(secret, header, context);
        // Keep the PDF binary until the outer transport serializes it.
        byte[] name = Encoding.UTF8.GetBytes(filename ?? "");
        byte[] plain = new byte[4 + name.Length + data.Length];
        System.Buffers.Binary.BinaryPrimitives.WriteInt32BigEndian(plain, name.Length);
        name.CopyTo(plain, 4);
        data.CopyTo(plain, 4 + name.Length);
        byte[] encrypted = new byte[plain.Length], tag = new byte[16];
        try { cipher.Encrypt(header.Nonce, plain, encrypted, tag, context); }
        finally { CryptographicOperations.ZeroMemory(plain); }
        byte[] signature = signer.SignHash(SignatureHash(context, tag, encrypted));
        return new RelayPayload { Type = "sealed", Mode = "secure", RecipientId = to, Data = encrypted,
            Content = JsonSerializer.Serialize(new Envelope(header, tag, signature)) };
    }

    public RelayPayload Open(string self, string bundle, RelayPayload packet)
    {
        var peer = JsonSerializer.Deserialize<SignedKeys>(bundle)!.Keys;
        var envelope = JsonSerializer.Deserialize<Envelope>(packet.Content!)!;
        var h = envelope.Header;
        if (h.Protocol != "KC/1" || h.To != self || packet.RecipientId != self || h.From != packet.SenderId ||
            h.Salt.Length != 32 || h.Nonce.Length != 12 || envelope.Tag.Length != 16)
            throw new CryptographicException("Geçersiz oturum.");
        byte[] context = JsonSerializer.SerializeToUtf8Bytes(h);
        byte[] data = packet.Data!;
        using var verify = ECDsa.Create();
        verify.ImportSubjectPublicKeyInfo(peer.Signing, out _);
        if (!verify.VerifyHash(SignatureHash(context, envelope.Tag, data), envelope.Signature))
            throw new CryptographicException("İmza doğrulanamadı.");
        if (!seen.Add(Convert.ToHexString(SHA256.HashData(context))))
            throw new CryptographicException("Tekrarlanan ileti.");
        byte[] secret = h.Method switch
        {
            "RSA" => rsa.Decrypt(h.Material, RSAEncryptionPadding.OaepSHA256),
            "DH" => dh.DeriveKey(h.Material, h.Salt),
            "ECC" => ec.DeriveSharedSecret(h.Material),
            "KYBER" => kyber.Decapsulate(h.Material),
            _ => throw new CryptographicException()
        };
        using var cipher = Cipher(secret, h, context);
        byte[] plain = new byte[data.Length];
        try
        {
            cipher.Decrypt(h.Nonce, data, envelope.Tag, plain, context);
            int n = System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(plain);
            if (n < 0 || n > 1024 || n > plain.Length - 4) throw new InvalidDataException();
            return new RelayPayload
            {
                Type = n == 0 ? "text" : "file", SenderId = h.From, RecipientId = h.Group ? null : self,
                FileName = Encoding.UTF8.GetString(plain, 4, n),
                Content = n == 0 ? Encoding.UTF8.GetString(plain, 4, plain.Length - 4) :
                    Convert.ToBase64String(plain, 4 + n, plain.Length - 4 - n)
            };
        }
        finally { CryptographicOperations.ZeroMemory(plain); }
    }

    public void Dispose() { Profile.Dispose(); rsa.Dispose(); signer.Dispose(); ec.Dispose(); }
}
