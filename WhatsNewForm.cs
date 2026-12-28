// Tarkov Appraiser 2.6
namespace TarkovPriceOverlay;

// ------------------------------------------------------------
//  "What's new" after an update: one block per change - short title in bold, the explanation below.
//  Changelog lines are written as "Title: explanation"; lines without a short title show as plain text.
// ------------------------------------------------------------
sealed class WhatsNewForm : Form
{
    protected override void CreateHandle()
    {
        using (Dpi.ScaledByWindows()) base.CreateHandle();   // scaled by Windows like the other dialogs (see Dpi.cs)
    }

    const int W = 560, Pad = 28, TextX = Pad + 22;
    readonly Color _border;
    bool _regionFallback;

    public WhatsNewForm(UiDialog.Palette p, IReadOnlyList<ChangelogEntry> entries)
    {
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.CenterScreen;
        ShowInTaskbar = true;
        TopMost = true;
        KeyPreview = true;
        DoubleBuffered = true;
        Font = UiFont.Text(9.5f);
        BackColor = p.Panel;
        Text = "Tarkov Appraiser";
        _border = Themes.Blend(p.Panel, p.Text, 0.16);
        var muted = Themes.Blend(p.Text, p.Panel, 0.35);
        var titleFont = UiFont.Semi(10f);
        int textW = W - TextX - Pad;

        int y = 22;
        Add(new Txt { Text = string.Format(L.T("What's new in {0}"), Changelog.Current), Font = UiFont.Semi(15f), ForeColor = p.Text,
                      Left = Pad, Top = y, Width = W - 2 * Pad, Height = 32 });
        y += 34;
        Add(new Txt { Text = L.T("Tarkov Appraiser was updated. This is what changed:"), ForeColor = muted,
                      Left = Pad, Top = y, Width = W - 2 * Pad, Height = 20 });
        y += 34;

        foreach (var entry in entries)
        {
            if (entries.Count > 1)   // several versions skipped: a small heading per version
            {
                Add(new Txt { Text = L.T("Version") + " " + entry.Version, Font = UiFont.Semi(9f), ForeColor = p.Accent,
                              Left = Pad, Top = y, Width = W - 2 * Pad, Height = 20 });
                y += 26;
            }
            foreach (var line in entry.Items.Select(L.T))
            {
                var (title, text) = Split(line);
                // accent dot in front of the block
                Add(new Dot { BackColor = p.Panel, ForeColor = p.Accent, Left = Pad + 2, Top = y + 6, Width = 9, Height = 9 });
                if (title != null)
                {
                    Add(new Txt { Text = title, Font = titleFont, ForeColor = p.Text, Left = TextX, Top = y, Width = textW, Height = 22 });
                    y += 22;
                }
                int h = TextRenderer.MeasureText(text, Font, new Size(textW, 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height + 2;
                Add(new Txt { Text = text, ForeColor = title != null ? muted : p.Text, Left = TextX, Top = y, Width = textW, Height = h });
                y += h + 14;
            }
            y += 4;
        }

        var ok = new Pill
        {
            Text = L.T("Got it"),
            Width = Math.Max(110, TextRenderer.MeasureText(L.T("Got it"), Font).Width + 40), Height = 34,
            BackColor = p.Accent, ForeColor = Themes.Contrast(p.Accent), Cursor = Cursors.Hand
        };
        ok.FlatAppearance.BorderSize = 1;
        ok.FlatAppearance.BorderColor = p.Accent;
        ok.FlatAppearance.MouseOverBackColor = Themes.Blend(p.Accent, Color.White, 0.18);
        ok.FlatAppearance.MouseDownBackColor = Themes.Blend(p.Accent, Color.Black, 0.18);
        ok.Left = W - Pad - ok.Width;
        ok.Top = y + 4;
        ok.Click += (_, _) => Close();
        Controls.Add(ok);
        AcceptButton = ok;
        ClientSize = new Size(W, ok.Bottom + 22);

        void Add(Control c)
        {
            if (c is Txt t) { t.UseMnemonic = false; t.BackColor = p.Panel; }
            Controls.Add(c);
        }
    }

    // "Price trend: a green arrow ..." -> ("Price trend", "A green arrow ...")
    static (string? Title, string Text) Split(string line)
    {
        // "Title: text" - also the French "Titre : texte" and the Chinese full-width colon "标题：说明"
        int i = line.IndexOf(": ", StringComparison.Ordinal), len = 2;
        int zh = line.IndexOf('\uFF1A');
        if (zh > 0 && (i < 0 || zh < i)) { i = zh; len = 1; }
        if (i <= 0 || i > 40) return (null, line);
        string rest = line[(i + len)..].Trim();
        if (rest.Length > 0) rest = char.ToUpperInvariant(rest[0]) + rest[1..];
        return (line[..i].TrimEnd(), rest);
    }

    // small round dot (accent color) in front of each change
    sealed class Dot : Control
    {
        public Dot()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            UiPaint.Smooth(e.Graphics);
            e.Graphics.Clear(BackColor);
            using var b = new SolidBrush(ForeColor);
            e.Graphics.FillEllipse(b, 0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        }
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        _regionFallback = !Themes.RoundCorners(Handle, _border);
        if (_regionFallback)
        {
            using var path = Themes.RoundRect(new RectangleF(0, 0, Width, Height), 12);
            Region = new Region(path);
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (!_regionFallback) return;   // Windows 11 draws the border itself
        UiPaint.Smooth(e.Graphics);
        using var path = Themes.RoundRect(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), 12);
        using var pen = new Pen(_border);
        e.Graphics.DrawPath(pen, path);
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.Escape) { Close(); return true; }
        return base.ProcessCmdKey(ref msg, keyData);
    }
}
