// SmartumSwitch for Windows — Windows 11 look: system theme (light/dark), accent colour, fonts, DWM window attributes.
// Copyright (c) 2026 smARTum. MIT License. No third-party libraries: only the system's own dwmapi / uxtheme / GDI+.
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using SmartumSwitch.Core;

namespace SmartumSwitch;

static class Theme
{
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);
    [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)] static extern int SetWindowTheme(IntPtr hwnd, string? app, string? list);

    const int DWMWA_USE_IMMERSIVE_DARK_MODE_OLD = 19, DWMWA_USE_IMMERSIVE_DARK_MODE = 20,
              DWMWA_WINDOW_CORNER_PREFERENCE = 33, DWMWA_BORDER_COLOR = 34, DWMWA_CAPTION_COLOR = 35, DWMWA_TEXT_COLOR = 36,
              DWMWA_SYSTEMBACKDROP_TYPE = 38;
    const int DWMWCP_ROUND = 2, DWMSBT_MAINWINDOW = 2;

    /// <summary>Windows 11 (build 22000+): rounded windows. Windows 10 and older: everything still works, with square corners.</summary>
    public static readonly bool Win11 = Environment.OSVersion.Version.Build >= 22000;
    /// <summary>Windows 11 22H2 (22621+): Mica in the title bar.</summary>
    public static readonly bool Mica = Environment.OSVersion.Version.Build >= 22621;

    public static bool AppsDark { get; private set; }
    public static bool SystemDark { get; private set; }
    static uint? accentRaw;
    public static int AppsAccent => ThemePalette.AccentFromDwm(accentRaw, AppsDark);
    public static int SystemAccent => ThemePalette.AccentFromDwm(accentRaw, SystemDark);
    public static Palette P => ThemePalette.Get(AppsDark);
    public static Palette MenuP => ThemePalette.Get(SystemDark);

    /// <summary>Raised on the UI thread when the system theme or accent colour changed.</summary>
    public static event Action? Changed;
    static Control? ui;

    public static void Init(Control uiControl)
    {
        ui = uiControl;
        Read();
        try { SystemEvents.UserPreferenceChanged += (_, _) => Refresh(); } catch { }
    }

    static void Read()
    {
        try
        {
            using var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            AppsDark = k?.GetValue("AppsUseLightTheme") is int a && a == 0;
            SystemDark = k?.GetValue("SystemUsesLightTheme") is int s && s == 0;
        }
        catch { AppsDark = SystemDark = false; }
        try
        {
            using var d = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\DWM");
            accentRaw = d?.GetValue("AccentColor") is int v ? unchecked((uint)v) : null;
        }
        catch { accentRaw = null; }
    }

    /// <summary>Re-reads the registry; if something changed, tells everybody (menus and windows follow on the fly).</summary>
    public static void Refresh()
    {
        var before = (AppsDark, SystemDark, accentRaw);
        Read();
        if (before == (AppsDark, SystemDark, accentRaw)) return;
        void Fire() { try { Changed?.Invoke(); } catch { } }
        if (ui != null && ui.IsHandleCreated && ui.InvokeRequired) ui.BeginInvoke(Fire); else Fire();
    }

    // ---------- colours / fonts
    public static Color C(int rgb) => Color.FromArgb(255, (rgb >> 16) & 255, (rgb >> 8) & 255, rgb & 255);
    public static Color C(int rgb, int alpha) => Color.FromArgb(alpha, (rgb >> 16) & 255, (rgb >> 8) & 255, rgb & 255);

    static string? family;
    public static string Family
    {
        get
        {
            if (family != null) return family;
            try
            {
                using var fc = new InstalledFontCollection();
                var names = fc.Families.Select(f => f.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
                family = names.Contains("Segoe UI Variable Text") ? "Segoe UI Variable Text" : names.Contains("Segoe UI") ? "Segoe UI" : SystemFonts.MessageBoxFont?.FontFamily.Name ?? "Microsoft Sans Serif";
            }
            catch { family = "Segoe UI"; }
            return family;
        }
    }

    static readonly Dictionary<(float, FontStyle), Font> fonts = new();
    /// <summary>Font of the given size in points at the given DPI scale (pixel units, so measuring and drawing always agree).</summary>
    public static Font Font(float pt, float scale, FontStyle style = FontStyle.Regular)
    {
        float px = (float)Math.Round(pt * 96f / 72f * scale, 1);
        if (fonts.TryGetValue((px, style), out var f)) return f;
        return fonts[(px, style)] = new Font(Family, px, style, GraphicsUnit.Pixel);
    }

    // ---------- drawing helpers
    public static GraphicsPath RoundPath(RectangleF r, float rad)
    {
        var p = new GraphicsPath();
        float d = Math.Min(rad * 2, Math.Min(r.Width, r.Height));
        if (d < 1) { p.AddRectangle(r); return p; }
        p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure(); return p;
    }

    public static void FillRound(Graphics g, RectangleF r, float rad, Color fill, Color? border = null, float bw = 1f)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var rr = new RectangleF(r.X + 0.5f, r.Y + 0.5f, r.Width - 1f, r.Height - 1f);
        using var path = RoundPath(rr, rad);
        using (var b = new SolidBrush(fill)) g.FillPath(b, path);
        if (border is { } c) { using var pen = new Pen(c, bw); g.DrawPath(pen, path); }
    }

    public static void DrawCheck(Graphics g, RectangleF box, Color c, float s)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var pen = new Pen(c, Math.Max(1.6f, 1.7f * s)) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
        g.DrawLines(pen, new[]
        {
            new PointF(box.X + box.Width * 0.24f, box.Y + box.Height * 0.54f),
            new PointF(box.X + box.Width * 0.43f, box.Y + box.Height * 0.72f),
            new PointF(box.X + box.Width * 0.77f, box.Y + box.Height * 0.30f),
        });
    }

    public static int MeasureH(string text, Font f, int width) =>
        TextRenderer.MeasureText(text, f, new Size(Math.Max(width, 10), 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding).Height + 2;

    public static int MeasureW(string text, Font f) =>
        TextRenderer.MeasureText(text, f, new Size(int.MaxValue / 2, 0), TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine).Width + 2;

    // ---------- DWM
    static void Dwm(IntPtr h, int attr, int v) { try { DwmSetWindowAttribute(h, attr, ref v, 4); } catch { } }

    static int Bgr(int rgb) => ((rgb & 255) << 16) | (rgb & 0xFF00) | ((rgb >> 16) & 255);

    /// <summary>Dark title bar, rounded corners, Mica (22H2+). Every call is optional: an unsupported attribute is silently ignored.</summary>
    public static void ApplyWindow(IntPtr h)
    {
        if (h == IntPtr.Zero) return;
        bool dark = AppsDark;
        Dwm(h, DWMWA_USE_IMMERSIVE_DARK_MODE, dark ? 1 : 0);
        Dwm(h, DWMWA_USE_IMMERSIVE_DARK_MODE_OLD, dark ? 1 : 0);
        if (!Win11) return;
        Dwm(h, DWMWA_WINDOW_CORNER_PREFERENCE, DWMWCP_ROUND);
        if (Mica) Dwm(h, DWMWA_SYSTEMBACKDROP_TYPE, DWMSBT_MAINWINDOW);   // Mica in the title bar; the client area is our own opaque colour
        else
        {   // 22000–22620: no Mica API — paint the title bar in the window colour
            Dwm(h, DWMWA_CAPTION_COLOR, Bgr(P.Window));
            Dwm(h, DWMWA_TEXT_COLOR, Bgr(P.Text));
        }
        Dwm(h, DWMWA_BORDER_COLOR, Bgr(P.CardBorder));
    }

    /// <summary>Rounded corners and a border in the menu colour for a popup (the tray menu and drop-downs).</summary>
    public static void ApplyPopup(IntPtr h, bool app)
    {
        if (h == IntPtr.Zero) return;
        var p = app ? P : MenuP;
        Dwm(h, DWMWA_USE_IMMERSIVE_DARK_MODE, p.Dark ? 1 : 0);
        if (!Win11) return;
        Dwm(h, DWMWA_WINDOW_CORNER_PREFERENCE, DWMWCP_ROUND);
        Dwm(h, DWMWA_BORDER_COLOR, Bgr(p.MenuBorder));
    }

    /// <summary>Dark scrollbars / edit boxes on Windows 10 1903+ and 11; a harmless no-op elsewhere.</summary>
    public static void ApplyControl(IntPtr h)
    {
        if (h == IntPtr.Zero) return;
        try { SetWindowTheme(h, AppsDark ? "DarkMode_Explorer" : "Explorer", null); } catch { }
    }
}
