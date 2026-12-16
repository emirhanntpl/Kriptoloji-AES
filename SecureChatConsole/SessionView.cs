namespace SecureChatConsole;

public sealed partial class SecureChatForm
{
    private void UpdateMembers(ChatServer.Models.RelayPayload packet)
    {
        if (packet.RecipientId == null || (self != "" && self != packet.RecipientId) ||
            packet.Bundles?[packet.RecipientId] != (endpoint?.Bundle ?? "") || packet.Members?[packet.RecipientId] != alias.Text.Trim())
            throw new InvalidDataException("Oturum anahtarı eşleşmedi.");
        self = packet.RecipientId;
        foreach (var pair in threads) pair.Value.Online = pair.Key == "";
        foreach (var (id, name) in packet.Members!)
        {
            var identity = (name, packet.Bundles[id]);
            if (!Guid.TryParseExact(id, "D", out _) || (peers.TryGetValue(id, out var old) && old != identity))
                throw new InvalidDataException("Kişinin oturum bilgisi değişti.");
            peers[id] = identity;
            if (endToEnd) CheckIdentity(id);
            if (id == packet.RecipientId) continue;
            threads.TryAdd(id, new ThreadView($"{name}  ·  {id[..6]}"));
            threads[id].Online = true;
        }
        if (threads[current].History.Count == 0) RenderFeed();
        RefreshList();
    }

    private void Append(string id, string author, string body, bool mine, string? path = null)
    {
        if (!threads.TryGetValue(id, out var chat))
            threads[id] = chat = new ThreadView(author);
        chat.History.Enqueue(new Entry(author, body, mine, DateTime.Now.ToString("HH:mm"), path));
        if (chat.History.Count > 100) chat.History.Dequeue();
        chat.Activity = Environment.TickCount64;
        if (id == current)
        {
            RenderFeed();
            RefreshList();
        }
        else { chat.Unread++; RefreshList(); }
    }

    private void ResetThreads()
    {
        verifiedKeys.Clear();
        changed.Clear();
        peers.Clear();
        trusted.Clear();
        self = "";
        threads.Clear();
        current = "";
        threads.Add("", new ThreadView("Genel sohbet"));
        messageBox.Clear();
        search.Clear();
        RefreshList();
        RenderFeed();
    }
}
