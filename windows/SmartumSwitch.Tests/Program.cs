// Runs core/tests/cases.json against the .NET core. Exit code 0 = all passed.
using System.Text.Json;
using SmartumSwitch.Core;

if (args.Length >= 2 && args[0] == "--icons") return IconPreview.Run(args[1]);
var dir = Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "core", "tests");
var files = args.Length > 0 ? args : new[] { Path.Combine(dir, "cases.json"), Path.Combine(dir, "cases_022.json") };
var sw = System.Diagnostics.Stopwatch.StartNew();
var j = new Judge();
Console.WriteLine($"dictionaries loaded in {sw.ElapsedMilliseconds} ms");
int bad = 0, n = 0; sw.Restart();
foreach (var c in files.SelectMany(f => JsonDocument.Parse(File.ReadAllText(f)).RootElement.EnumerateArray().ToList()))
{
    n++;
    string shown = c.GetProperty("shown").GetString()!, L = c.GetProperty("layout").GetString()!;
    bool exp = c.GetProperty("fix").GetBoolean();
    string other = Layout.Retype(shown, L);
    var (fix, why) = j.ShouldFix(shown, other, L, Judge.Other(L));
    bool okRes = !fix || other == c.GetProperty("result").GetString();
    if (fix != exp || !okRes) { bad++; Console.WriteLine($"  FAIL {shown} ({L}) expected fix={exp} got {fix} ({why})"); }
}
Console.WriteLine($"dotnet-core: {n - bad}/{n} passed, {sw.Elapsed.TotalMilliseconds / Math.Max(n, 1):F2} ms per word");
// layout sanity: scan code -> render
var keys = "ghbdtn".Select(ch => (Layout.EnLower.IndexOf(ch), false)).ToList();
var r1 = Layout.Render(keys, "ru", false); var r2 = Layout.Convert("ghbdtn, rfr ltkf?").text;
Console.WriteLine($"render: {r1} | convert: {r2}");
if (r1 != "привет" || r2 != "приветб как дела,") bad++;

// ---- layout-switch keys (0.4.0)
bad += LayoutKeysTests.Run();
// ---- 0.4.1: brands, CamelCase, lone letters, theme colours
bad += WordTests.Run(j);
bad += ThemeTests.Run();
return bad == 0 ? 0 : 1;

static class IconPreview
{
    public static int Run(string outDir)
    {
        Directory.CreateDirectory(outDir);
        int bad = 0;
        foreach (var kind in new[] { "ru", "en", "none" })
            foreach (var muted in new[] { false, true })
                foreach (var size in new[] { 16, 20, 24, 32 })
                {
                    var px = FlagIcons.Render(kind, size, muted);
                    string name = $"{kind}{(muted ? "-muted" : "")}-{size}";
                    File.WriteAllBytes(Path.Combine(outDir, name + ".png"), FlagIcons.Png(px, size, size));
                    File.WriteAllBytes(Path.Combine(outDir, name + "@x8.png"), FlagIcons.Png(px, size, size, 8));
                }
        // pixel sanity at every size: stripe colours (centre column) and muted = grey
        foreach (var size in new[] { 16, 20, 24, 32 })
        {
            (int r, int g, int b, int a) P(byte[] px, int x, int y) { int i = (y * size + x) * 4; return (px[i + 2], px[i + 1], px[i], px[i + 3]); }
            int fh = FlagIcons.FlagHeight("ru", size), y0 = (size - fh) / 2, ih = fh - 2;
            var ru = FlagIcons.Render("ru", size, false);
            var top = P(ru, size / 2, y0 + 1 + ih / 6); var mid = P(ru, size / 2, y0 + 1 + ih / 2); var bot = P(ru, size / 2, y0 + 1 + ih - 1 - ih / 6);
            bool ok = top.r > 240 && top.g > 240 && top.b > 240 && mid.b > 150 && mid.r < 30 && bot.r > 200 && bot.g < 60 && bot.b < 50;
            Console.WriteLine($"ru {size}px (flag {size}x{fh}): top={top} mid={mid} bot={bot} -> {(ok ? "ok" : "FAIL")}"); if (!ok) bad++;
            int fe = FlagIcons.FlagHeight("en", size), ye = (size - fe) / 2;
            var us = FlagIcons.Render("en", size, false);
            var red = P(us, size - 4, ye + 1 + 0); var blue = P(us, 1 + 0, ye + 1 + 0);   // first stripe is red; canton corner is blue
            bool ok2 = red.r > 170 && red.g < 40 && blue.b > 80 && blue.r < 30;
            Console.WriteLine($"en {size}px (flag {size}x{fe}): firstStripe={red} cantonCorner={blue} -> {(ok2 ? "ok" : "FAIL")}"); if (!ok2) bad++;
            var mu = FlagIcons.Render("ru", size, true); var m = P(mu, size / 2, y0 + 1 + ih / 2);
            bool ok3 = Math.Abs(m.r - m.g) < 2 && Math.Abs(m.g - m.b) < 2 && m.a > 200;
            Console.WriteLine($"ru-muted {size}px: mid={m} -> {(ok3 ? "ok" : "FAIL")}"); if (!ok3) bad++;
        }
        Console.WriteLine($"icons: {(bad == 0 ? "all ok" : bad + " failed")} -> {outDir}");
        return bad == 0 ? 0 : 1;
    }
}

static class LayoutKeysTests
{
    static int bad, n;
    static void Eq<T>(string what, T got, T want)
    {
        n++;
        if (!EqualityComparer<T>.Default.Equals(got, want)) { bad++; Console.WriteLine($"  FAIL keys: {what}: got [{got}] want [{want}]"); }
    }
    static string Run1(string conf, params (uint vk, bool down)[] ev)
    {
        var m = new HotkeyMatcher { Keys = LayoutKeys.ParseList(conf) };
        var o = new System.Text.StringBuilder();
        foreach (var (vk, d) in ev) { var (f, sw) = m.Feed(vk, d); o.Append(f ? "F" : "-").Append(sw ? "S" : "-").Append(' '); }
        return o.ToString().Trim();
    }
    static string RunT(string conf, params (uint vk, bool down, uint t)[] ev)
    {
        var m = new HotkeyMatcher { Keys = LayoutKeys.ParseList(conf) };
        var o = new System.Text.StringBuilder();
        foreach (var (vk, d, t) in ev) { var (f, sw) = m.Feed(vk, d, t); o.Append(f ? "F" : "-").Append(sw ? "S" : "-").Append(' '); }
        return o.ToString().Trim();
    }
    public static int Run()
    {
        bad = 0; n = 0;
        Eq("default", LayoutKeys.Join(LayoutKeys.ReadConf(null)), "Alt+Shift");
        Eq("parse list", LayoutKeys.Join(LayoutKeys.ParseList("Alt+Shift, caps lock; Right Ctrl, ctrl+alt+l, мусор, Alt+Shift")), "Alt+Shift, CapsLock, RightCtrl, Ctrl+Alt+L");
        Eq("win space", LayoutKeys.Parse("Win+Space")!.OsNative, true);
        Eq("win+пробел", LayoutKeys.Parse("Win + Пробел")?.Token, "Win+Space");
        Eq("ctrl+f12", LayoutKeys.Parse("control+f12")?.Token, "Ctrl+F12");
        Eq("single key rejected", LayoutKeys.Parse("L"), null);
        Eq("unknown key rejected", LayoutKeys.Parse("Ctrl+Блин"), null);
        var conf = LayoutKeys.ConfText(LayoutKeys.ParseList("Ctrl+Shift, CapsLock"));
        Eq("conf roundtrip", LayoutKeys.Join(LayoutKeys.ReadConf(conf)), "Ctrl+Shift, CapsLock");
        Eq("conf empty keys", LayoutKeys.ReadConf("keys=\r\n").Count, 0);
        Eq("os toggle alt+shift", LayoutKeys.OsToggleValue(LayoutKeys.ParseList("Alt+Shift, Ctrl+Shift")), "1");
        Eq("os toggle ctrl+shift", LayoutKeys.OsToggleValue(LayoutKeys.ParseList("Ctrl+Shift, CapsLock")), "2");
        Eq("os toggle none", LayoutKeys.OsToggleValue(LayoutKeys.ParseList("CapsLock")), "3");
        Eq("own keys", LayoutKeys.Join(LayoutKeys.OwnKeys(LayoutKeys.ParseList("Alt+Shift, Ctrl+Shift, Win+Space, CapsLock"), "1")), "Ctrl+Shift, CapsLock");
        const uint LS = 0xA0, LC = 0xA2, LA = 0xA4, RC = 0xA3, RA = 0xA5, TAB = 0x09, L = 0x4C, CAPS = 0x14;
        // chords fire when all modifiers are released
        Eq("alt+shift", Run1("Alt+Shift", (LA, true), (LS, true), (LS, false), (LA, false)), "-- -- -- F-");
        Eq("alt+shift other order", Run1("Alt+Shift", (LS, true), (LA, true), (LA, false), (LS, false)), "-- -- -- F-");
        Eq("alt+shift+tab no fire", Run1("Alt+Shift", (LA, true), (LS, true), (TAB, true), (TAB, false), (LS, false), (LA, false)), "-- -- -- -- -- --");
        Eq("ctrl+shift not alt+shift", Run1("Alt+Shift", (LC, true), (LS, true), (LS, false), (LC, false)), "-- -- -- --");
        Eq("ctrl+shift", Run1("Ctrl+Shift", (LC, true), (LS, true), (LC, false), (LS, false)), "-- -- -- F-");
        Eq("alt alone is not chord", Run1("Alt+Shift", (LA, true), (LA, false)), "-- --");
        // solo
        Eq("right ctrl tap", Run1("RightCtrl", (RC, true), (RC, false)), "-- F-");
        Eq("right ctrl + c no fire", Run1("RightCtrl", (RC, true), (0x43, true), (0x43, false), (RC, false)), "-- -- -- --");
        Eq("left ctrl not right", Run1("RightCtrl", (LC, true), (LC, false)), "-- --");
        Eq("right alt tap", Run1("RightAlt", (RA, true), (RA, false)), "-- F-");
        Eq("right alt + shift not solo", Run1("RightAlt", (RA, true), (LS, true), (LS, false), (RA, false)), "-- -- -- --");
        // key
        Eq("caps", Run1("CapsLock", (CAPS, true), (CAPS, false)), "FS --");
        Eq("caps repeat", Run1("CapsLock", (CAPS, true), (CAPS, true), (CAPS, false)), "FS -S --");
        Eq("ctrl+alt+l", Run1("Ctrl+Alt+L", (LC, true), (LA, true), (L, true), (L, false), (LA, false), (LC, false)), "-- -- FS -- -- --");
        Eq("ctrl+l other", Run1("Ctrl+Alt+L", (LC, true), (L, true), (L, false), (LC, false)), "-- -- -- --");
        Eq("win+space is OS (own handler skips)", LayoutKeys.OwnKeys(LayoutKeys.ParseList("Win+Space"), "3").Count, 0);
        Eq("two keys", Run1("CapsLock, RightCtrl", (RC, true), (RC, false), (CAPS, true), (CAPS, false)), "-- F- FS --");
        Eq("no keys → nothing", Run1("", (CAPS, true), (CAPS, false)), "-- --");
        // ---- 0.4.0: short-press one-key switches (Punto-style), direct mode, fix key, config compatibility ----
        const uint RS = 0xA1, A = 0x41, SPACE = 0x20;
        Eq("shift tap (any)", Run1("Shift", (LS, true), (LS, false)), "-- F-");
        Eq("right shift tap (any)", Run1("Shift", (RS, true), (RS, false)), "-- F-");
        Eq("shift+a no fire", Run1("Shift", (LS, true), (A, true), (A, false), (LS, false)), "-- -- -- --");
        Eq("left shift only left", Run1("LeftShift", (RS, true), (RS, false), (LS, true), (LS, false)), "-- -- -- F-");
        Eq("right shift only right", Run1("RightShift", (LS, true), (LS, false), (RS, true), (RS, false)), "-- -- -- F-");
        Eq("left ctrl tap", Run1("LeftCtrl", (LC, true), (LC, false)), "-- F-");
        Eq("ctrl any: right", Run1("Ctrl", (RC, true), (RC, false)), "-- F-");
        Eq("alt any: left", Run1("Alt", (LA, true), (LA, false)), "-- F-");
        Eq("ctrl+c no fire", Run1("LeftCtrl", (LC, true), (0x43, true), (0x43, false), (LC, false)), "-- -- -- --");
        Eq("shift+ctrl not solo shift", Run1("Shift", (LS, true), (LC, true), (LC, false), (LS, false)), "-- -- -- --");
        Eq("hold shift 0.8 s no fire", RunT("Shift", (LS, true, 1000), (LS, true, 1300), (LS, true, 1600), (LS, false, 1800)), "-- -- -- --");
        Eq("tap shift 0.2 s fires", RunT("Shift", (LS, true, 1000), (LS, false, 1200)), "-- F-");
        Eq("tap at 0.5 s fires", RunT("RightCtrl", (RC, true, 1000), (RC, false, 1500)), "-- F-");
        Eq("hold 0.51 s no fire", RunT("RightCtrl", (RC, true, 1000), (RC, false, 1510)), "-- --");
        Eq("tick wrap-around ok", RunT("Shift", (LS, true, 0xFFFFFF00u), (LS, false, 0x00000010u)), "-- F-");
        {
            var m = new HotkeyMatcher { Keys = LayoutKeys.ParseList("Shift") };
            m.Feed(LS, true); m.NoteOther(); var r = m.Feed(LS, false);
            Eq("shift+click no fire", r.fire, false);
            r = m.Feed(LS, true); r = m.Feed(LS, false);
            Eq("next shift tap fires again", r.fire, true);
        }
        Eq("ctrl+space", Run1("Ctrl+Space", (LC, true), (SPACE, true), (SPACE, false), (LC, false)), "-- FS -- --");
        Eq("space alone is typed", Run1("Ctrl+Space", (SPACE, true), (SPACE, false)), "-- --");
        Eq("shift+space", Run1("Shift+Space", (LS, true), (SPACE, true), (SPACE, false), (LS, false)), "-- FS -- --");
        Eq("ctrl+space label", LayoutKeys.Parse("ctrl + space")?.Label, "Ctrl + Пробел");
        Eq("ctrl+пробел parses", LayoutKeys.Parse("Ctrl+Пробел")?.Token, "Ctrl+Space");
        Eq("all presets parse", LayoutKeys.Presets.All(p => LayoutKeys.Parse(p.token)?.Token == p.token), true);
        // direct mode
        var dir = LayoutKeys.ParseDirect("LeftShift:ru, RightShift:en, мусор:ru, LeftShift:en, Ctrl+Alt+L:ru");
        Eq("direct parse", LayoutKeys.Join(dir), "LeftShift:ru, RightShift:en");
        Eq("direct presets parse", LayoutKeys.DirectPresets.All(p => LayoutKeys.Join(LayoutKeys.ParseDirect(p.value)) == p.value), true);
        {
            var m = new HotkeyMatcher { Keys = dir.Concat(LayoutKeys.ParseList("Shift")).ToList() };
            m.Feed(LS, true); var r = m.Feed(LS, false);
            Eq("direct left shift → ru", (r.fire, m.FiredTarget), (true, "ru"));
            m.Feed(RS, true); r = m.Feed(RS, false);
            Eq("direct right shift → en", (r.fire, m.FiredTarget), (true, "en"));
            m.Feed(LA, true); m.Feed(LS, true); m.Feed(LS, false); r = m.Feed(LA, false);
            Eq("alt+shift not direct", r.fire, false);
        }
        {
            var m = new HotkeyMatcher { Keys = LayoutKeys.ParseList("CapsLock") };
            var r = m.Feed(CAPS, true);
            Eq("toggle target null", (r.fire, m.FiredTarget), (true, (string?)null));
        }
        // fix key
        Eq("fix default", LayoutKeys.NormalizeFix(null), "Pause");
        Eq("fix break", LayoutKeys.NormalizeFix("Break"), "Pause");
        Eq("fix f11", LayoutKeys.FixVkOf("f11"), 0x7Au);
        Eq("fix scroll lock", LayoutKeys.FixVkOf("Scroll Lock"), 0x91u);
        Eq("fix garbage → pause", LayoutKeys.FixVkOf("Insert"), 0x13u);
        // config: 0.3.0 files keep working, new files round-trip
        var old030 = "# старый файл\r\nkeys=Ctrl+Shift, CapsLock, RightCtrl\r\n";
        var c030 = LayoutKeys.ReadConfig(old030);
        Eq("0.3.0 conf keys", LayoutKeys.Join(c030.Keys), "Ctrl+Shift, CapsLock, RightCtrl");
        Eq("0.3.0 conf direct off", c030.Direct.Count, 0);
        Eq("0.3.0 conf fix pause", c030.Fix, "Pause");
        Eq("no file → Alt+Shift, Pause", LayoutKeys.ReadConfig(null).Signature, "Alt+Shift||Pause");
        var full = new KeysConfig(LayoutKeys.ParseList("Alt+Shift, LeftCtrl, Ctrl+Space"), dir, "F11");
        var back = LayoutKeys.ReadConfig(LayoutKeys.ConfText(full));
        Eq("0.4.0 conf roundtrip", back.Signature, "Alt+Shift, LeftCtrl, Ctrl+Space|LeftShift:ru, RightShift:en|F11");
        Eq("0.4.0 conf read by 0.3.0 parser (keys line only)", LayoutKeys.Join(LayoutKeys.ParseList("Alt+Shift, LeftCtrl, Ctrl+Space")), "Alt+Shift, LeftCtrl, Ctrl+Space");
        Eq("old ConfText still works", LayoutKeys.Join(LayoutKeys.ReadConf(LayoutKeys.ConfText(LayoutKeys.ParseList("CapsLock")))), "CapsLock");
        // ported from macOS 0.1.6
        var g = new SwitchGuard();
        Eq("guard: no switch yet", g.AllowsFix(100), true);
        g.NoteSwitch(100.5);
        Eq("guard: switched while the word was typed", g.AllowsFix(100), false);
        Eq("guard: word started 0.3 s after switch", g.AllowsFix(100.8), false);
        Eq("guard: word started 2 s after switch", g.AllowsFix(102.5), true);
        var wl = new WordLayouts(); wl.Start("ru"); foreach (var l in new[] { "ru", "ru", null, "ru" }) wl.Add(l);
        Eq("word all ru not mixed", wl.Mixed, false);
        wl.Start("ru"); wl.Add("ru"); wl.Add("en"); wl.Add("en");
        Eq("word ru+en mixed", wl.Mixed, true);
        wl.Start(null); wl.Add("en"); wl.Add("en");
        Eq("first unknown then en not mixed", wl.Mixed, false);
        Eq("reassert: went back", SwitchRules.NeedReassert("en", "ru", "en"), true);
        Eq("reassert: already target", SwitchRules.NeedReassert("ru", "ru", "en"), false);
        Eq("reassert: third layout left alone", SwitchRules.NeedReassert(null, "ru", "en"), false);
        Eq("target toggle", SwitchRules.TargetFor(null, "ru"), "en");
        Eq("target toggle unknown → ru", SwitchRules.TargetFor(null, null), "ru");
        Eq("target direct", SwitchRules.TargetFor("ru", "ru"), "ru");
        Console.WriteLine($"layout keys: {n - bad}/{n} passed");
        return bad;
    }
}

static class WordTests
{
    static int bad, n;
    static void Check(Judge j, string what, string shown, string L, bool wantFix, string? wantText = null, string? prev = null)
    {
        n++;
        string other = Layout.Retype(shown, L);
        var (fix, why) = j.ShouldFix(shown, other, L, Judge.Other(L), prev);
        bool ok = fix == wantFix && (!wantFix || wantText == null || other == wantText);
        if (!ok) { bad++; Console.WriteLine($"  FAIL words: {what}: shown={shown} ({L}) prev={prev ?? "-"} want fix={wantFix}{(wantText != null ? " → " + wantText : "")} got fix={fix} ({why}) text={other}"); }
    }

    public static int Run(Judge j)
    {
        bad = 0; n = 0;
        // Roman's example: «CraftReports b УфынЛшесрут» (the last word is EasyKitchen typed in the Russian layout)
        Check(j, "EasyKitchen typed in RU", "УфынЛшесрут", "ru", true, "EasyKitchen");
        Check(j, "CraftReports typed in RU", Layout.Retype("CraftReports", "en"), "ru", true, "CraftReports");
        Check(j, "CraftReports typed right", "CraftReports", "en", false);
        Check(j, "EasyKitchen typed right", "EasyKitchen", "en", false);
        Check(j, "lower case brand", "craftreports", "en", false);
        Check(j, "lower case brand in RU", Layout.Retype("craftreports", "en"), "ru", true, "craftreports");
        // lone letter: «b» → «и»
        Check(j, "b after English word", "b", "en", true, "и", "en");
        Check(j, "b after Russian word", "b", "en", true, "и", "ru");
        Check(j, "d after English word", "d", "en", true, "в", "en");
        Check(j, "z after Russian word", "z", "en", true, "я", "ru");
        Check(j, "c after Russian word", "c", "en", true, "с", "ru");
        Check(j, "r after Russian word", "r", "en", true, "к", "ru");
        Check(j, "j after Russian word", "j", "en", true, "о", "ru");
        Check(j, "e after Russian word", "e", "en", true, "у", "ru");
        Check(j, "c after English word is kept", "c", "en", false, null, "en");
        Check(j, "B after English word is kept", "B", "en", false, null, "en");
        Check(j, "b without a previous word is kept", "b", "en", false);
        Check(j, "English «a» is kept", "a", "en", false, null, "en");
        Check(j, "English «I» is kept", "I", "en", false, null, "ru");
        Check(j, "lone Russian letter is kept", "и", "ru", false, null, "en");
        // CamelCase words typed in the wrong layout (case is kept)
        Check(j, "CamelCase RU→EN", Layout.Retype("WordPress", "en"), "ru", true, "WordPress");
        Check(j, "CamelCase EN→RU", Layout.Retype("ВебМастер", "ru"), "en", true, "ВебМастер");
        Check(j, "valid CamelCase is kept", "YouTube", "en", false);
        Check(j, "valid CamelCase RU is kept", "ВебМастер", "ru", false);
        Check(j, "all-caps is not CamelCase", "USB", "en", false);

        // user words (words.txt): kept as typed, fixed when typed in the wrong layout
        var j2 = new Judge();
        j2.UserWords = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Смартум", "QwertyFoo" };
        Check(j2, "user word typed right", "Смартум", "ru", false);
        Check(j2, "user word typed in EN", Layout.Retype("Смартум", "ru"), "en", true, "Смартум");
        Check(j2, "user latin word typed in RU", Layout.Retype("QwertyFoo", "en"), "ru", true, "QwertyFoo");
        // exceptions still win
        var j3 = new Judge();
        j3.Exceptions = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "CraftReports" };
        Check(j3, "exception keeps the word", "CraftReports", "en", false);
        Check(j3, "exception also blocks the fix", Layout.Retype("CraftReports", "en"), "ru", false);
        // the same words without brands would have been unknown (documents what 0.4.0 did)
        Console.WriteLine($"words: {n - bad}/{n} passed");
        return bad == 0 ? 0 : 1;
    }
}

static class ThemeTests
{
    static int bad, n;
    static void Eq<T>(string what, T got, T want)
    {
        n++;
        if (!EqualityComparer<T>.Default.Equals(got, want)) { bad++; Console.WriteLine($"  FAIL theme: {what}: got [{got}] want [{want}]"); }
    }

    public static int Run()
    {
        bad = 0; n = 0;
        // DWM AccentColor is ABGR: 0xFF D77800 (B=D7 G=78 R=00)… stored as 0xAABBGGRR
        Eq("accent ABGR → RGB", ThemePalette.AccentFromDwm(0xFFD77800, false), 0x0078D7);
        Eq("accent missing (light)", ThemePalette.AccentFromDwm(null, false), ThemePalette.DefaultAccent);
        Eq("accent missing (dark)", ThemePalette.AccentFromDwm(null, true), ThemePalette.DefaultAccentDark);
        Eq("accent black = missing", ThemePalette.AccentFromDwm(0xFF000000, false), ThemePalette.DefaultAccent);
        Eq("very light accent is darkened on light", ThemePalette.AccentFromDwm(0xFFFFFFFF, false) != 0xFFFFFF, true);
        Eq("very dark accent is lightened on dark", ThemePalette.AccentFromDwm(0xFF330000, true) != 0x000033, true);
        Eq("text on dark blue is white", ThemePalette.OnAccent(0x0067C0), 0xFFFFFF);
        Eq("text on light cyan is black", ThemePalette.OnAccent(0x60CDFF), 0x000000);
        Eq("palette light", ThemePalette.Get(false).Dark, false);
        Eq("palette dark", ThemePalette.Get(true).Window, 0x202020);
        Eq("mix", ThemePalette.Mix(0x000000, 0xFFFFFF, 0.5), 0x808080);
        Console.WriteLine($"theme: {n - bad}/{n} passed");
        return bad == 0 ? 0 : 1;
    }
}
