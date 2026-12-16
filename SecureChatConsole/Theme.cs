namespace SecureChatConsole;

public sealed partial class SecureChatForm
{
    private static readonly Color Ink = Color.FromArgb(19, 48, 54);
    private static readonly Color Jade = Color.FromArgb(0, 119, 102);
    private static readonly Color Mist = Color.FromArgb(239, 245, 243);
    private static readonly Color Mint = Color.FromArgb(206, 245, 227);

    private static Label Caption(string text, float size, Color color) => new()
    {
        Text = text, ForeColor = color, AutoSize = false, AutoEllipsis = true,
        Font = new Font("Segoe UI Semibold", size), TextAlign = ContentAlignment.MiddleLeft,
        Dock = DockStyle.Fill, UseMnemonic = false
    };

    private static void Style(Button button, Color background)
    {
        button.FlatStyle = FlatStyle.Flat;
        button.FlatAppearance.BorderSize = 0;
        button.BackColor = background;
        button.ForeColor = Color.White;
        button.Cursor = Cursors.Hand;
        button.Height = 36;
    }
}
