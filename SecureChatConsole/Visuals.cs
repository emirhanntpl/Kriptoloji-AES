using System.Drawing.Drawing2D;

namespace SecureChatConsole;

public sealed partial class SecureChatForm
{
    private static readonly Color Muted = Color.FromArgb(85, 103, 111);
    private static readonly Color Paper = Color.FromArgb(241, 244, 246);
    private static readonly Color Green = Color.FromArgb(0, 137, 105);
    private static readonly Color[] Palette = [Jade, Color.SteelBlue, Color.IndianRed, Color.DarkCyan, Color.SlateBlue];

    private static void Round(Control view, int radius)
    {
        void Apply()
        {
            int d = Math.Min(radius * 2, Math.Min(view.Width, view.Height));
            if (d < 2) return;
            using var path = new GraphicsPath();
            path.AddArc(0, 0, d, d, 180, 90);
            path.AddArc(view.Width - d, 0, d, d, 270, 90);
            path.AddArc(view.Width - d, view.Height - d, d, d, 0, 90);
            path.AddArc(0, view.Height - d, d, d, 90, 90);
            path.CloseFigure();
            view.Region = new Region(path);
        }
        view.SizeChanged += (_, _) => Apply();
        Apply();
    }

    private static void Avatar(Graphics g, Rectangle area, string id, string name)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var color = id == "" ? Jade : Palette[(int)((uint)id.GetHashCode() % Palette.Length)];
        using var fill = new SolidBrush(color);
        g.FillEllipse(fill, area);
        using var font = new Font(id == "" ? "Segoe MDL2 Assets" : "Segoe UI Semibold", 15);
        TextRenderer.DrawText(g, id == "" ? "\uE716" : name[..1].ToUpper(), font, area, Color.White,
            TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPadding);
    }

    private sealed class ConversationButton : Button
    {
        public string Id = "", Title = "", Preview = "", Time = "";
        public int Unread;
        public bool Alert;
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var g = e.Graphics;
            Avatar(g, new Rectangle(10, 14, 44, 44), Id, Title);
            const TextFormatFlags flags = TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter |
                TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding;
            using var title = new Font("Segoe UI Semibold", 11);
            using var small = new Font("Segoe UI", 9);
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            TextRenderer.DrawText(g, Title, title, new Rectangle(66, 10, Width - 122, 25), Ink, flags);
            TextRenderer.DrawText(g, Preview, small, new Rectangle(66, 36, Width - (Unread > 0 ? 107 : 78), 23),
                Alert ? Color.Firebrick : Muted, flags);
            TextRenderer.DrawText(g, Time, small, new Rectangle(Width - 57, 12, 46, 22),
                Unread > 0 ? Jade : Muted, flags | TextFormatFlags.Right);
            if (Unread > 0)
            {
                var badge = new Rectangle(Width - 35, 37, 23, 23);
                using var brush = new SolidBrush(Green);
                g.FillEllipse(brush, badge);
                TextRenderer.DrawText(g, Unread > 99 ? "99+" : Unread.ToString(), small, badge,
                    Color.White, flags | TextFormatFlags.HorizontalCenter);
            }
        }
    }

    private static Bitmap Wallpaper()
    {
        var tile = new Bitmap(256, 224);
        using var g = Graphics.FromImage(tile);
        g.Clear(Color.FromArgb(241, 236, 228));
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var ink = new SolidBrush(Color.FromArgb(23, 114, 99, 80));
        using var font = new Font("Segoe MDL2 Assets", 15);
        string[] icons = ["\uE715", "\uE734", "\uE722", "\uE8BD", "\uE719", "\uE774", "\uE8F2", "\uE753"];
        var rng = new Random(33);
        for (int y = 0; y < 4; y++)
        for (int x = 0; x < 4; x++)
        {
            g.ResetTransform();
            g.TranslateTransform(23 + x * 64 + y % 2 * 16, 28 + y * 56);
            g.RotateTransform(rng.Next(-26, 26));
            g.DrawString(icons[(x + y * 3) % icons.Length], font, ink, -14, -13);
            g.FillEllipse(ink, 19, 12, 4, 4);
        }
        return tile;
    }
}
