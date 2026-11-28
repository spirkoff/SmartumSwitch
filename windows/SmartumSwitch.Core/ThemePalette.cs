// SmartumSwitch — colours of the Windows 11 look (light / dark). Pure numbers, no System.Drawing: testable on any OS.
// Copyright (c) 2026 smARTum. MIT License.
namespace SmartumSwitch.Core;

/// <summary>All colours as 0xRRGGBB.</summary>
public sealed record Palette(
    bool Dark,
    int Window,        // window background (Mica-like)
    int Card,          // «card» surface inside a window / menu background
    int CardBorder,
    int Text,
    int TextMuted,
    int Hover,         // hover on a menu item / button
    int Pressed,
    int Control,       // button / dropdown face
    int ControlBorder,
    int Danger,
    int MenuBack,
    int MenuBorder,
    int Separator);

public static class ThemePalette
{
    public const int DefaultAccent = 0x0067C0;     // Windows 11 default light-theme blue (fallback)
    public const int DefaultAccentDark = 0x60CDFF; // default dark-theme accent

    public static readonly Palette Light = new(false,
        Window: 0xF3F3F3, Card: 0xFBFBFB, CardBorder: 0xE5E5E5, Text: 0x1A1A1A, TextMuted: 0x616161,
        Hover: 0xEAEAEA, Pressed: 0xDEDEDE, Control: 0xFDFDFD, ControlBorder: 0xD1D1D1, Danger: 0xC42B1C,
        MenuBack: 0xFCFCFC, MenuBorder: 0xD9D9D9, Separator: 0xE5E5E5);

    public static readonly Palette Dark = new(true,
        Window: 0x202020, Card: 0x2B2B2B, CardBorder: 0x3A3A3A, Text: 0xFFFFFF, TextMuted: 0xA6A6A6,
        Hover: 0x3A3A3A, Pressed: 0x333333, Control: 0x323232, ControlBorder: 0x4A4A4A, Danger: 0xFF99A4,
        MenuBack: 0x2C2C2C, MenuBorder: 0x454545, Separator: 0x404040);

    public static Palette Get(bool dark) => dark ? Dark : Light;

    /// <summary>HKCU\Software\Microsoft\Windows\DWM\AccentColor is 0xAABBGGRR → 0xRRGGBB. Null/garbage → fallback.</summary>
    public static int AccentFromDwm(uint? abgr, bool dark)
    {
        if (abgr is not { } v) return dark ? DefaultAccentDark : DefaultAccent;
        int r = (int)(v & 0xFF), g = (int)((v >> 8) & 0xFF), b = (int)((v >> 16) & 0xFF);
        int rgb = (r << 16) | (g << 8) | b;
        if (rgb == 0) return dark ? DefaultAccentDark : DefaultAccent;
        return Legible(rgb, dark);
    }

    static double Lum(int rgb)
    {
        double F(int c) { double x = c / 255.0; return x <= 0.03928 ? x / 12.92 : Math.Pow((x + 0.055) / 1.055, 2.4); }
        return 0.2126 * F((rgb >> 16) & 255) + 0.7152 * F((rgb >> 8) & 255) + 0.0722 * F(rgb & 255);
    }

    /// <summary>Keeps the accent readable on the background: lightens it on dark, darkens it on light.</summary>
    public static int Legible(int rgb, bool dark)
    {
        double bg = Lum(dark ? Dark.Card : Light.Card);
        for (int i = 0; i < 12; i++)
        {
            double l = Lum(rgb), ratio = (Math.Max(l, bg) + 0.05) / (Math.Min(l, bg) + 0.05);
            if (ratio >= 3.0) break;
            rgb = Mix(rgb, dark ? 0xFFFFFF : 0x000000, 0.12);
        }
        return rgb;
    }

    /// <summary>White or near-black text for a button painted with this colour.</summary>
    public static int OnAccent(int rgb) => Lum(rgb) > 0.4 ? 0x000000 : 0xFFFFFF;

    public static int Mix(int a, int b, double t)
    {
        int M(int sh) { int x = (a >> sh) & 255, y = (b >> sh) & 255; return (int)Math.Round(x + (y - x) * t); }
        return (M(16) << 16) | (M(8) << 8) | M(0);
    }
}
