namespace SecureChatConsole;

public sealed partial class SecureChatForm
{
    private void RefreshList()
    {
        contacts.SuspendLayout();
        ClearItems(contacts);
        foreach (var (id, chat) in threads.OrderByDescending(p => p.Key == "").ThenByDescending(p => p.Value.Online).ThenByDescending(p => p.Value.Activity))
        {
            if (!chat.Title.Contains(search.Text, StringComparison.CurrentCultureIgnoreCase)) continue;
            string status = id == "" ? "Aynı moddaki kullanıcılar" :
                !chat.Online ? "Çevrimdışı" :
                !endToEnd ? "●  Çevrimiçi" :
                !verifiedKeys.ContainsKey(id) ? "İmza geçersiz" :
                changed.Contains(id) ? "⚠ Kimlik değişti" :
                trusted.Contains(id) ? "✓  Doğrulandı" : "●  Kod bekleniyor";
            var last = chat.History.LastOrDefault();
            bool alert = changed.Contains(id) || (endToEnd && id != "" && !verifiedKeys.ContainsKey(id));
            string preview = status;
            if (connected && chat.Online && !alert)
            {
                if (id != current && chat.Draft.Length > 0) preview = "Taslak: " + chat.Draft;
                else if (last != null && (id == "" || !endToEnd || trusted.Contains(id)))
                    preview = (last.Mine ? "Siz: " : id == "" ? last.Author + ": " : "") + last.Body;
            }
            var row = new ConversationButton
            {
                Id = id, Title = chat.Title, Preview = preview, Alert = alert,
                Time = last?.Time ?? "", Unread = chat.Unread, AccessibleName = chat.Title + ", " + status,
                Width = Math.Max(200, contacts.ClientSize.Width - 18), Margin = new Padding(0, 1, 0, 1)
            };
            Style(row, current == id ? Color.FromArgb(224, 244, 235) : Color.White);
            row.FlatAppearance.MouseOverBackColor = Paper;
            row.Height = 72;
            Round(row, 14);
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
        if (contacts.Controls.Count == 0)
        {
            var empty = Caption("Eşleşen sohbet yok", 10, Muted);
            empty.Dock = DockStyle.None;
            empty.Size = new Size(270, 44);
            contacts.Controls.Add(empty);
        }
        contacts.ResumeLayout();
        heading.Text = threads[current].Title;
        verifyButton.Visible = endToEnd && current != "" && connected;
        verifyButton.Enabled = connected && verifiedKeys.ContainsKey(current) && current != "" && threads[current].Online;
        verifyButton.Text = trusted.Contains(current) ? "✓ Doğrulandı" : "Kodu doğrula";
        detail.Text = !connected ? "Bağlantı bekleniyor" : !threads[current].Online ? "Oturum kapandı" :
            changed.Contains(current) ? "Kimlik değişti. Yeniden doğrulama gerekli." :
            plain ? "GÜVENSİZ  ·  Metin ve PDF açık gönderilir. Bütünlük denetimi yok." :
            !endToEnd ? $"{algorithmBox.Text} · AES + HMAC · Sunucu içeriği okuyabilir" :
            $"{algorithmBox.Text}   /   AES-GCM   ·   Uçtan uca   ·   HMAC (bağlantı)";
        SetMessageControls(connected && threads[current].Online && activeSend is not { IsCompleted: false });
    }
}
