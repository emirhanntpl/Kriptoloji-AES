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
                if (size == 11) label.Font = messageBox.Font;
                if (size == 8) label.Anchor = AnchorStyles.Right;
                label.Dock = DockStyle.None;
                label.AutoSize = true;
                label.MaximumSize = new Size(width * 3 / 4 - 32, 0);
                card.Controls.Add(label);
            }
            if (!item.Mine && current == "") Line(item.Author, 9, Jade);
            Round(card, 12);
            Line(item.Body, 11, Ink);
            Line(item.Time + (plain ? "   ·   Şifresiz" : item.Mine ? "   ·   Sunucuya gönderildi" : endToEnd ? "   ·   İmza + HMAC doğrulandı" : "   ·   HMAC doğrulandı"), 8, Color.DarkSlateGray);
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
            bool alone = current == "" && !threads.Any(pair => pair.Key != "" && pair.Value.Online);
            string text = !connected ? "Sohbete başlamak için soldan profilini seç ve bağlan." :
                alone ? "Diğer kullanıcılar bağlandığında burada sohbet edebilirsin." :
                endToEnd && current != "" && !trusted.Contains(current) ? "Mesajlaşmak için önce kimlik kodunu doğrula." :
                "Henüz mesaj yok. İlk mesajı sen gönder.";
            var hint = Caption(text, 10, Ink);
            hint.Padding = new Padding(14, 0, 14, 0);
            hint.BackColor = Color.FromArgb(255, 249, 218);
            Round(hint, 14);
            hint.Dock = DockStyle.None;
            hint.Size = new Size(Math.Min(width, 465), 56);
            hint.Margin = new Padding((width - hint.Width) / 2, 16, 0, 0);
            hint.TextAlign = ContentAlignment.MiddleCenter;
            feed.Controls.Add(hint);
        }
        feed.ResumeLayout(true);
        feed.ScrollControlIntoView(feed.Controls[feed.Controls.Count - 1]);
    }
}
