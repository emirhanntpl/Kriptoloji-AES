namespace SecureChatConsole;

public sealed partial class SecureChatForm
{
    private void RenderFeed()
    {
        feed.SuspendLayout();
        ClearItems(feed);
        int width = Math.Max(320, feed.ClientSize.Width - 52);
        foreach (var item in threads[current].History)
        {
            var card = new TableLayoutPanel
            {
                AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 1, Padding = new Padding(12, 7, 12, 7),
                BackColor = item.Mine ? Mint : Color.White
            };
            void Line(string value, float size, Color color)
            {
                var label = Caption(value, size, color);
                label.Dock = DockStyle.None;
                label.AutoSize = true;
                label.MaximumSize = new Size(width * 3 / 4 - 32, 0);
                card.Controls.Add(label);
            }
            Line(item.Author, 9, Jade);
            Line(item.Body, 11, Ink);
            Line(item.Time + (item.Mine ? "   ·   Sunucuya gönderildi" : endToEnd ? "   ·   İmza + HMAC doğrulandı" : "   ·   HMAC doğrulandı"), 8, Color.DarkSlateGray);
            if (item.Path != null)
            {
                var link = new LinkLabel { Text = "Klasörde göster", AutoSize = true, LinkColor = Jade };
                link.LinkClicked += (_, _) =>
                {
                    try
                    {
                        System.Diagnostics.Process.Start("explorer.exe", "/select,\"" + item.Path + "\"");
                    }
                    catch (Exception ex) { MessageBox.Show(this, ex.Message); }
                };
                card.Controls.Add(link);
            }
            card.Margin = new Padding(item.Mine ? Math.Max(0, width - card.PreferredSize.Width) : 0, 4, 0, 6);
            feed.Controls.Add(card);
        }
        if (feed.Controls.Count == 0)
        {
            var hint = Caption(connected ? "Henüz mesaj yok. İlk mesajı sen gönder." : "Adını yaz, anahtar değişim yöntemini seç ve bağlan.", 10, Ink);
            hint.Dock = DockStyle.None;
            hint.Size = new Size(width, 55);
            hint.TextAlign = ContentAlignment.MiddleCenter;
            feed.Controls.Add(hint);
        }
        feed.ResumeLayout(true);
        feed.ScrollControlIntoView(feed.Controls[feed.Controls.Count - 1]);
    }
}
