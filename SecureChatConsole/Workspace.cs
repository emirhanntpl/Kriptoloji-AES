namespace SecureChatConsole;

public sealed partial class SecureChatForm
{
    private readonly Button modeButton = new() { Dock = DockStyle.Bottom };

    private void ShowMode()
    {
        modeButton.Text = endToEnd ? "Uçtan uca   ·   Mod değiştir" : "Standart   ·   Mod değiştir";
        Style(modeButton, endToEnd ? Jade : Ink);
        modeButton.Height = 48;
    }

    private void ChangeMode()
    {
        endToEnd = !endToEnd;
        ShowMode();
        ResetThreads();
    }

    private void CreateWorkspace()
    {
        Font = new Font("Segoe UI", 10);
        BackColor = Color.White;
        MinimumSize = new Size(980, 620);
        Size = new Size(1140, 760);
        var top = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 72, BackColor = Ink, Padding = new Padding(15, 16, 0, 0), WrapContents = false, AutoScroll = true };
        var brand = Caption("◈   KriptoChat", 15, Color.White);
        brand.Dock = DockStyle.None;
        brand.Size = new Size(185, 36);
        Style(connectButton, Jade);
        connectButton.Width = 148;
        alias.Items.AddRange(IdentityProfile.Names().Order().ToArray());
        if (alias.Items.Count == 1) alias.SelectedIndex = 0;
        else
        {
            do { alias.Text = $"Misafir{Random.Shared.Next(100000, 1000000)}"; }
            while (alias.Items.Contains(alias.Text));
        }
        top.Controls.AddRange([brand, alias, ipBox, portBox, algorithmBox, connectButton]);

        var left = new Panel { Dock = DockStyle.Left, Width = 280, Padding = new Padding(12) };
        var title = Caption("Sohbetler", 16, Ink);
        title.Dock = DockStyle.Top;
        title.Height = 52;
        ShowMode();
        left.Controls.AddRange([contacts, search, title, modeButton]);
        modeButton.Click += (_, _) =>
        {
            string warning = endToEnd
                ? "Standart modda sunucu mesajları okuyabilir ve PDF dosyalarını kaydeder."
                : "Uçtan uca modda kişilerin kodlarını doğrulaman gerekecek.";
            if (MessageBox.Show(this, warning + "\nSohbet geçmişi ve taslaklar temizlenecek. Devam edilsin mi?",
                "Mod değiştir", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2)
                != DialogResult.Yes) return;
            if (lifetime == null) { ChangeMode(); return; }
            switchPending = true;
            modeButton.Enabled = connectButton.Enabled = false;
            StopConnection();
        };
        search.TextChanged += (_, _) => RefreshList();

        var header = new Panel { Dock = DockStyle.Top, Height = 82, Padding = new Padding(20, 8, 10, 10) };
        detail.Dock = DockStyle.Bottom;
        detail.Height = 26;
        Style(verifyButton, Jade);
        verifyButton.Click += (_, _) => VerifyContact();
        header.Controls.AddRange([heading, verifyButton, detail]);
        var composer = new TableLayoutPanel { Dock = DockStyle.Bottom, Height = 72, ColumnCount = 3, Padding = new Padding(12) };
        composer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 110));
        composer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        composer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 115));
        pdfButton.Text = "+  PDF";
        Style(pdfButton, Ink);
        Style(sendButton, Jade);
        messageBox.PlaceholderText = "Mesaj yaz…";
        messageBox.Margin = new Padding(10, 10, 10, 0);
        composer.Controls.AddRange([pdfButton, messageBox, sendButton]);
        var main = new Panel { Dock = DockStyle.Fill };
        main.Controls.AddRange([feed, header, composer]);
        Controls.AddRange([main, left, top]);
        ipBox.AccessibleName = "Sunucu adresi";
        portBox.AccessibleName = "Sunucu portu";
        algorithmBox.AccessibleName = "Anahtar değişim yöntemi";
        alias.AccessibleName = "Kayıtlı profil seç veya yeni ad yaz";
        messageBox.AccessibleName = "Mesaj";
        feed.SizeChanged += (_, _) =>
        {
            if (Visible && WindowState != FormWindowState.Minimized) RenderFeed();
        };
        Shown += (_, _) => ResetThreads();
    }
}
