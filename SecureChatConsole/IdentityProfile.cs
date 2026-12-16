using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace SecureChatConsole;

internal sealed class IdentityProfile : IDisposable
{
    private sealed record State(string Name, byte[] PrivateKey, Dictionary<string, string> Contacts);
    private static readonly string DirectoryPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "KriptoChat", "Profiles");
    private readonly string path;
    private readonly FileStream lease;
    private readonly ECDsa identity = ECDsa.Create(ECCurve.NamedCurves.nistP256);
    private Dictionary<string, string> contacts = new();
    public string Name { get; }
    public byte[] PublicKey => identity.ExportSubjectPublicKeyInfo();
    public byte[] Sign(byte[] data) => identity.SignData(data, HashAlgorithmName.SHA256);
    public string? KnownKey(string name) => contacts.GetValueOrDefault(name);

    private static State Read(string path)
    {
        byte[] clear = ProtectedData.Unprotect(File.ReadAllBytes(path), null, DataProtectionScope.CurrentUser);
        try { return JsonSerializer.Deserialize<State>(clear) ?? throw new InvalidDataException(); }
        finally { CryptographicOperations.ZeroMemory(clear); }
    }

    public static IEnumerable<string> Names()
    {
        if (!Directory.Exists(DirectoryPath)) yield break;
        foreach (string file in Directory.EnumerateFiles(DirectoryPath, "*.profile"))
        {
            State state;
            try
            {
                using var available = File.Open(file + ".lock", FileMode.OpenOrCreate, FileAccess.Write, FileShare.None);
                state = Read(file);
            }
            catch (Exception ex) when (ex is CryptographicException or IOException or JsonException) { continue; }
            CryptographicOperations.ZeroMemory(state.PrivateKey);
            yield return state.Name;
        }
    }

    public IdentityProfile(string name)
    {
        Directory.CreateDirectory(DirectoryPath);
        Name = name;
        string id = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(name)));
        path = Path.Combine(DirectoryPath, id + ".profile");
        try { lease = File.Open(path + ".lock", FileMode.OpenOrCreate, FileAccess.Write, FileShare.None); }
        catch (IOException ex) { throw new IOException("Bu profil kullanımda veya kilitli. Başka bir profil seç.", ex); }
        try
        {
            if (!File.Exists(path)) { Save(contacts); return; }
            var state = Read(path);
            try
            {
                if (state.Name != name) throw new InvalidDataException("Profil adı eşleşmedi.");
                identity.ImportPkcs8PrivateKey(state.PrivateKey, out _);
                contacts = state.Contacts;
            }
            finally { CryptographicOperations.ZeroMemory(state.PrivateKey); }
        }
        catch { Dispose(); throw; }
    }

    public void Remember(string name, string key)
    {
        var next = new Dictionary<string, string>(contacts) { [name] = key };
        Save(next);
        contacts = next;
    }

    private void Save(Dictionary<string, string> next)
    {
        byte[] secret = identity.ExportPkcs8PrivateKey();
        try
        {
            byte[] clear = JsonSerializer.SerializeToUtf8Bytes(new State(Name, secret, next));
            try
            {
                byte[] data = ProtectedData.Protect(clear, null, DataProtectionScope.CurrentUser);
                File.WriteAllBytes(path + ".tmp", data);
                File.Move(path + ".tmp", path, true);
            }
            finally { CryptographicOperations.ZeroMemory(clear); }
        }
        finally { CryptographicOperations.ZeroMemory(secret); }
    }

    public void Dispose()
    {
        identity.Dispose();
        lease.Dispose();
    }
}
