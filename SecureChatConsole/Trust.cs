namespace SecureChatConsole;

public sealed partial class SecureChatForm
{
    private Endpoint? endpoint;
    private string self = "";
    private readonly Dictionary<string, (string Name, string Bundle)> peers = new();
    private readonly HashSet<string> trusted = new();
    private readonly Button verifyButton = new() { Dock = DockStyle.Right, Width = 150, Text = "Kodu doğrula" };

    private readonly Dictionary<string, string> verifiedKeys = new();
    private readonly HashSet<string> changed = new();
    private string Code(string id) => Endpoint.Fingerprint(peers[id].Name, verifiedKeys[id]);

    private void CheckIdentity(string id)
    {
        var peer = peers[id];
        if (!verifiedKeys.TryGetValue(id, out var key))
        {
            try { verifiedKeys[id] = key = Endpoint.VerifyIdentity(peer.Name, peer.Bundle); }
            catch (Exception ex) when (ex is System.Security.Cryptography.CryptographicException or
                System.Text.Json.JsonException or ArgumentException or InvalidDataException)
            {
                return; // Unsigned or malformed bundles cannot be approved by entering a code.
            }
        }
        if (id == self) return;
        string? known = endpoint!.Profile.KnownKey(peer.Name);
        trusted.Remove(id);
        changed.Remove(id);
        if (known == key) trusted.Add(id);
        else if (known != null) changed.Add(id);
    }

    private void RememberContact(string id)
    {
        var name = peers[id].Name;
        endpoint!.Profile.Remember(name, verifiedKeys[id]);
        foreach (var pair in peers)
            if (pair.Value.Name == name) CheckIdentity(pair.Key);
    }

    private void VerifyContact()
    {
        string id = current;
        if (!connected || self == "" || id == "" || !threads[id].Online)
        {
            MessageBox.Show(this, "Önce soldan çevrimiçi bir kişi seç.");
            return;
        }
        if (!verifiedKeys.ContainsKey(id)) return;
        if (changed.Contains(id) && MessageBox.Show(this,
            "Bu kişinin kimlik anahtarı değişti. Yeni kodu güvenilir bir kanaldan karşılaştırmadan onaylama. Devam edilsin mi?",
            "Kimlik değişti", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2)
            != DialogResult.Yes) return;
        using var dialog = new Form { Text = threads[id].Title, ClientSize = new Size(500, 230),
            StartPosition = FormStartPosition.CenterParent, Font = Font };
        var own = new TextBox { ReadOnly = true, Text = Code(self), Bounds = new Rectangle(20, 50, 450, 32) };
        var other = new TextBox { PlaceholderText = "Karşı tarafın 32 haneli kodu", Bounds = new Rectangle(20, 130, 450, 32) };
        var ok = new Button { Text = "Doğrula", Bounds = new Rectangle(320, 175, 150, 38), DialogResult = DialogResult.OK };
        Style(ok, Jade);
        dialog.Controls.AddRange([own, other, ok,
            new Label { Text = "Kendi kodunu yüz yüze veya güvenilir bir kanaldan paylaş.", Bounds = new Rectangle(20, 15, 460, 30) },
            new Label { Text = "Karşı tarafın kendi ekranındaki kodunu gir.", Bounds = new Rectangle(20, 95, 460, 30) }]);
        dialog.AcceptButton = ok;
        if (dialog.ShowDialog(this) != DialogResult.OK || !connected || !threads.TryGetValue(id, out var chat) || !chat.Online) return;
        if (!string.Equals(other.Text.Trim(), Code(id), StringComparison.OrdinalIgnoreCase))
        {
            MessageBox.Show(this, "Kod eşleşmedi. Kişinin kimliğini kontrol et.");
            return;
        }
        try { RememberContact(id); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.Cryptography.CryptographicException)
        {
            MessageBox.Show(this, "Doğrulama kaydedilemedi. " + ex.Message);
            return;
        }
        RefreshList();
        RenderFeed();
    }

    private string[] GetTargets()
    {
        string[] ids = current == "" ? threads.Where(x => x.Key != "" && x.Value.Online)
            .Select(x => x.Key).ToArray() : [current];
        if (ids.Length == 0) throw new InvalidOperationException("Çevrimiçi başka kullanıcı yok.");
        if (ids.Any(id => !trusted.Contains(id)))
            throw new InvalidOperationException("Göndermek için her çevrimiçi alıcının kodunu doğrula.");
        return ids;
    }
}
