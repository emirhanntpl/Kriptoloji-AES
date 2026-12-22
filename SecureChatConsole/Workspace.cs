namespace SecureChatConsole;

public sealed partial class SecureChatForm
{
    private readonly Button modeButton = new() { Dock = DockStyle.Bottom };
    private readonly Button compareButton = new()
    {
        Text = "&AES Karşılaştır", Dock = DockStyle.Fill,
        AccessibleName = "Manuel AES ve .NET AES çıktılarını karşılaştır"
    };

    private void ShowMode()
    {
        algorithmBox.Enabled = !plain && lifetime == null;
        algorithmBox.Visible = !plain && !connected;
        detail.ForeColor = plain ? Color.Firebrick : Jade;
        modeButton.Text = plain ? "Güvensiz  ·  Mod değiştir" : endToEnd ? "Uçtan uca   ·   Mod değiştir" : "Standart   ·   Mod değiştir";
        Style(modeButton, endToEnd ? Jade : Ink);
        modeButton.Height = 38;
        compareButton.ForeColor = endToEnd ? Jade : Ink;
        modeButton.BackColor = plain ? Color.Firebrick : Paper;
        modeButton.ForeColor = plain ? Color.White : endToEnd ? Jade : Ink;
    }

    private void ChangeMode()
    {
        mode = pendingMode;
        ShowMode();
        ResetThreads();
    }

    private void CreateWorkspace()
    {
        Font = new Font("Segoe UI", 10);
        BackColor = Color.White;
        MinimumSize = new Size(970, 670);
        Size = new Size(1180, 790);
        var left = new Panel { Dock = DockStyle.Left, Width = 350, Padding = new Padding(14, 8, 14, 14) };
        var title = Caption("Sohbetler", 19, Ink);
        title.Dock = DockStyle.Top;
        title.Height = 60;
        var brand = Caption("KriptoChat", 11, Jade);
        brand.Dock = DockStyle.Right;
        brand.Width = 100;
        brand.TextAlign = ContentAlignment.MiddleRight;
        title.Controls.Add(brand);

        var finder = new Panel { Dock = DockStyle.Top, Height = 40, BackColor = Paper, Padding = new Padding(38, 10, 12, 0) };
        Round(finder, 20);
        finder.Paint += (_, e) =>
        {
            using var pen = new Pen(Muted, 1.6f);
            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            e.Graphics.DrawEllipse(pen, 14, 12, 12, 12);
            e.Graphics.DrawLine(pen, 24, 22, 29, 27);
        };
        search.BorderStyle = BorderStyle.None;
        search.BackColor = Paper;
        finder.Controls.Add(search);
        contacts.Padding = new Padding(0, 10, 0, 0);

        var account = new Panel { Dock = DockStyle.Bottom, Height = 218 };
        var settings = new Panel { Dock = DockStyle.Top, Height = 128 };
        var profile = Caption("Bağlantı", 11, Ink);
        profile.Dock = DockStyle.Top;
        profile.Height = 38;
        alias.SetBounds(0, 10, 188, 30);
        algorithmBox.SetBounds(198, 10, 124, 30);
        ipBox.SetBounds(0, 48, 188, 30);
        portBox.SetBounds(198, 48, 124, 30);
        settings.Controls.AddRange([alias, algorithmBox, ipBox, portBox]);
        Style(connectButton, Jade);
        connectButton.SetBounds(0, 84, 322, 38);
        Round(connectButton, 18);
        settings.Controls.Add(connectButton);
        void AccountState()
        {
            account.Height = connected ? 134 : 218;
            settings.Height = connected ? 48 : 128;
            alias.Visible = ipBox.Visible = portBox.Visible = !connected;
            algorithmBox.Visible = !plain && !connected;
            connectButton.Top = connected ? 3 : 84;
            connectButton.BackColor = connected ? Paper : Jade;
            connectButton.ForeColor = connected ? Ink : Color.White;
            profile.Text = connected ? "●  " + alias.Text : "Bağlantı";
            profile.ForeColor = connected ? Jade : Ink;
        }
        connectButton.TextChanged += (_, _) => AccountState();
        account.Controls.AddRange([settings, profile, modeButton]);
        Round(modeButton, 18);
        var tools = new Panel { Dock = DockStyle.Bottom, Height = 46, Padding = new Padding(0, 8, 0, 0) };
        Style(compareButton, Paper);
        Round(compareButton, 18);
        compareButton.Click += (_, _) =>
        {
            using var dialog = new AesComparisonForm { StartPosition = FormStartPosition.CenterParent };
            dialog.ShowDialog(this);
        };
        tools.Controls.Add(compareButton);
        ShowMode();
        left.Controls.AddRange([contacts, finder, title, account, tools]);
        alias.Items.AddRange(IdentityProfile.Names().Order().ToArray());
        if (alias.Items.Count == 1) alias.SelectedIndex = 0;
        else
        {
            do { alias.Text = $"Misafir{Random.Shared.Next(100000, 1000000)}"; }
            while (alias.Items.Contains(alias.Text));
        }
        var modes = new ContextMenuStrip();
        Disposed += (_, _) => modes.Dispose();
        modes.Items.Add("Standart • AES + HMAC", null, (_, _) => SelectMode(ChatMode.Standard));
        modes.Items.Add("Uçtan uca • E2EE", null, (_, _) => SelectMode(ChatMode.EndToEnd));
        var unsafeItem = modes.Items.Add("Güvensiz • Şifresiz (Wireshark)", null, (_, _) => SelectMode(ChatMode.Plain));
        unsafeItem.ForeColor = Color.Firebrick;
        modeButton.Click += (_, _) => modes.Show(modeButton, Point.Empty, ToolStripDropDownDirection.AboveRight);
        void SelectMode(ChatMode next)
        {
            if (mode == next || !modeButton.Enabled) return;
            string warning = next switch
            {
                ChatMode.Plain => "Güvensiz modda mesajlar ve PDF dosyaları şifrelenmez. Ağ trafiğini görenler içeriği okuyabilir veya değiştirebilir. Yalnızca örnek veri kullan.",
                ChatMode.Standard => "Standart modda sunucu mesajları okuyabilir ve PDF dosyalarını kaydeder.",
                _ => "Uçtan uca modda yeni kişilerin kodlarını doğrulaman gerekecek."
            };
            if (MessageBox.Show(this, warning + "\nSohbet geçmişi ve taslaklar temizlenecek. Devam edilsin mi?",
                "Mod değiştir", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2)
                != DialogResult.Yes) return;
            pendingMode = next;
            if (lifetime == null) { ChangeMode(); return; }
            switchPending = true;
            modeButton.Enabled = connectButton.Enabled = false;
            StopConnection();
        }
        search.TextChanged += (_, _) => RefreshList();

        var header = new Panel { Dock = DockStyle.Top, Height = 76, Padding = new Padding(80, 9, 18, 10) };
        header.Paint += (_, e) => Avatar(e.Graphics, new Rectangle(19, 15, 46, 46), current, threads[current].Title);
        heading.TextChanged += (_, _) => header.Invalidate();
        detail.Dock = DockStyle.Bottom;
        detail.Height = 24;
        Style(verifyButton, Jade);
        var action = new Panel { Dock = DockStyle.Right, Width = 155, Padding = new Padding(5, 8, 0, 0) };
        verifyButton.Dock = DockStyle.Fill;
        Round(verifyButton, 15);
        verifyButton.Click += (_, _) => VerifyContact();
        action.Controls.Add(verifyButton);
        header.Controls.AddRange([heading, action, detail]);
        var composer = new TableLayoutPanel { Dock = DockStyle.Bottom, Height = 78, ColumnCount = 3, Padding = new Padding(13, 12, 13, 12), BackColor = Paper };
        composer.RowCount = 1;
        composer.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        composer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 90));
        composer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        composer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 54));
        pdfButton.Text = "＋ PDF";
        Style(pdfButton, Color.White);
        pdfButton.ForeColor = Ink;
        Round(pdfButton, 24);
        Style(sendButton, Green);
        sendButton.Font = new Font("Segoe MDL2 Assets", 16);
        sendButton.Text = "\uE724";
        sendButton.AccessibleName = "Gönder";
        Round(sendButton, 24);
        var field = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Padding = new Padding(18, 12, 18, 0) };
        Round(field, 24);
        messageBox.Font = new Font("Segoe UI", 11);
        messageBox.BorderStyle = BorderStyle.None;
        messageBox.BackColor = Color.White;
        messageBox.PlaceholderText = "Bir mesaj yazın";
        field.Controls.Add(messageBox);
        composer.Controls.AddRange([pdfButton, field, sendButton]);
        var main = new Panel { Dock = DockStyle.Fill, Padding = new Padding(1, 0, 0, 0), BackColor = Color.Gainsboro };
        header.BackColor = Color.White;
        feed.BackgroundImage = Wallpaper();
        Disposed += (_, _) => feed.BackgroundImage?.Dispose();
        main.Controls.AddRange([feed, header, composer]);
        Controls.AddRange([main, left]);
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
