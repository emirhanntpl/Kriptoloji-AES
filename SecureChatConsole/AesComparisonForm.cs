using System.Security.Cryptography;
using System.Text;
using CryptoKeyExchange.Algorithms;

namespace SecureChatConsole;

public sealed partial class SecureChatForm
{
    // Pencere kendi deneme girdilerini kullanır. Sohbet oturumuna ihtiyaç duymaz.
    internal sealed class AesComparisonForm : Form
    {
        private const int MaxInputBytes = 64;
        private enum Example { Single, Short, Repeated, Fips, Custom }

        private readonly ComboBox example = Choices("Tek blok", "Kısa metin", "Tekrarlı bloklar", "NIST FIPS 197", "Özel giriş");
        private readonly ComboBox mode = Choices("ECB", "CBC", "CTR");
        private readonly ComboBox padding = Choices("Yok", "PKCS#7");
        private readonly TextBox input = new() { AccessibleName = "Deneme metni" };
        private readonly TextBox key = new() { AccessibleName = "Deneme anahtarı" };
        private readonly TextBox vector = new() { ReadOnly = true, TabStop = false };
        private readonly Button renew = new();
        private readonly Label inputLabel = Caption("", 10, Ink);
        private readonly Label keyLabel = Caption("", 10, Ink);
        private readonly Label vectorLabel = Caption("", 10, Ink);
        private readonly Label verdict = Caption("", 12, Jade);
        private readonly Label hint = new() { Dock = DockStyle.Fill, ForeColor = Ink, UseMnemonic = false };
        private readonly OutputColumn manual = new("Kütüphanesiz", "ManualAes128");
        private readonly OutputColumn library = new("Kütüphaneli", ".NET  ·  Aes.Create()");
        private byte[]? sharedVector;
        private int blockPaddingIndex;
        private bool loading;

        private AesComparisonMode Mode => (AesComparisonMode)mode.SelectedIndex;
        private bool IsFips => example.SelectedIndex == (int)Example.Fips;

        public AesComparisonForm()
        {
            Text = "KriptoChat  ·  AES Karşılaştır";
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleDimensions = new SizeF(96, 96);
            AutoScaleMode = AutoScaleMode.Dpi;
            Font = new Font("Segoe UI", 10);
            BackColor = Color.White;
            ForeColor = Ink;
            ClientSize = new Size(910, 592);
            MinimumSize = new Size(850, 615);
            Padding = new Padding(20, 18, 20, 15);

            var title = Caption("AES-128 karşılaştırması", 18, Ink);
            title.Dock = DockStyle.Top;
            title.Height = 36;
            var intro = new Panel { Dock = DockStyle.Fill };
            intro.Controls.AddRange([Caption("Yalnızca deneme verisi kullanın. Girdiler sohbete gönderilmez.", 9, Muted), title]);

            Style(renew, Mist);
            renew.ForeColor = Jade;
            renew.Dock = DockStyle.Fill;
            renew.Margin = new Padding(8, 25, 4, 10);
            Round(renew, 14);
            var status = new Panel { Dock = DockStyle.Fill, Padding = new Padding(16, 7, 16, 7), Margin = new Padding(4, 8, 4, 5) };
            Round(status, 14);
            verdict.Dock = DockStyle.Top;
            verdict.Height = 30;
            verdict.AccessibleRole = AccessibleRole.StatusBar;
            status.Controls.AddRange([hint, verdict]);

            var close = new Button { Text = "&Kapat", DialogResult = DialogResult.Cancel, Dock = DockStyle.Fill };
            Style(close, Jade);
            Round(close, 17);
            CancelButton = close;
            close.Click += (_, _) => Close();

            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 6 };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            foreach (int height in new[] { 74, 68, 73, 0, 94, 48 })
                layout.RowStyles.Add(height == 0 ? new RowStyle(SizeType.Percent, 100) : new RowStyle(SizeType.Absolute, height));

            layout.Controls.Add(Row((69, intro), (31, Field(Caption("Örnek", 10, Ink), example))), 0, 0);
            layout.Controls.Add(Row((50, Field(inputLabel, input)), (50, Field(keyLabel, key))), 0, 1);
            layout.Controls.Add(Row((16, Field(Caption("Mod", 10, Ink), mode)),
                (16, Field(Caption("Dolgu", 10, Ink), padding)), (52, Field(vectorLabel, vector)), (16, renew)), 0, 2);
            layout.Controls.Add(Row((50, manual), (50, library)), 0, 3);
            layout.Controls.Add(status, 0, 4);
            layout.Controls.Add(Row((84, Caption("Her satır en fazla 16 baytlık şifreli veriyi onaltılı biçimde gösterir.", 9, Muted)), (16, close)), 0, 5);
            Controls.Add(layout);

            example.SelectedIndexChanged += (_, _) => LoadExample();
            input.TextChanged += (_, _) => InputChanged();
            key.TextChanged += (_, _) => InputChanged();
            mode.SelectedIndexChanged += (_, _) => ChangeMode();
            padding.SelectedIndexChanged += (_, _) =>
            {
                if (loading) return;
                blockPaddingIndex = padding.SelectedIndex;
                RefreshResults();
            };
            renew.Click += (_, _) => RenewVector();
            example.SelectedIndex = (int)Example.Single;
        }

        private void LoadExample()
        {
            if (loading) return;
            loading = true;
            var selected = (Example)example.SelectedIndex;
            input.ReadOnly = key.ReadOnly = IsFips;
            mode.Enabled = !IsFips;
            input.Text = selected switch
            {
                Example.Fips => AesComparison.FipsPlainHex,
                Example.Short => "Merhaba",
                Example.Repeated => AesComparison.RepeatedText,
                Example.Custom => "",
                _ => AesComparison.DemoText
            };
            key.Text = IsFips ? AesComparison.FipsKeyHex : AesComparison.DemoKey;
            mode.SelectedIndex = (int)AesComparisonMode.Ecb;
            blockPaddingIndex = selected is Example.Short or Example.Custom ? 1 : 0;
            loading = false;
            ChangeMode();
            if (selected == Example.Custom) input.Focus();
        }

        private void InputChanged()
        {
            if (loading) return;
            loading = true;
            example.SelectedIndex = (int)Example.Custom;
            loading = false;
            RenewVector();
        }

        private void ChangeMode()
        {
            if (loading) return;
            bool ctr = Mode == AesComparisonMode.Ctr;
            padding.Enabled = !IsFips && !ctr;
            loading = true;
            padding.SelectedIndex = ctr ? 0 : blockPaddingIndex;
            loading = false;
            vectorLabel.Text = ctr ? "Ortak nonce  ·  12 bayt" : Mode == AesComparisonMode.Cbc ? "Ortak IV  ·  16 bayt" : "Başlangıç vektörü";
            vector.AccessibleName = vectorLabel.Text;
            renew.Text = ctr ? "Yeni nonce" : "Yeni IV";
            renew.Visible = Mode != AesComparisonMode.Ecb;
            RenewVector();
        }

        // Yalnızca dolgu seçimi değiştiğinde CBC için aynı IV ile karşılaştırmaya devam et.
        private void RenewVector()
        {
            sharedVector = Mode switch
            {
                AesComparisonMode.Cbc => RandomNumberGenerator.GetBytes(16),
                AesComparisonMode.Ctr => RandomNumberGenerator.GetBytes(12),
                _ => null
            };
            vector.Text = sharedVector == null ? "ECB modunda IV kullanılmaz" : Convert.ToHexString(sharedVector);
            RefreshResults();
        }

        private void RefreshResults()
        {
            if (loading) return;
            var pad = padding.SelectedIndex == 1 ? PaddingMode.PKCS7 : PaddingMode.None;
            byte[] plain = IsFips ? Convert.FromHexString(input.Text) : Encoding.UTF8.GetBytes(input.Text);
            byte[] testKey = IsFips ? Convert.FromHexString(key.Text) : Encoding.UTF8.GetBytes(key.Text);
            string encoding = IsFips ? "HEX" : "UTF-8";
            inputLabel.Text = $"Metin ({encoding})  ·  {plain.Length} bayt";
            keyLabel.Text = $"Deneme anahtarı ({encoding})  ·  {testKey.Length} bayt";
            try
            {
                if (testKey.Length != 16)
                    ShowError("Deneme anahtarı UTF-8 biçiminde tam 16 bayt olmalı. Bazı harfler birden fazla bayt tutar.");
                else if (plain.Length is 0 or > MaxInputBytes)
                    ShowError($"Karşılaştırmak için 1 ile {MaxInputBytes} bayt arasında bir metin girin.");
                else if (Mode != AesComparisonMode.Ctr && pad == PaddingMode.None && plain.Length % 16 != 0)
                    ShowError("Dolgu yokken metin uzunluğu 16 baytın katı olmalı. PKCS#7 seçebilir veya metni değiştirebilirsiniz.");
                else
                {
                    var result = AesComparison.Compare(plain, testKey, Mode, pad, sharedVector);
                    manual.SetOutput(result.Manual);
                    library.SetOutput(result.Library);
                    bool verified = result.Matches && (!IsFips || Convert.ToHexString(result.Manual) == AesComparison.FipsExpectedHex);
                    string summary = IsFips ? "NIST FIPS 197 doğrulandı" : $"Çıktılar eşleşti  ·  {result.Manual.Length} bayt";
                    ShowStatus(verified ? summary : "Doğrulama başarısız", Explain(plain, pad), verified);
                }
            }
            catch (CryptographicException)
            {
                ShowError("AES işlemi tamamlanamadı. Örneği yeniden seçin.");
            }
            finally
            {
                CryptographicOperations.ZeroMemory(testKey);
                CryptographicOperations.ZeroMemory(plain);
            }
        }

        private string Explain(byte[] plain, PaddingMode pad)
        {
            if (IsFips) return $"İki uygulama için de beklenen çıktı  ·  {AesComparison.FipsExpectedHex}";
            if (Mode == AesComparisonMode.Ctr)
                return "CTR dolgu eklemez. Aynı nonce ve sayaç bloklarını solda manuel AES, sağda .NET AES şifreler.";
            string extra = pad == PaddingMode.PKCS7
                ? $"PKCS#7, {plain.Length} baytlık girdiye {16 - plain.Length % 16} bayt dolgu ekledi."
                : "Dolgu eklenmedi.";
            if (Mode == AesComparisonMode.Cbc)
                return $"{extra} CBC’de ilk blok IV ile işlenir. Yeni IV seçerek çıktının değişimini görebilirsiniz.";
            if (plain.Length >= 32 && plain.AsSpan(0, 16).SequenceEqual(plain.AsSpan(16, 16)))
                return $"{extra} ECB her bloğu ayrı işler. İlk iki girdi bloğu aynı olduğundan çıktıları da aynıdır.";
            return $"{extra} ECB her 16 baytlık bloğu bağımsız şifreler.";
        }

        private void ShowError(string message)
        {
            manual.SetOutput([]);
            library.SetOutput([]);
            ShowStatus("Girdileri kontrol edin", message, false);
        }

        private void ShowStatus(string title, string message, bool success)
        {
            verdict.Parent!.BackColor = success ? Mint : Color.MistyRose;
            verdict.ForeColor = success ? Jade : Color.Firebrick;
            verdict.Text = title;
            hint.Text = message;
        }

        private static ComboBox Choices(params string[] options)
        {
            var box = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
            box.Items.AddRange(options);
            return box;
        }

        private static Panel Field(Label title, Control editor)
        {
            var panel = new Panel { Dock = DockStyle.Fill, Margin = new Padding(5, 2, 9, 2) };
            title.Dock = editor.Dock = DockStyle.Top;
            title.Height = 25;
            editor.AccessibleName ??= title.Text;
            panel.Controls.AddRange([editor, title]);
            return panel;
        }

        private static TableLayoutPanel Row(params (float Weight, Control View)[] cells)
        {
            var row = new TableLayoutPanel { Dock = DockStyle.Fill, Margin = Padding.Empty, RowCount = 1, ColumnCount = cells.Length };
            row.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            foreach (var (width, control) in cells)
            {
                row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, width));
                row.Controls.Add(control);
            }
            return row;
        }

        private sealed class OutputColumn : Panel
        {
            private readonly Label source = Caption("", 9, Muted);
            private readonly TextBox hex = new()
            {
                ReadOnly = true, Multiline = true, WordWrap = false, Dock = DockStyle.Fill,
                BorderStyle = BorderStyle.None, BackColor = Paper, ForeColor = Ink, Font = new Font("Consolas", 11)
            };
            private readonly string implementation;

            public OutputColumn(string title, string implementation)
            {
                this.implementation = implementation;
                Dock = DockStyle.Fill;
                BackColor = Paper;
                Padding = new Padding(16, 10, 16, 10);
                Margin = new Padding(4, 4, 7, 4);
                Round(this, 14);
                Label heading = Caption(title, 12, Ink);
                heading.Dock = source.Dock = DockStyle.Top;
                heading.Height = 27;
                source.Height = 28;
                hex.AccessibleName = title + " AES çıktısı";
                Controls.AddRange([hex, source, heading]);
            }

            public void SetOutput(byte[] bytes)
            {
                source.Text = bytes.Length == 0 ? implementation : $"{implementation}  ·  {bytes.Length} bayt";
                hex.Lines = bytes.Chunk(16).Select(block => Convert.ToHexString(block)).ToArray();
            }
        }
    }
}
