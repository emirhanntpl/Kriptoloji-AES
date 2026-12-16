namespace SecureChatConsole;

public sealed partial class SecureChatForm
{
    private void RefreshList()
    {
        contacts.SuspendLayout();
        ClearItems(contacts);
        foreach (var (id, chat) in threads)
        {
            if (!chat.Title.Contains(search.Text, StringComparison.CurrentCultureIgnoreCase)) continue;
            var row = new Button
            {
                Text = chat.Title + (chat.Unread > 0 ? $"   ({chat.Unread})" : "") + Environment.NewLine +
                    (id == "" ? "Aynı moddaki kullanıcılar" : chat.Online ? !endToEnd ? "●  Çevrimiçi" : trusted.Contains(id) ? "✓  Doğrulandı" : "●  Kod bekleniyor" : "Çevrimdışı"),
                TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(9, 0, 0, 0),
                Width = Math.Max(200, contacts.Width - 25), UseMnemonic = false, AutoEllipsis = true
            };
            Style(row, current == id ? Mint : Color.White);
            row.Height = 68;
            row.ForeColor = Ink;
            row.Click += (_, _) =>
            {
                threads[current].Draft = messageBox.Text;
                current = id;
                chat.Unread = 0;
                messageBox.Text = chat.Draft;
                RefreshList();
                RenderFeed();
                messageBox.Focus();
            };
            contacts.Controls.Add(row);
        }
        contacts.ResumeLayout();
        heading.Text = threads[current].Title;
        verifyButton.Visible = endToEnd;
        verifyButton.Enabled = connected && current != "" && threads[current].Online;
        verifyButton.Text = trusted.Contains(current) ? "✓ Doğrulandı" : "Kodu doğrula";
        detail.Text = !connected ? "Bağlantı bekleniyor" : !threads[current].Online ? "Oturum kapandı" :
            !endToEnd ? $"{algorithmBox.Text} · AES + HMAC · Sunucu içeriği okuyabilir" :
            $"{algorithmBox.Text}   /   AES-GCM   ·   Uçtan uca   ·   HMAC (bağlantı)";
        SetMessageControls(connected && threads[current].Online && activeSend is not { IsCompleted: false });
    }
}
