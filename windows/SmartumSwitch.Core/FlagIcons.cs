// SmartumSwitch tray icons: own vector flags (Russia, USA) rasterised in pure C# (no System.Drawing, no third-party art).
// Copyright (c) 2026 smARTum. MIT License.
using System.IO.Compression;

namespace SmartumSwitch.Core;

public static class FlagIcons
{
    /// <summary>Flag box height (px, outline included) per icon size; heights are chosen so stripes fall on whole pixels.</summary>
    public static int FlagHeight(string kind, int size) => kind switch
    {
        "ru" => size switch { <= 16 => 11, <= 20 => 14, <= 24 => 17, _ => 23 },     // inner height 9/12/15/21 = 3 equal stripes
        "en" => size switch { <= 16 => 12, <= 20 => 15, <= 24 => 16, _ => 23 },     // inner 10/13/14/21 = 5/13/7/7 stripes
        _ => size switch { <= 16 => 11, <= 20 => 14, <= 24 => 17, _ => 23 },
    };

    /// <summary>kind: "ru", "en" (USA) or "none" (neutral). Returns size*size BGRA pixels (not premultiplied).</summary>
    public static byte[] Render(string kind, int size, bool muted)
    {
        const int SS = 6;                                     // supersampling per axis (only corners / stars need it)
        int W = size, H = size, fh = FlagHeight(kind, size);
        int x0 = 0, y0 = (H - fh) / 2;
        double rad = size >= 24 ? 1.6 : 1.1;                   // corner radius
        var px = new byte[W * H * 4];
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                double r = 0, g = 0, b = 0, a = 0;
                for (int sy = 0; sy < SS; sy++)
                    for (int sx = 0; sx < SS; sx++)
                    {
                        double u = x + (sx + 0.5) / SS, v = y + (sy + 0.5) / SS;
                        var c = Sample(kind, u, v, x0, y0, W, fh, rad, size);
                        r += c.r * c.a; g += c.g * c.a; b += c.b * c.a; a += c.a;
                    }
                double A = a / (SS * SS);
                if (a > 0) { r /= a; g /= a; b /= a; }
                if (muted)
                {
                    double lum = 0.299 * r + 0.587 * g + 0.114 * b;
                    double m = 0.62 * lum + 0.38 * 170;     // grey, lifted so dark stripes stay readable
                    r = g = b = m; A *= 0.92;
                }
                int i = (y * W + x) * 4;
                px[i] = (byte)Math.Clamp(Math.Round(b), 0, 255); px[i + 1] = (byte)Math.Clamp(Math.Round(g), 0, 255);
                px[i + 2] = (byte)Math.Clamp(Math.Round(r), 0, 255); px[i + 3] = (byte)Math.Clamp(Math.Round(A * 255), 0, 255);
            }
        return px;
    }

    record struct C(double r, double g, double b, double a);
    static readonly C White = new(255, 255, 255, 1), RuBlue = new(0, 57, 166, 1), RuRed = new(213, 43, 30, 1),
        UsRed = new(191, 10, 48, 1), UsBlue = new(10, 49, 97, 1), Outline = new(38, 38, 46, 1), Clear = new(0, 0, 0, 0),
        Neutral = new(88, 101, 120, 1);

    static C Sample(string kind, double u, double v, int x0, int y0, int w, int h, double rad, int size)
    {
        if (!InRoundRect(u, v, x0, y0, w, h, rad)) return Clear;
        double iu = u - x0 - 1, iv = v - y0 - 1;               // coordinates inside the 1-px outline
        int iw = w - 2, ih = h - 2;
        if (iu < 0 || iv < 0 || iu >= iw || iv >= ih) return Outline;
        switch (kind)
        {
            case "ru": { int s = (int)(iv * 3 / ih); return s == 0 ? White : s == 1 ? RuBlue : RuRed; }
            case "en": return Usa(iu, iv, iw, ih, size);
            default: return Neutral;
        }
    }

    // Canton dots (inner-pixel coordinates of the canton) for small sizes, so every dot is one whole pixel.
    static readonly (int x, int y)[] Dots16 = { (1, 1), (3, 1), (5, 1), (2, 3), (4, 3) };
    static readonly (int x, int y)[] Dots20 = { (1, 1), (3, 1), (5, 1), (2, 3), (4, 3), (6, 3), (1, 5), (3, 5), (5, 5) };
    static readonly (int x, int y)[] Dots24 = { (1, 1), (3, 1), (5, 1), (7, 1), (2, 3), (4, 3), (6, 3), (8, 3), (1, 5), (3, 5), (5, 5), (7, 5) };

    static readonly (double x, double y)[] Stars32 =
    {
        (2.5, 2.6), (5.5, 2.6), (8.5, 2.6), (11.5, 2.6),
        (4.0, 6.0), (7.0, 6.0), (10.0, 6.0),
        (2.5, 9.4), (5.5, 9.4), (8.5, 9.4), (11.5, 9.4),
    };

    static C Usa(double iu, double iv, int iw, int ih, int size)
    {
        int stripes = size <= 16 ? 5 : size <= 20 ? 13 : 7;
        int cantonRows = size <= 16 ? 3 : size <= 20 ? 7 : 4;
        int cantonW = size <= 16 ? 7 : size <= 20 ? 8 : size <= 24 ? 10 : 14;
        double stripeH = (double)ih / stripes;
        double cantonH = stripeH * cantonRows;
        if (iu < cantonW && iv < cantonH)
        {
            if (size >= 32)
            {
                // small five-point stars on a staggered grid (3 px pitch)
                foreach (var (sx, sy) in Stars32)
                    if (Math.Abs(iu - sx) < 1.8 && Math.Abs(iv - sy) < 1.8 && InStar(iu - sx, iv - sy, 1.45)) return White;
                return UsBlue;
            }
            var dots = size <= 16 ? Dots16 : size <= 20 ? Dots20 : Dots24;
            int ix = (int)Math.Floor(iu), iy = (int)Math.Floor(iv);
            foreach (var d in dots) if (d.x == ix && d.y == iy) return White;
            return UsBlue;
        }
        int s = (int)Math.Min(stripes - 1, Math.Floor(iv / stripeH));
        return s % 2 == 0 ? UsRed : White;
    }

    static bool InStar(double x, double y, double r)
    {
        // 5-point star, point up; polygon test on 10 vertices
        var pts = new (double x, double y)[10];
        for (int i = 0; i < 10; i++)
        {
            double ang = -Math.PI / 2 + i * Math.PI / 5, rad = i % 2 == 0 ? r : r * 0.40;
            pts[i] = (rad * Math.Cos(ang), rad * Math.Sin(ang));
        }
        bool inside = false;
        for (int i = 0, j = 9; i < 10; j = i++)
            if ((pts[i].y > y) != (pts[j].y > y) && x < (pts[j].x - pts[i].x) * (y - pts[i].y) / (pts[j].y - pts[i].y) + pts[i].x) inside = !inside;
        return inside;
    }

    static bool InRoundRect(double u, double v, double x, double y, double w, double h, double r)
    {
        if (u < x || u > x + w || v < y || v > y + h) return false;
        double cx = u < x + r ? x + r : u > x + w - r ? x + w - r : u;
        double cy = v < y + r ? y + r : v > y + h - r ? y + h - r : v;
        double dx = u - cx, dy = v - cy;
        return dx * dx + dy * dy <= r * r;
    }

    // ---------- preview helpers (PNG writer, pure managed) ----------
    public static byte[] Png(byte[] bgra, int w, int h, int scale = 1)
    {
        int W = w * scale, H = h * scale;
        var raw = new byte[(W * 4 + 1) * H];
        for (int y = 0; y < H; y++)
        {
            raw[y * (W * 4 + 1)] = 0;
            for (int x = 0; x < W; x++)
            {
                int s = ((y / scale) * w + x / scale) * 4, d = y * (W * 4 + 1) + 1 + x * 4;
                raw[d] = bgra[s + 2]; raw[d + 1] = bgra[s + 1]; raw[d + 2] = bgra[s]; raw[d + 3] = bgra[s + 3];
            }
        }
        using var ms = new MemoryStream();
        ms.Write(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 });
        void Chunk(string type, byte[] data)
        {
            var len = BitConverter.GetBytes((uint)data.Length); if (BitConverter.IsLittleEndian) Array.Reverse(len);
            ms.Write(len);
            var td = new byte[4 + data.Length]; System.Text.Encoding.ASCII.GetBytes(type).CopyTo(td, 0); data.CopyTo(td, 4);
            ms.Write(td);
            var crc = BitConverter.GetBytes(Crc32(td)); if (BitConverter.IsLittleEndian) Array.Reverse(crc);
            ms.Write(crc);
        }
        var ihdr = new byte[13];
        void BE(int off, int v) { ihdr[off] = (byte)(v >> 24); ihdr[off + 1] = (byte)(v >> 16); ihdr[off + 2] = (byte)(v >> 8); ihdr[off + 3] = (byte)v; }
        BE(0, W); BE(4, H); ihdr[8] = 8; ihdr[9] = 6;
        Chunk("IHDR", ihdr);
        using (var z = new MemoryStream())
        {
            using (var ds = new ZLibStream(z, CompressionLevel.Optimal, true)) ds.Write(raw);
            Chunk("IDAT", z.ToArray());
        }
        Chunk("IEND", Array.Empty<byte>());
        return ms.ToArray();
    }

    static uint Crc32(byte[] d)
    {
        uint c = 0xFFFFFFFF;
        foreach (var b in d) { c ^= b; for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? (c >> 1) ^ 0xEDB88320 : c >> 1; }
        return ~c;
    }
}
