namespace SecureChatConsole;

public sealed partial class SecureChatForm
{
    private void UpdateMembers(ChatServer.Models.RelayPayload packet)
    {
        foreach (var pair in threads) pair.Value.Online = pair.Key == "";
        foreach (var (id, name) in packet.Members!)
        {
            if (id == packet.RecipientId) continue;
            threads.TryAdd(id, new ThreadView($"{name}  ·  {id[..6]}"));
            threads[id].Online = true;
        }
        RefreshList();
    }

    private void Append(string id, string author, string body, bool mine, string? path = null)
    {
        if (!threads.TryGetValue(id, out var chat))
            threads[id] = chat = new ThreadView(author);
        chat.History.Enqueue(new Entry(author, body, mine, DateTime.Now.ToString("HH:mm"), path));
        if (chat.History.Count > 100) chat.History.Dequeue();
        if (id == current) RenderFeed();
        else { chat.Unread++; RefreshList(); }
    }

    private void ResetThreads()
    {
        threads.Clear();
        current = "";
        threads.Add("", new ThreadView("Genel sohbet"));
        messageBox.Clear();
        search.Clear();
        RefreshList();
        RenderFeed();
    }
}
