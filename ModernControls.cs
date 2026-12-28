// Tarkov Appraiser 2.7
using System.Drawing.Drawing2D;

namespace TarkovPriceOverlay;

// ------------------------------------------------------------
//  Custom-drawn, rounded controls used by the settings window.
//  Colors are assigned by SettingsForm (theme), these classes only paint.
// ------------------------------------------------------------

static class UiPaint
{
    public static void Smooth(Graphics g) => g.SmoothingMode = SmoothingMode.AntiAlias;

    // corner radius of buttons and inputs (cards use 12)
    public const float Radius = 8f;

    public static Color ParentBack(Control c) =>
        c.Parent != null && c.Parent.BackColor.A == 255 ? c.Parent.BackColor : c.BackColor;
}

/// <summary>
/// Text label drawn exactly like the checkbox text (opaque background, buffered, ClearType),
/// so all text in the settings window looks equally sharp.
/// </summary>
public sealed class Txt : Label
{
    public Txt()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Color bg = BackColor.A == 255 ? BackColor : (Parent?.BackColor ?? Color.Black);
        g.Clear(bg);
        TextRenderer.DrawText(g, Text, Font, ClientRectangle, ForeColor, bg,
            TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.WordBreak |
            TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
    }
}

/// <summary>Rounded button (normal, accent, color swatch, preset, close).</summary>
public sealed class Pill : Button
{
    bool _hover, _down;
    public Image? Picture { get; set; }       // drawn centered instead of the text (18 x 18)
    public bool TintPicture { get; set; }     // Picture in the text color (a white logo looks like the line icons)
    public float PictureSize { get; set; } = 18;
    public string IconName { get; set; } = ""; // vector icon (Icons.cs) instead of the text

    public Pill()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        FlatStyle = FlatStyle.Flat;
        UseMnemonic = false;
    }

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; _down = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { _down = true; Invalidate(); base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { _down = false; Invalidate(); base.OnMouseUp(e); }

    static Color Pick(Color c, Color fallback) => c.IsEmpty || c.A == 0 ? fallback : c;

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        UiPaint.Smooth(g);
        g.Clear(UiPaint.ParentBack(this));

        var fill = _down ? Pick(FlatAppearance.MouseDownBackColor, BackColor)
                 : _hover ? Pick(FlatAppearance.MouseOverBackColor, BackColor)
                 : BackColor;

        int bw = FlatAppearance.BorderSize;
        float inset = bw / 2f;
        var rect = new RectangleF(inset, inset, Width - bw - 0.01f, Height - bw - 0.01f);
        float radius = Math.Min(UiPaint.Radius, Height / 2f);

        using (var path = Themes.RoundRect(rect, radius))
        {
            using (var br = new SolidBrush(fill))
                g.FillPath(br, path);
            if (bw > 0)
            {
                using var pen = new Pen(Pick(FlatAppearance.BorderColor, ForeColor), bw);
                g.DrawPath(pen, path);
            }
        }

        var icon = new RectangleF((Width - 18) / 2f, (Height - 18) / 2f, 18, 18);
        if (Picture != null)
        {
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            float ps = PictureSize;
            var pic = new RectangleF((Width - ps) / 2f, (Height - ps) / 2f, ps, ps);
            if (!TintPicture)
            {
                g.DrawImage(Picture, pic);
                return;
            }
            // shape of the picture (alpha) filled with the text color
            var c = ForeColor;
            using var attr = new System.Drawing.Imaging.ImageAttributes();
            attr.SetColorMatrix(new System.Drawing.Imaging.ColorMatrix(new[]
            {
                new float[] { 0, 0, 0, 0, 0 },
                new float[] { 0, 0, 0, 0, 0 },
                new float[] { 0, 0, 0, 0, 0 },
                new float[] { 0, 0, 0, c.A / 255f, 0 },
                new float[] { c.R / 255f, c.G / 255f, c.B / 255f, 0, 1 }
            }));
            g.DrawImage(Picture, Rectangle.Round(pic), 0, 0, Picture.Width, Picture.Height, GraphicsUnit.Pixel, attr);
            return;
        }
        if (IconName.Length > 0)
        {
            Icons.Draw(g, IconName, icon, ForeColor, 1.8f);
            return;
        }

        // opaque back color -> ClearType (sharp) text instead of aliased text
        TextRenderer.DrawText(g, Text, Font, ClientRectangle, ForeColor, fill,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
            TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
    }
}

/// <summary>Page entry in the sidebar: rounded highlight, accent bar and icon.</summary>
public sealed class NavButton : Button
{
    bool _hover;
    public bool Selected { get; set; }
    public Color AccentColor { get; set; } = Color.DodgerBlue;
    public string IconName { get; set; } = "";

    public NavButton(string text)
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        Text = text;
        UseMnemonic = false;
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        Cursor = Cursors.Hand;
        Size = new Size(210, 40);
        TabStop = false;
    }

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        UiPaint.Smooth(g);
        g.Clear(UiPaint.ParentBack(this));

        var rect = new RectangleF(10, 2, Width - 20, Height - 4);
        Color? fill = Selected ? BackColor
                    : _hover ? FlatAppearance.MouseOverBackColor
                    : null;

        if (fill.HasValue && fill.Value.A != 0)
        {
            using var path = Themes.RoundRect(rect, UiPaint.Radius);
            using var br = new SolidBrush(fill.Value);
            g.FillPath(br, path);
        }

        if (Selected)
        {
            using var bar = Themes.RoundRect(new RectangleF(13, Height / 2f - 8, 3, 16), 1.5f);
            using var br = new SolidBrush(AccentColor);
            g.FillPath(br, bar);
        }

        bool hasIcon = IconName.Length > 0;
        if (hasIcon)
            // 20 px and a stronger line: the icons looked thin next to the text
            Icons.Draw(g, IconName, new RectangleF(25, Height / 2f - 10, 20, 20),
                Selected ? AccentColor : ForeColor, 2.1f);

        int textLeft = hasIcon ? 56 : 30;
        Color textBack = fill.HasValue && fill.Value.A != 0 ? fill.Value : UiPaint.ParentBack(this);
        TextRenderer.DrawText(g, Text, Font,
            new Rectangle(textLeft, 0, Width - textLeft - 10, Height), ForeColor, textBack,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
            TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
    }
}

/// <summary>
/// Fluent switch. SwitchRight = false: switch, then the text (grids);
/// SwitchRight = true: text on the left, switch at the right edge (full-width rows).
/// </summary>
public sealed class ModernCheck : CheckBox
{
    bool _hover;
    public Color Accent { get; set; } = Color.DodgerBlue;
    public Color BoxFill { get; set; } = Color.FromArgb(40, 40, 46);
    public Color BoxBorder { get; set; } = Color.Gray;
    public bool SwitchRight { get; set; }

    public ModernCheck()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        FlatStyle = FlatStyle.Flat;
        Cursor = Cursors.Hand;
        UseMnemonic = false;
    }

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnEnabledChanged(EventArgs e) { base.OnEnabledChanged(e); Invalidate(); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        UiPaint.Smooth(g);
        var parent = UiPaint.ParentBack(this);
        g.Clear(parent);

        const int tw = 38, th = 20;
        float ty = (Height - th) / 2f;
        float tx = SwitchRight ? Width - tw - 2 : 1;
        var track = new RectangleF(tx, ty, tw, th);
        var accent = Enabled ? Accent : Themes.Blend(Accent, parent, 0.6);
        using (var path = Themes.RoundRect(track, th / 2f))
        {
            using (var br = new SolidBrush(Checked ? accent : BoxFill))
                g.FillPath(br, path);
            using var pen = new Pen(Checked ? accent : _hover && Enabled ? Accent : BoxBorder, 1.2f);
            g.DrawPath(pen, path);
        }
        float k = th - 8;
        float kx = Checked ? track.Right - 4 - k : track.Left + 4;
        using (var knob = new SolidBrush(Checked ? Themes.Contrast(accent) : Themes.Blend(BoxBorder, ForeColor, 0.5)))
            g.FillEllipse(knob, kx, ty + 4, k, k);

        var textRect = SwitchRight
            ? new Rectangle(0, 0, Width - tw - 14, Height)
            : new Rectangle(tw + 12, 0, Width - tw - 12, Height);
        TextRenderer.DrawText(g, Text, Font, textRect,
            Enabled ? ForeColor : Themes.Blend(ForeColor, parent, 0.5), parent,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
            TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
    }
}

/// <summary>
/// Rounded settings card (Fluent). Its BackColor is the card color, so child controls blend in;
/// the area outside the rounded corners is painted in the parent's color.
/// </summary>
public sealed class Card : Panel
{
    public Color Border { get; set; } = Color.FromArgb(44, 49, 60);
    public Color Divider { get; set; } = Color.FromArgb(36, 40, 49);
    public readonly List<int> Dividers = new();   // y positions of the lines between rows
    public int NextY;                             // layout cursor while the card is built
    public int Rows;                              // rows added so far (the first row gets no divider)

    public Card()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        UiPaint.Smooth(g);
        g.Clear(Parent?.BackColor ?? BackColor);

        var rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        using (var path = Themes.RoundRect(rect, 12f))
        {
            using (var br = new SolidBrush(BackColor))
                g.FillPath(br, path);
            using var pen = new Pen(Border, 1f);
            g.DrawPath(pen, path);
        }

        g.SmoothingMode = SmoothingMode.None;
        using var line = new Pen(Divider, 1f);
        foreach (int y in Dividers)
            g.DrawLine(line, 16, y, Width - 17, y);
    }
}

/// <summary>Round color choice (theme presets): panel color with the accent as the right half.</summary>
public sealed class ColorDot : Control
{
    bool _hover;
    public Color Back { get; set; } = Color.Black;
    public Color Dot { get; set; } = Color.DodgerBlue;
    public Color Ring { get; set; } = Color.White;
    public bool Selected { get; set; }

    public ColorDot()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        Cursor = Cursors.Hand;
        Size = new Size(32, 32);
    }

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        UiPaint.Smooth(g);
        g.Clear(UiPaint.ParentBack(this));

        if (Selected || _hover)
        {
            using var ring = new Pen(Selected ? Ring : Themes.Blend(Ring, UiPaint.ParentBack(this), 0.5), 2f);
            g.DrawEllipse(ring, 1.5f, 1.5f, Width - 4f, Height - 4f);
        }
        var inner = new RectangleF(6, 6, Width - 13, Height - 13);
        using (var b = new SolidBrush(Back))
            g.FillEllipse(b, inner);
        using (var d = new SolidBrush(Dot))
            g.FillPie(d, inner.X, inner.Y, inner.Width, inner.Height, -60, 180);
    }
}

/// <summary>
/// Dark drop-down list: the closed box and the list items are drawn by the app
/// (the Windows version has a white border and a white arrow button).
/// </summary>
public sealed class ModernCombo : ComboBox
{
    public Color Accent { get; set; } = Color.DodgerBlue;
    public Color Arrow { get; set; } = Color.Gray;

    public ModernCombo()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        DropDownStyle = ComboBoxStyle.DropDownList;
        DrawMode = DrawMode.OwnerDrawFixed;
        FlatStyle = FlatStyle.Flat;
        ItemHeight = 22;
        Cursor = Cursors.Hand;
    }

    public string? ExtraText { get; set; }      // optional last menu entry (e.g. "Add more languages …")
    public Action? ExtraAction { get; set; }

    protected override void OnPaint(PaintEventArgs e) => PaintFace(e.Graphics);

    // the closed box: text + arrow. Windows also draws the box itself (with a highlight when focused) through
    // OnDrawItem - that part is painted the same way, so no second, shifted text appears.
    void PaintFace(Graphics g)
    {
        using (var back = new SolidBrush(BackColor)) g.FillRectangle(back, ClientRectangle);
        TextRenderer.DrawText(g, SelectedItem?.ToString() ?? "", Font,
            new Rectangle(0, 0, Width - 22, Height), ForeColor, BackColor,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix |
            TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);

        UiPaint.Smooth(g);
        float cx = Width - 9f, cy = Height / 2f;
        using var pen = new Pen(Arrow, 1.6f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
        g.DrawLines(pen, new[] { new PointF(cx - 4, cy - 2), new PointF(cx, cy + 2), new PointF(cx + 4, cy - 2) });
    }

    protected override void OnDrawItem(DrawItemEventArgs e)
    {
        if ((e.State & DrawItemState.ComboBoxEdit) != 0) { PaintFace(e.Graphics); return; }
        if (e.Index < 0 || e.Index >= Items.Count) return;
        bool selected = (e.State & DrawItemState.Selected) != 0;
        var back = selected ? Themes.Blend(BackColor, Accent, 0.35) : BackColor;
        using (var br = new SolidBrush(back))
            e.Graphics.FillRectangle(br, e.Bounds);
        TextRenderer.DrawText(e.Graphics, Items[e.Index]?.ToString() ?? "", Font,
            new Rectangle(e.Bounds.X + 8, e.Bounds.Y, e.Bounds.Width - 8, e.Bounds.Height), ForeColor, back,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
    }

    protected override void OnSelectedIndexChanged(EventArgs e) { base.OnSelectedIndexChanged(e); Invalidate(); }
    protected override void OnDropDownClosed(EventArgs e) { base.OnDropDownClosed(e); Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

    // ---- the list opens as a themed menu (like the tray menu) instead of the Windows list ----
    ContextMenuStrip? _menu;
    DateTime _menuClosedAt;

    void ShowMenu()
    {
        if (!Enabled || Items.Count == 0) return;
        if (_menu != null || (DateTime.UtcNow - _menuClosedAt).TotalMilliseconds < 250) return;   // a click that just closed it
        var menu = new ContextMenuStrip { ShowImageMargin = false, ShowCheckMargin = true };
        for (int i = 0; i < Items.Count; i++)
        {
            int index = i;
            var mi = new ToolStripMenuItem(Items[i]?.ToString() ?? "") { Checked = i == SelectedIndex };
            mi.Click += (_, _) => { SelectedIndex = index; Focus(); };
            menu.Items.Add(mi);
        }
        if (ExtraText != null && ExtraAction != null)
        {
            menu.Items.Add(new ToolStripSeparator());
            var extra = new ToolStripMenuItem(ExtraText);
            var action = ExtraAction;
            extra.Click += (_, _) => action();
            menu.Items.Add(extra);
        }
        Themes.StyleMenu(menu, BackColor, ForeColor, Accent);
        menu.MinimumSize = new Size(Width, 0);
        menu.Opened += (_, _) => Themes.RoundCorners(menu.Handle, Themes.Blend(BackColor, ForeColor, 0.16));
        menu.Closed += (_, _) =>
        {
            _menuClosedAt = DateTime.UtcNow;
            _menu = null;
            BeginInvoke(new Action(menu.Dispose));
            Invalidate();
        };
        _menu = menu;
        menu.Show(this, new Point(0, Height + 3));
    }

    protected override void WndProc(ref Message m)
    {
        const int WM_LBUTTONDOWN = 0x201, WM_LBUTTONDBLCLK = 0x203, WM_KEYDOWN = 0x100, WM_SYSKEYDOWN = 0x104;
        int key = (int)m.WParam.ToInt64();
        if (m.Msg is WM_LBUTTONDOWN or WM_LBUTTONDBLCLK ||
            (m.Msg == WM_KEYDOWN && key == (int)Keys.F4) ||
            (m.Msg == WM_SYSKEYDOWN && key is (int)Keys.Down or (int)Keys.Up))
        {
            if (CanFocus) Focus();
            ShowMenu();
            m.Result = IntPtr.Zero;
            return;   // the Windows list does not open
        }
        base.WndProc(ref m);
    }
}

/// <summary>Number field with dark up/down buttons (painted over the white Windows buttons).</summary>
public sealed class ModernNum : NumericUpDown
{
    public Color ButtonBack { get; set; } = Color.FromArgb(40, 40, 46);
    public Color Arrow { get; set; } = Color.Gray;
    readonly Control? _spin;

    public ModernNum()
    {
        _spin = Controls.Cast<Control>().FirstOrDefault(c => c is not TextBox);
        if (_spin != null) _spin.Paint += PaintSpin;
    }

    public void Restyle() => _spin?.Invalidate();

    void PaintSpin(object? sender, PaintEventArgs e)
    {
        if (sender is not Control c) return;
        var g = e.Graphics;
        g.Clear(ButtonBack);
        UiPaint.Smooth(g);
        float cx = c.Width / 2f, half = c.Height / 2f;
        using var pen = new Pen(Arrow, 1.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
        float uy = half / 2f + 0.5f, dy = half + half / 2f - 0.5f;
        g.DrawLines(pen, new[] { new PointF(cx - 3.5f, uy + 1.5f), new PointF(cx, uy - 1.5f), new PointF(cx + 3.5f, uy + 1.5f) });
        g.DrawLines(pen, new[] { new PointF(cx - 3.5f, dy - 1.5f), new PointF(cx, dy + 1.5f), new PointF(cx + 3.5f, dy - 1.5f) });
    }
}

/// <summary>Fluent slider with the value shown on the right ("100 %"). Mouse, wheel and arrow keys.</summary>
public sealed class ModernSlider : Control
{
    int _value = 100;
    bool _drag, _hover;
    const int TextW = 50;

    public int Minimum { get; set; } = 50;
    public int Maximum { get; set; } = 200;
    public int Step { get; set; } = 5;
    public string Suffix { get; set; } = " %";
    public Color Accent { get; set; } = Color.DodgerBlue;
    public Color Track { get; set; } = Color.FromArgb(50, 54, 62);
    public event EventHandler? ValueChanged;

    public int Value
    {
        get => _value;
        set
        {
            int v = Math.Clamp(value, Minimum, Maximum);
            if (v == _value) return;
            _value = v;
            Invalidate();
            ValueChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public ModernSlider()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.Selectable |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        TabStop = true;
        Cursor = Cursors.Hand;
        Height = 28;
    }

    RectangleF TrackRect => new(9, Height / 2f - 2, Math.Max(10, Width - TextW - 18), 4);

    float XOf(int v)
    {
        var t = TrackRect;
        return t.X + t.Width * (v - Minimum) / Math.Max(1f, Maximum - Minimum);
    }

    int ValueAt(int x)
    {
        var t = TrackRect;
        float raw = Minimum + (x - t.X) / t.Width * (Maximum - Minimum);
        return (int)Math.Round(raw / Step) * Step;
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left) return;
        Focus();
        _drag = true;
        Capture = true;
        Value = ValueAt(e.X);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (_drag) Value = ValueAt(e.X);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        _drag = false;
        Capture = false;
    }

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        Value += Math.Sign(e.Delta) * Step;
    }

    protected override bool IsInputKey(Keys keyData) =>
        keyData is Keys.Left or Keys.Right or Keys.Up or Keys.Down || base.IsInputKey(keyData);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyCode is Keys.Left or Keys.Down) Value -= Step;
        else if (e.KeyCode is Keys.Right or Keys.Up) Value += Step;
    }

    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        UiPaint.Smooth(g);
        var parent = UiPaint.ParentBack(this);
        g.Clear(parent);

        var t = TrackRect;
        float x = XOf(_value);
        using (var path = Themes.RoundRect(t, 2))
        using (var br = new SolidBrush(Track))
            g.FillPath(br, path);
        using (var path = Themes.RoundRect(new RectangleF(t.X, t.Y, Math.Max(4, x - t.X), t.Height), 2))
        using (var br = new SolidBrush(Accent))
            g.FillPath(br, path);

        // thumb: ring in the accent color around a light knob (bigger while hovered / focused)
        float r = _hover || _drag || Focused ? 8.5f : 7.5f;
        float cy = Height / 2f;
        using (var ring = new SolidBrush(Accent))
            g.FillEllipse(ring, x - r, cy - r, r * 2, r * 2);
        using (var knob = new SolidBrush(Themes.Contrast(Accent)))
            g.FillEllipse(knob, x - r + 4, cy - r + 4, r * 2 - 8, r * 2 - 8);

        TextRenderer.DrawText(g, _value + Suffix, Font, new Rectangle(Width - TextW, 0, TextW, Height), ForeColor, parent,
            TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
    }
}

/// <summary>
/// Thin Fluent scroll bar: a rounded thumb without arrows that gets wider while the mouse is over it.
/// Maximum = content height, LargeChange = visible height, Value = scroll position.
/// </summary>
public sealed class ModernScrollBar : Control
{
    int _value;
    bool _hover, _drag;
    int _grab;   // where the thumb was grabbed (pixels from its top)

    public int Maximum { get; set; } = 100;
    public int LargeChange { get; set; } = 10;
    public Color Thumb { get; set; } = Color.Gray;
    public Color ThumbHover { get; set; } = Color.Silver;
    public event EventHandler? Scroll;

    public int Value
    {
        get => _value;
        set
        {
            int v = Math.Clamp(value, 0, Math.Max(0, Maximum - LargeChange));
            if (v == _value) return;
            _value = v;
            Invalidate();
            Scroll?.Invoke(this, EventArgs.Empty);
        }
    }

    public ModernScrollBar()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        SetStyle(ControlStyles.Selectable, false);
        TabStop = false;
        Width = 12;
    }

    int Range => Math.Max(0, Maximum - LargeChange);

    Rectangle ThumbRect()
    {
        if (Maximum <= 0 || Range == 0) return Rectangle.Empty;
        int track = Height - 8;
        int h = Math.Max(36, (int)((long)track * LargeChange / Maximum));
        int y = 4 + (int)((long)(track - h) * _value / Range);
        return new Rectangle(0, y, Width, h);
    }

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left) return;
        var t = ThumbRect();
        if (t.IsEmpty) return;
        if (t.Contains(e.Location))
        {
            _drag = true;
            _grab = e.Y - t.Y;
            Capture = true;
        }
        else
            Value += (e.Y < t.Y ? -1 : 1) * (int)(LargeChange * 0.9);   // click on the track: one page
        Invalidate();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (!_drag) return;
        var t = ThumbRect();
        int free = Math.Max(1, Height - 8 - t.Height);
        Value = (int)((long)(e.Y - _grab - 4) * Range / free);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        _drag = false;
        Capture = false;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        UiPaint.Smooth(g);
        g.Clear(UiPaint.ParentBack(this));
        var t = ThumbRect();
        if (t.IsEmpty) return;
        float w = _hover || _drag ? 6f : 3f;
        var r = new RectangleF(Width - w - 3, t.Y, w, t.Height);
        using var path = Themes.RoundRect(r, w / 2f);
        using var br = new SolidBrush(_hover || _drag ? ThumbHover : Thumb);
        g.FillPath(br, path);
    }
}

/// <summary>Rounded container for a TextBox / NumericUpDown / ComboBox (focus = accent border).</summary>
public sealed class Host : Panel
{
    bool _focus;
    public Color Fill { get; set; } = Color.FromArgb(40, 40, 46);
    public Color Border { get; set; } = Color.Gray;
    public Color Accent { get; set; } = Color.DodgerBlue;

    public Host()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        Height = 32;
    }

    protected override void OnControlAdded(ControlEventArgs e)
    {
        base.OnControlAdded(e);
        if (e.Control == null) return;
        e.Control.Enter += (_, _) => { _focus = true; Invalidate(); };
        e.Control.Leave += (_, _) => { _focus = false; Invalidate(); };
    }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        foreach (Control c in Controls)
        {
            int top = Math.Max(0, (Height - c.Height) / 2);
            if (c.Left != 10 || c.Top != top || c.Width != Width - 20)
            {
                c.Left = 10;
                c.Top = top;
                c.Width = Width - 20;
            }
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        UiPaint.Smooth(g);
        g.Clear(UiPaint.ParentBack(this));

        var rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        using var path = Themes.RoundRect(rect, UiPaint.Radius * 0.9f);
        using (var br = new SolidBrush(Fill))
            g.FillPath(br, path);
        using var pen = new Pen(_focus ? Accent : Border, _focus ? 1.6f : 1f);
        g.DrawPath(pen, path);
    }
}

/// <summary>Expandable changelog entry: click the header to show / hide the change list.</summary>
public sealed class Collapsible : Control
{
    const int HeaderH = 42;
    const TextFormatFlags BodyFlags = TextFormatFlags.Left | TextFormatFlags.Top |
                                      TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix;

    readonly ChangelogEntry _entry;
    bool _open;
    bool _hover;

    public Color Fill { get; set; } = Color.FromArgb(40, 40, 46);
    public Color Border { get; set; } = Color.Gray;
    public Color Accent { get; set; } = Color.DodgerBlue;
    public Color TextColor { get; set; } = Color.White;
    public Color Muted { get; set; } = Color.Gray;
    public string? Title { get; set; }   // header text instead of "Version x" (FAQ: the question)

    public Collapsible(ChangelogEntry entry, bool open)
    {
        _entry = entry;
        _open = open;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        Cursor = Cursors.Hand;
        Width = 600;
        Margin = new Padding(0, 0, 0, 10);
        UpdateHeight();
    }

    int TextWidth => Math.Max(50, Width - 28 - 26);

    int[] LineHeights() =>
        _entry.Items.Select(t =>
            Math.Max(Font.Height, TextRenderer.MeasureText(t, Font, new Size(TextWidth, 0), BodyFlags).Height) + 6).ToArray();

    void UpdateHeight()
    {
        int h = HeaderH;
        if (_open) h += LineHeights().Sum() + 18;
        if (Height != h) Height = h;
    }

    protected override void OnFontChanged(EventArgs e) { base.OnFontChanged(e); UpdateHeight(); }
    protected override void OnResize(EventArgs e) { base.OnResize(e); UpdateHeight(); Invalidate(); }
    protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); UpdateHeight(); }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        bool h = e.Y < HeaderH;
        if (h != _hover) { _hover = h; Invalidate(); }
        base.OnMouseMove(e);
    }

    protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left || e.Y >= HeaderH) return;
        _open = !_open;
        UpdateHeight();
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        UiPaint.Smooth(g);
        g.Clear(UiPaint.ParentBack(this));

        var rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        var cardBack = _hover ? Themes.Blend(Fill, TextColor, 0.05) : Fill;
        using (var path = Themes.RoundRect(rect, UiPaint.Radius))
        {
            using (var br = new SolidBrush(cardBack))
                g.FillPath(br, path);
            using var pen = new Pen(_open || _hover ? Accent : Border, 1f);
            g.DrawPath(pen, path);
        }

        // chevron
        float cx = 24, cy = HeaderH / 2f;
        using (var pen = new Pen(Accent, 2f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
        {
            if (_open)
                g.DrawLines(pen, new[] { new PointF(cx - 5, cy - 2), new PointF(cx, cy + 3), new PointF(cx + 5, cy - 2) });
            else
                g.DrawLines(pen, new[] { new PointF(cx - 2, cy - 5), new PointF(cx + 3, cy), new PointF(cx - 2, cy + 5) });
        }

        using (var bold = new Font(Font.FontFamily, Font.Size + 0.5f, FontStyle.Bold))
            TextRenderer.DrawText(g, Title ?? L.T("Version") + " " + _entry.Version, bold,
                new Rectangle(44, 0, Width - 44 - (_entry.Date.Length > 0 ? 120 : 14), HeaderH), TextColor, cardBack,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);

        TextRenderer.DrawText(g, _entry.Date, Font,
            new Rectangle(Width - 130, 0, 116, HeaderH), Muted, cardBack,
            TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);

        if (!_open) return;

        using (var sep = new Pen(Border))
            g.DrawLine(sep, 14, HeaderH, Width - 14, HeaderH);

        int y = HeaderH + 10;
        var heights = LineHeights();
        for (int i = 0; i < _entry.Items.Length; i++)
        {
            using (var dot = new SolidBrush(Accent))
                g.FillEllipse(dot, 18, y + Font.Height / 2f - 2f, 5, 5);
            TextRenderer.DrawText(g, _entry.Items[i], Font,
                new Rectangle(34, y, TextWidth, heights[i]), TextColor, cardBack, BodyFlags);
            y += heights[i];
        }
    }
}

/// <summary>Program language switch with flags: [🇺🇸 EN | 🇩🇪 DE] (like on the website).</summary>
public sealed class LangSwitch : Control
{
    bool _hover;
    ContextMenuStrip? _menu;
    DateTime _menuClosedAt;

    public string Selected { get; set; } = "en";
    public Color Accent { get; set; } = Color.FromArgb(91, 140, 255);
    public Color Border { get; set; } = Color.Gray;
    public Color Muted { get; set; } = Color.Gray;
    public bool FlagsOnly { get; set; } = true;   // only the flag (the menu shows the names)
    public event Action<string>? LanguageChosen;

    public LangSwitch()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        Cursor = Cursors.Hand;
        Size = new Size(58, 30);
    }

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button == MouseButtons.Left) ShowMenu();
    }

    // themed menu with all program languages: flag + name in that language
    void ShowMenu()
    {
        if (_menu != null || (DateTime.UtcNow - _menuClosedAt).TotalMilliseconds < 250) return;   // a click that just closed it
        var back = UiPaint.ParentBack(this);
        var menu = new ContextMenuStrip { ShowImageMargin = true, ShowCheckMargin = false, ImageScalingSize = new Size(24, 16) };
        var images = new List<Bitmap>();
        foreach (var (code, name) in L.Languages)
        {
            var bmp = FlagBitmap(code, 24, 16);
            images.Add(bmp);
            var mi = new ToolStripMenuItem(name, bmp);
            if (code == Selected) { mi.Font = UiFont.Semi(9.5f); mi.ShortcutKeyDisplayString = "\u2713"; }
            string c = code;
            mi.Click += (_, _) =>
            {
                if (c == Selected) return;
                Selected = c;
                Invalidate();
                LanguageChosen?.Invoke(c);
            };
            menu.Items.Add(mi);
        }
        Themes.StyleMenu(menu, back, ForeColor, Accent);
        menu.MinimumSize = new Size(190, 0);
        menu.Opened += (_, _) => Themes.RoundCorners(menu.Handle, Themes.Blend(back, ForeColor, 0.16));
        menu.Closed += (_, _) =>
        {
            _menuClosedAt = DateTime.UtcNow;
            _menu = null;
            BeginInvoke(new Action(() => { menu.Dispose(); foreach (var b in images) b.Dispose(); }));
            Invalidate();
        };
        _menu = menu;
        var size = menu.GetPreferredSize(Size.Empty);
        menu.Show(this, new Point(Width - Math.Max(size.Width, 190), Height + 3));   // right edge under the button
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        UiPaint.Smooth(g);
        var back = UiPaint.ParentBack(this);
        g.Clear(back);

        bool open = _menu != null;
        var outer = new RectangleF(0.5f, 0.5f, Width - 1.01f, Height - 1.01f);
        Color fill = open ? Themes.Blend(back, Accent, 0.22) : _hover ? Themes.Blend(back, ForeColor, 0.07) : back;
        using (var path = Themes.RoundRect(outer, Height / 2f))
        {
            if (fill != back) { using var br = new SolidBrush(fill); g.FillPath(br, path); }
            using var pen = new Pen(open ? Accent : Border);
            g.DrawPath(pen, path);
        }

        float flagW = 22, flagH = 15, chev = 8, gap = 6;
        float x = (Width - (flagW + gap + chev)) / 2f;
        var flag = new RectangleF(x, (Height - flagH) / 2f, flagW, flagH);
        DrawFlag(g, Selected, flag);
        using (var pen = new Pen(Color.FromArgb(60, 0, 0, 0)))
            g.DrawRectangle(pen, flag.X, flag.Y, flag.Width, flag.Height);

        // small chevron: there is more to pick
        float cx = flag.Right + gap, cy = Height / 2f;
        using (var pen = new Pen(_hover || open ? ForeColor : Muted, 1.5f))
        {
            pen.StartCap = pen.EndCap = System.Drawing.Drawing2D.LineCap.Round;
            if (open) g.DrawLines(pen, new[] { new PointF(cx, cy + 2), new PointF(cx + chev / 2, cy - 2), new PointF(cx + chev, cy + 2) });
            else g.DrawLines(pen, new[] { new PointF(cx, cy - 2), new PointF(cx + chev / 2, cy + 2), new PointF(cx + chev, cy - 2) });
        }
    }

    static Bitmap FlagBitmap(string code, int w, int h)
    {
        var bmp = new Bitmap(w, h);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        var r = new RectangleF(0, 0, w - 1, h - 1);
        DrawFlag(g, code, r);
        using var pen = new Pen(Color.FromArgb(60, 0, 0, 0));
        g.DrawRectangle(pen, 0, 0, w - 1, h - 1);
        return bmp;
    }

    public static void DrawFlag(Graphics g, string code, RectangleF r)
    {
        switch (code)
        {
            case "de": Stripes(g, r, false, Color.FromArgb(20, 20, 20), Color.FromArgb(221, 0, 0), Color.FromArgb(255, 206, 0)); break;
            case "ru": Stripes(g, r, false, Color.White, Color.FromArgb(0, 57, 166), Color.FromArgb(213, 43, 30)); break;
            case "fr": Stripes(g, r, true, Color.FromArgb(0, 35, 149), Color.White, Color.FromArgb(237, 41, 57)); break;
            case "pl": Stripes(g, r, false, Color.White, Color.FromArgb(220, 20, 60)); break;
            case "es": DrawEs(g, r); break;
            case "pt": DrawBr(g, r); break;
            case "zh": DrawCn(g, r); break;
            default: DrawUs(g, r); break;
        }
    }

    // equal stripes, top to bottom (or left to right)
    static void Stripes(Graphics g, RectangleF r, bool vertical, params Color[] colors)
    {
        var old = g.SmoothingMode;
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.None;
        int n = colors.Length;
        for (int i = 0; i < n; i++)
        {
            using var b = new SolidBrush(colors[i]);
            if (vertical) g.FillRectangle(b, r.X + i * r.Width / n, r.Y, r.Width / n + (i < n - 1 ? 0.5f : 0), r.Height);
            else g.FillRectangle(b, r.X, r.Y + i * r.Height / n, r.Width, r.Height / n + (i < n - 1 ? 0.5f : 0));
        }
        g.SmoothingMode = old;
    }

    // Spain: red, gold (double height), red
    static void DrawEs(Graphics g, RectangleF r)
    {
        var old = g.SmoothingMode;
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.None;
        using (var red = new SolidBrush(Color.FromArgb(198, 11, 30))) g.FillRectangle(red, r);
        using (var gold = new SolidBrush(Color.FromArgb(255, 196, 0))) g.FillRectangle(gold, r.X, r.Y + r.Height / 4f, r.Width, r.Height / 2f);
        g.SmoothingMode = old;
    }

    // Brazil: green, yellow diamond, blue globe
    static void DrawBr(Graphics g, RectangleF r)
    {
        using (var green = new SolidBrush(Color.FromArgb(0, 156, 59))) g.FillRectangle(green, r);
        float mx = r.Width * 0.09f, my = r.Height * 0.13f;
        using (var yellow = new SolidBrush(Color.FromArgb(255, 223, 0)))
            g.FillPolygon(yellow, new[]
            {
                new PointF(r.X + r.Width / 2, r.Y + my), new PointF(r.Right - mx, r.Y + r.Height / 2),
                new PointF(r.X + r.Width / 2, r.Bottom - my), new PointF(r.X + mx, r.Y + r.Height / 2),
            });
        float d = r.Height * 0.46f;
        using var blue = new SolidBrush(Color.FromArgb(0, 39, 118));
        g.FillEllipse(blue, r.X + (r.Width - d) / 2, r.Y + (r.Height - d) / 2, d, d);
    }

    // China: red with one large and four small gold stars
    static void DrawCn(Graphics g, RectangleF r)
    {
        using (var red = new SolidBrush(Color.FromArgb(222, 41, 16))) g.FillRectangle(red, r);
        using var gold = new SolidBrush(Color.FromArgb(255, 222, 0));
        // the flag is 30 x 20 units
        void S(float cx, float cy, float rad) => Star(g, gold, r.X + cx * r.Width / 30f, r.Y + cy * r.Height / 20f, rad * r.Height / 20f);
        S(5, 5, 3.2f);
        S(10, 2, 1.1f); S(12, 4, 1.1f); S(12, 7, 1.1f); S(10, 9, 1.1f);
    }

    static void Star(Graphics g, Brush b, float cx, float cy, float rad)
    {
        if (rad <= 0) return;
        var pts = new PointF[10];
        for (int i = 0; i < 10; i++)
        {
            double a = -Math.PI / 2 + i * Math.PI / 5;
            float rr = i % 2 == 0 ? rad : rad * 0.4f;
            pts[i] = new PointF(cx + (float)(Math.Cos(a) * rr), cy + (float)(Math.Sin(a) * rr));
        }
        g.FillPolygon(b, pts);
    }

    // USA: 13 stripes, blue field with stars (as dots at this size)
    static void DrawUs(Graphics g, RectangleF r)
    {
        var old = g.SmoothingMode;
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.None;
        using var red = new SolidBrush(Color.FromArgb(178, 34, 52));
        using var white = new SolidBrush(Color.White);
        using var blue = new SolidBrush(Color.FromArgb(60, 59, 110));
        g.FillRectangle(white, r);
        float sh = r.Height / 13f;
        for (int i = 0; i < 13; i += 2)
            g.FillRectangle(red, r.X, r.Y + i * sh, r.Width, sh);
        var canton = new RectangleF(r.X, r.Y, r.Width * 0.4f, sh * 7);
        g.FillRectangle(blue, canton);
        g.SmoothingMode = old;
        using var star = new SolidBrush(Color.FromArgb(220, 255, 255, 255));
        for (int row = 0; row < 3; row++)
            for (int col = 0; col < 3; col++)
                g.FillEllipse(star, canton.X + 1.2f + col * (canton.Width - 2.4f) / 2.6f,
                                    canton.Y + 1f + row * (canton.Height - 2f) / 2.8f, 1.2f, 1.2f);
    }
}
