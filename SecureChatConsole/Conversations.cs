namespace SecureChatConsole;

public sealed partial class SecureChatForm
{
    private sealed record Entry(string Author, string Body, bool Mine, string Time, string? Path);
    private sealed class ThreadView(string title)
    {
        public string Title = title;
        public bool Online = true;
        public long Activity;
        public int Unread;
        public string Draft = "";
        public readonly Queue<Entry> History = new();
    }

    private readonly Dictionary<string, ThreadView> threads = new() { [""] = new("Genel sohbet") };
    private string current = "";
    private readonly ComboBox alias = new() { MaxLength = 24, DropDownStyle = ComboBoxStyle.DropDown, Width = 152 };
    private readonly Label heading = Caption("Genel sohbet", 14, Ink);
    private readonly Label detail = Caption("Bağlantı bekleniyor", 9, Jade);
    private readonly FlowLayoutPanel contacts = new() { Dock = DockStyle.Fill, AutoScroll = true, WrapContents = false, FlowDirection = FlowDirection.TopDown };
    private readonly TextBox search = new() { PlaceholderText = "Sohbetlerde ara", Dock = DockStyle.Top };
    private readonly FlowLayoutPanel feed = new() { Dock = DockStyle.Fill, AutoScroll = true, WrapContents = false, FlowDirection = FlowDirection.TopDown, BackColor = Mist, Padding = new Padding(12) };

    private static void ClearItems(Control parent)
    {
        while (parent.Controls.Count > 0) parent.Controls[0].Dispose();
    }
}
