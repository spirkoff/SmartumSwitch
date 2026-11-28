// SmartumSwitch for Windows — Windows 11 style controls (rounded, theme-aware, DPI-aware). Copyright (c) 2026 smARTum. MIT License.
using System.Drawing;
using System.Drawing.Drawing2D;
using SmartumSwitch.Core;

namespace SmartumSwitch;

// ============================== menus ==============================

/// <summary>Tray / drop-down menu: rounded hover, accent check marks, thin separators, Win11 paddings.</summary>
sealed class Win11MenuRenderer : ToolStripProfessionalRenderer
{
    readonly bool app;     // true: follow the apps theme (drop-downs inside our windows); false: the system theme (tray menu)
    public Win11MenuRenderer(bool app) : base(new ProfessionalColorTable { UseSystemColors = false }) { this.app = app; RoundedEdges = false; }

    Palette P => app ? Theme.P : Theme.MenuP;
    int Accent => app ? Theme.AppsAccent : Theme.SystemAccent;
    static float Sc(ToolStrip t) => t.DeviceDpi / 96f;

    protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
    {
        using var b = new SolidBrush(Theme.C(P.MenuBack));
        e.Graphics.FillRectangle(b, e.AffectedBounds);
    }

    protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
    {
        if (e.ToolStrip is not ToolStripDropDown) return;
        // Windows 11: DWM draws the border of the rounded window (colour set in Theme.ApplyPopup). Elsewhere: a plain 1 px frame.
        if (Theme.Win11) return;
        using var pen = new Pen(Theme.C(P.MenuBorder));
        e.Graphics.DrawRectangle(pen, 0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1);
    }

    protected override void OnRenderImageMargin(ToolStripRenderEventArgs e) { }

    protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
    {
        var it = e.Item;
        if (it is KeyHintItem || !it.Enabled || !(it.Selected || it.Pressed)) return;
        float s = Sc(it.Owner!);
        var back = Theme.C(ThemePalette.Mix(P.MenuBack, Accent, P.Dark ? 0.20 : 0.10));
        var r = new RectangleF(1, 1, it.Width - 2, it.Height - 2);
        Theme.FillRound(e.Graphics, r, 5 * s, back);
    }

    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
    {
        var it = e.Item;
        bool shortcut = it is ToolStripMenuItem mi && !string.IsNullOrEmpty(mi.ShortcutKeyDisplayString) && e.Text == mi.ShortcutKeyDisplayString;
        if (it is KeyHintItem hint) { hint.DrawHint(e, P, Accent, Sc(it.Owner!)); return; }
        e.TextColor = Theme.C(!it.Enabled || shortcut ? P.TextMuted : P.Text);
        base.OnRenderItemText(e);
    }

    protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
    {
        float s = Sc(e.Item.Owner!);
        var r = e.ImageRectangle;
        float side = 16 * s;
        var box = new RectangleF(r.X + (r.Width - side) / 2f, r.Y + (r.Height - side) / 2f, side, side);
        Theme.DrawCheck(e.Graphics, box, Theme.C(Accent), s);
    }

    protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
    {
        float s = Sc(e.Item.Owner!);
        int y = e.Item.Height / 2;
        using var pen = new Pen(Theme.C(P.Separator));
        e.Graphics.DrawLine(pen, 6 * s, y, e.Item.Width - 6 * s, y);
    }

    protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e) { e.ArrowColor = Theme.C(P.Text); base.OnRenderArrow(e); }
}

/// <summary>A tray / drop-down menu with Windows 11 geometry. Re-reads the theme every time it opens.</summary>
sealed class ThemedMenu : ContextMenuStrip
{
    readonly bool app;
    public ThemedMenu(bool app = false)
    {
        this.app = app;
        Renderer = new Win11MenuRenderer(app);
        ShowImageMargin = false; ShowCheckMargin = true;
        DropShadowEnabled = true;
        Opening += (_, _) => ApplyMetrics();
        Opened += (_, _) => Theme.ApplyPopup(Handle, app);
    }

    public void ApplyMetrics()
    {
        float s = DeviceDpi / 96f;
        Font = Theme.Font(10f, s);
        Padding = new Padding((int)(4 * s), (int)(4 * s), (int)(4 * s), (int)(4 * s));
        BackColor = Theme.C((app ? Theme.P : Theme.MenuP).MenuBack);
        foreach (ToolStripItem it in Items)
        {
            if (it is ToolStripSeparator) { it.Margin = new Padding(0, (int)(3 * s), 0, (int)(3 * s)); continue; }
            it.Padding = new Padding((int)(8 * s), (int)(7 * s), (int)(10 * s), (int)(7 * s));
            it.Margin = new Padding(0, (int)Math.Max(1, 1 * s), 0, (int)Math.Max(1, 1 * s));
            it.AutoSize = true;
        }
    }

    protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Theme.ApplyPopup(Handle, app); }
}

/// <summary>Not clickable hint in a menu: the key as a "keycap" and a muted description («Pause  исправить выделенное…»).</summary>
sealed class KeyHintItem : ToolStripMenuItem
{
    string key = "", desc = "";
    public void Set(string key, string desc)
    {
        this.key = key; this.desc = desc;
        Text = key + "      " + desc;                // wide enough for the keycap + gap (the real drawing is in Paint)
        AccessibleName = key + " — " + desc;
        ToolTipText = AccessibleName;
    }
    public override bool CanSelect => false;
    protected override void OnClick(EventArgs e) { }

    public void DrawHint(ToolStripItemTextRenderEventArgs e, Palette p, int accent, float s)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var keyFont = Theme.Font(9f, s, FontStyle.Bold);
        var rect = e.TextRectangle;
        int kw = Theme.MeasureW(key, keyFont) + (int)(12 * s), kh = (int)(Theme.MeasureH("Ag", keyFont, 1000) + 4 * s);
        int ky = rect.Y + (rect.Height - kh) / 2;
        var chip = new RectangleF(rect.X, ky, kw, kh);
        Theme.FillRound(g, chip, 4 * s, Theme.C(ThemePalette.Mix(p.MenuBack, accent, p.Dark ? 0.22 : 0.12)), Theme.C(ThemePalette.Mix(p.MenuBack, accent, 0.45)));
        TextRenderer.DrawText(g, key, keyFont, Rectangle.Round(chip), Theme.C(p.Text), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
        var dr = new Rectangle((int)(chip.Right + 8 * s), rect.Y, Math.Max(10, rect.Right - (int)(chip.Right + 8 * s)), rect.Height);
        TextRenderer.DrawText(g, desc, e.TextFont, dr, Theme.C(p.TextMuted), TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
    }
}

// ============================== window controls ==============================

enum LabelKind { Normal, Muted, Danger, Title }

sealed class TLabel : Label
{
    public LabelKind Kind; public bool OnCard;
    public TLabel() { AutoSize = false; UseMnemonic = false; UseCompatibleTextRendering = false; }
    public void Recolor()
    {
        var p = Theme.P;
        ForeColor = Theme.C(Kind switch { LabelKind.Muted => p.TextMuted, LabelKind.Danger => p.Danger, _ => p.Text });
        BackColor = Theme.C(OnCard ? p.Card : p.Window);
    }
}

sealed class ThemedCheck : CheckBox
{
    bool hover;
    public bool OnCard = true;
    public ThemedCheck()
    {
        FlatStyle = FlatStyle.Flat; AutoSize = false; UseVisualStyleBackColor = false; UseMnemonic = false;
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint, true);
    }
    protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var p = Theme.P; var g = e.Graphics; float s = DeviceDpi / 96f;
        g.Clear(Theme.C(OnCard ? p.Card : p.Window));
        g.SmoothingMode = SmoothingMode.AntiAlias;
        int accent = Theme.AppsAccent;
        float bs = 18 * s;
        var lineH = Theme.MeasureH("Ag", Font, 1000);
        var box = new RectangleF(1 * s, (lineH - bs) / 2f + 6 * s, bs, bs);
        if (Checked)
        {
            var fill = Enabled ? Theme.C(accent) : Theme.C(ThemePalette.Mix(accent, OnCard ? p.Card : p.Window, 0.55));
            Theme.FillRound(g, box, 4 * s, fill);
            Theme.DrawCheck(g, box, Theme.C(ThemePalette.OnAccent(accent)), s);
        }
        else Theme.FillRound(g, box, 4 * s, Theme.C(hover && Enabled ? p.Hover : p.Control), Theme.C(Enabled ? (hover ? p.TextMuted : p.ControlBorder) : p.CardBorder), 1.2f * s);
        var tr = new Rectangle((int)(bs + 10 * s), (int)(6 * s), Width - (int)(bs + 10 * s), Height - (int)(6 * s));
        TextRenderer.DrawText(g, Text, Font, tr, Theme.C(Enabled ? p.Text : p.TextMuted),
            TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
        if (Focused && ShowFocusCues)
            Theme.FillRound(g, new RectangleF(box.X - 3 * s, box.Y - 3 * s, box.Width + 6 * s, box.Height + 6 * s), 6 * s, Color.Transparent, Theme.C(accent), 1.5f * s);
    }
}

sealed class ThemedButton : Button
{
    bool hover, down;
    public bool Primary;
    public ThemedButton()
    {
        FlatStyle = FlatStyle.Flat; FlatAppearance.BorderSize = 0; UseVisualStyleBackColor = false; UseMnemonic = false;
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint, true);
    }
    protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hover = false; down = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { down = true; Invalidate(); base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { down = false; Invalidate(); base.OnMouseUp(e); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var p = Theme.P; var g = e.Graphics; float s = DeviceDpi / 96f;
        g.Clear(Theme.C(p.Window));
        int accent = Theme.AppsAccent;
        Color fill, border, text;
        if (Primary)
        {
            int f = !Enabled ? ThemePalette.Mix(accent, p.Window, 0.6) : down ? ThemePalette.Mix(accent, p.Dark ? 0x000000 : 0x000000, 0.25) : hover ? ThemePalette.Mix(accent, p.Dark ? 0x000000 : 0x000000, 0.12) : accent;
            fill = Theme.C(f); border = fill; text = Theme.C(ThemePalette.OnAccent(accent));
        }
        else
        {
            fill = Theme.C(!Enabled ? p.Control : down ? p.Pressed : hover ? p.Hover : p.Control);
            border = Theme.C(p.ControlBorder); text = Theme.C(Enabled ? p.Text : p.TextMuted);
        }
        Theme.FillRound(g, new RectangleF(0, 0, Width, Height), 5 * s, fill, border);
        TextRenderer.DrawText(g, Text, Font, new Rectangle(0, 0, Width, Height), text,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.WordBreak);
        if (Focused && ShowFocusCues)
            Theme.FillRound(g, new RectangleF(2 * s, 2 * s, Width - 4 * s, Height - 4 * s), 4 * s, Color.Transparent, Theme.C(Primary ? ThemePalette.OnAccent(accent) : p.Text), 1.5f * s);
    }
}

/// <summary>A drop-down list in the Windows 11 look (a rounded box with a chevron; the list is a themed menu).</summary>
sealed class DropSelect : Control
{
    public readonly List<string> Items = new();
    int sel; bool hover;
    public event EventHandler? SelectedIndexChanged;
    public int SelectedIndex { get => sel; set { value = Math.Clamp(value, 0, Math.Max(Items.Count - 1, 0)); if (value == sel) return; sel = value; Invalidate(); SelectedIndexChanged?.Invoke(this, EventArgs.Empty); } }
    public void SetIndexSilently(int i) { sel = Math.Clamp(i, 0, Math.Max(Items.Count - 1, 0)); Invalidate(); }

    public DropSelect()
    {
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.Selectable, true);
        TabStop = true;
    }
    protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
    protected override void OnMouseDown(MouseEventArgs e) { Focus(); Open(); base.OnMouseDown(e); }
    protected override bool IsInputKey(Keys k) => k is Keys.Down or Keys.Up || base.IsInputKey(k);
    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode is Keys.Space or Keys.Enter or Keys.F4 || (e.Alt && e.KeyCode == Keys.Down)) { Open(); e.Handled = true; }
        else if (e.KeyCode == Keys.Down) { SelectedIndex = sel + 1; e.Handled = true; }
        else if (e.KeyCode == Keys.Up) { SelectedIndex = sel - 1; e.Handled = true; }
        base.OnKeyDown(e);
    }

    void Open()
    {
        var m = new ThemedMenu(true) { MinimumSize = new Size(Width, 0) };
        for (int i = 0; i < Items.Count; i++)
        {
            int idx = i;
            m.Items.Add(new ToolStripMenuItem(Items[i], null, (_, _) => SelectedIndex = idx) { Checked = i == sel });
        }
        m.Closed += (_, _) => BeginInvoke(() => m.Dispose());
        m.ApplyMetrics();
        m.Show(this, new Point(0, Height + (int)(2 * DeviceDpi / 96f)));
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var p = Theme.P; var g = e.Graphics; float s = DeviceDpi / 96f;
        g.Clear(Theme.C(p.Card));
        Theme.FillRound(g, new RectangleF(0, 0, Width, Height), 5 * s, Theme.C(hover ? p.Hover : p.Control), Theme.C(Focused ? Theme.AppsAccent : p.ControlBorder), Focused ? 1.6f * s : 1f);
        var tr = new Rectangle((int)(10 * s), 0, Width - (int)(34 * s), Height);
        TextRenderer.DrawText(g, sel < Items.Count ? Items[sel] : "", Font, tr, Theme.C(p.Text),
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
        // chevron
        g.SmoothingMode = SmoothingMode.AntiAlias;
        float cx = Width - 16 * s, cy = Height / 2f;
        using var pen = new Pen(Theme.C(p.TextMuted), 1.6f * s) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
        g.DrawLines(pen, new[] { new PointF(cx - 4 * s, cy - 2 * s), new PointF(cx, cy + 2 * s), new PointF(cx + 4 * s, cy - 2 * s) });
    }
}

/// <summary>A "pill" with a text and a cross (a custom key combination that can be removed).</summary>
sealed class Chip : Control
{
    bool hover, hoverX;
    public event EventHandler? Removed;
    public Chip() { SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.Selectable, true); TabStop = true; Cursor = Cursors.Hand; }
    public int PreferredWidth() => Theme.MeasureW(Text, Font) + (int)(46 * DeviceDpi / 96f);
    RectangleF XRect => new(Width - 26 * DeviceDpi / 96f, 0, 26 * DeviceDpi / 96f, Height);
    protected override void OnMouseMove(MouseEventArgs e) { bool hx = XRect.Contains(e.Location); if (hx != hoverX || !hover) { hoverX = hx; hover = true; Invalidate(); } base.OnMouseMove(e); }
    protected override void OnMouseLeave(EventArgs e) { hover = hoverX = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { if (XRect.Contains(e.Location)) Removed?.Invoke(this, EventArgs.Empty); base.OnMouseDown(e); }
    protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode is Keys.Delete or Keys.Back) { Removed?.Invoke(this, EventArgs.Empty); e.Handled = true; } base.OnKeyDown(e); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
    protected override void OnPaint(PaintEventArgs e)
    {
        var p = Theme.P; var g = e.Graphics; float s = DeviceDpi / 96f; int accent = Theme.AppsAccent;
        g.Clear(Theme.C(p.Card));
        Theme.FillRound(g, new RectangleF(0, 0, Width, Height), Height / 2f, Theme.C(ThemePalette.Mix(p.Card, accent, p.Dark ? 0.18 : 0.09)), Theme.C(Focused ? accent : ThemePalette.Mix(p.Card, accent, 0.4)));
        TextRenderer.DrawText(g, Text, Font, new Rectangle((int)(14 * s), 0, Width - (int)(40 * s), Height), Theme.C(p.Text),
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
        var xr = XRect; float cx = xr.X + xr.Width / 2f - 1 * s, cy = Height / 2f, d = 3.2f * s;
        if (hoverX) Theme.FillRound(g, new RectangleF(cx - 9 * s, cy - 9 * s, 18 * s, 18 * s), 9 * s, Theme.C(p.Hover));
        using var pen = new Pen(Theme.C(hoverX ? p.Text : p.TextMuted), 1.5f * s) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        g.DrawLine(pen, cx - d, cy - d, cx + d, cy + d); g.DrawLine(pen, cx - d, cy + d, cx + d, cy - d);
    }
}

// ============================== base window ==============================

/// <summary>A window in the Windows 11 look: system theme on the fly, rounded corners, dark title bar, Mica, DPI-aware layout rebuilt on every DPI change.</summary>
abstract class ThemedForm : Form
{
    protected float S => DeviceDpi / 96f;
    protected readonly List<Rectangle> cards = new();

    protected ThemedForm()
    {
        AutoScaleMode = AutoScaleMode.None;
        FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false; MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        DoubleBuffered = true;
        Theme.Changed += OnThemeChanged;
    }

    protected abstract void BuildUi();
    protected Font F(float pt = 9.5f, FontStyle st = FontStyle.Regular) => Theme.Font(pt, S, st);

    protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Theme.ApplyWindow(Handle); }
    protected override void OnLoad(EventArgs e) { base.OnLoad(e); Retheme(); }

    protected virtual void BeforeRebuild() { }

    protected void Rebuild()
    {
        BeforeRebuild();
        SuspendLayout();
        foreach (Control c in Controls.Cast<Control>().ToList()) { Controls.Remove(c); c.Dispose(); }
        cards.Clear();
        Font = F();
        BuildUi();
        Retheme();
        ResumeLayout(true);
        Invalidate(true);
    }

    void OnThemeChanged() { if (!IsDisposed) Retheme(); }

    void Retheme()
    {
        BackColor = Theme.C(Theme.P.Window);
        if (IsHandleCreated) Theme.ApplyWindow(Handle);
        Recolor(this);
        Invalidate(true);
    }

    void Recolor(Control root)
    {
        foreach (Control c in root.Controls)
        {
            if (c is TLabel l) l.Recolor();
            else if (c is TextBox tb) { tb.BackColor = Theme.C(Theme.P.Card); tb.ForeColor = Theme.C(Theme.P.Text); if (tb.IsHandleCreated) Theme.ApplyControl(tb.Handle); }
            else c.Invalidate();
            if (c.HasChildren) Recolor(c);
        }
    }

    protected override void OnDpiChanged(DpiChangedEventArgs e) { base.OnDpiChanged(e); BeginInvoke(Rebuild); }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var p = Theme.P;
        foreach (var r in cards) Theme.FillRound(e.Graphics, r, 8 * S, Theme.C(p.Card), Theme.C(p.CardBorder));
    }

    protected override void Dispose(bool disposing) { if (disposing) Theme.Changed -= OnThemeChanged; base.Dispose(disposing); }

    // ---------- layout helpers (all sizes are measured, so nothing is cut off at any scale)
    protected TLabel AddLabel(string text, int x, int y, int w, LabelKind kind = LabelKind.Normal, bool onCard = false, float pt = 9.5f, FontStyle st = FontStyle.Regular)
    {
        var f = F(pt, st);
        var l = new TLabel { Text = text, Kind = kind, OnCard = onCard, Font = f, Left = x, Top = y, Width = w, Height = Theme.MeasureH(text, f, w) };
        Controls.Add(l); return l;
    }

    /// <summary>Re-measures a label after its text changed.</summary>
    protected static void Refit(TLabel l) => l.Height = Theme.MeasureH(l.Text, l.Font, l.Width);

    protected ThemedButton AddButton(string text, int right, int y, bool primary, DialogResult dr = DialogResult.None, int minW = 88)
    {
        var f = F();
        int w = Math.Max((int)(minW * S), Theme.MeasureW(text, f) + (int)(32 * S)), h = (int)(34 * S);
        var b = new ThemedButton { Text = text, Primary = primary, Font = f, DialogResult = dr, Width = w, Height = h, Left = right - w, Top = y };
        Controls.Add(b); return b;
    }

    /// <summary>Shrinks the window to the work area (with a scroll bar) when the content is taller than the screen.</summary>
    protected void FitClient(int w, int h)
    {
        var wa = Screen.FromControl(this).WorkingArea;
        int maxH = (int)(wa.Height * 0.92) - (int)(48 * S);
        if (h > maxH) { AutoScroll = true; AutoScrollMinSize = new Size(w - 1, h); ClientSize = new Size(w + SystemInformation.VerticalScrollBarWidth, maxH); }
        else { AutoScroll = false; ClientSize = new Size(w, h); }
    }
}
