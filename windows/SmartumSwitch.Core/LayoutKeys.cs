// SmartumSwitch — layout-switch keys (shared parser, no Windows API here so it is unit-testable on Linux).
// Copyright (c) 2026 smARTum. MIT License.
using System.Text;

namespace SmartumSwitch.Core;

public enum HkKind
{
    /// <summary>Two or more modifiers only (Alt+Shift, Ctrl+Shift, Ctrl+Alt): fires when all are released and nothing else was pressed.</summary>
    Chord,
    /// <summary>One modifier tapped alone (Shift, LeftShift, RightCtrl, LeftAlt…): fires on a SHORT release with no other key or click meanwhile.</summary>
    Solo,
    /// <summary>A normal key, with or without modifiers (CapsLock, Ctrl+Alt+L, Ctrl+Space, Win+Space): fires on key down and the key is swallowed.</summary>
    Key,
}

/// <summary>Target = null: toggle English ⇄ Russian; "ru"/"en": always select that layout (direct mode, e.g. left Shift = Russian).</summary>
public sealed record Hotkey(string Token, string Label, HkKind Kind, bool Ctrl, bool Alt, bool Shift, bool Win, uint Vk, bool OsNative = false, string? Target = null)
{
    public bool ModsOnly => Kind != HkKind.Key;
}

/// <summary>Everything stored in layout-keys.conf: toggle keys, direct keys (left/right = a fixed layout) and the manual-fix key.</summary>
public sealed record KeysConfig(List<Hotkey> Keys, List<Hotkey> Direct, string Fix)
{
    public uint FixVk => LayoutKeys.FixVkOf(Fix);
    public string Signature => LayoutKeys.Join(Keys) + "|" + LayoutKeys.Join(Direct) + "|" + Fix;
}

public static class LayoutKeys
{
    public const string Default = "Alt+Shift";
    public const string DefaultFix = "Pause";

    /// <summary>Presets in the order shown in the window: token, Russian label.</summary>
    public static readonly (string token, string label)[] Presets =
    {
        ("Alt+Shift", "Alt + Shift  (как в Windows)"),
        ("Ctrl+Shift", "Ctrl + Shift"),
        ("Ctrl+Alt", "Ctrl + Alt"),
        ("CapsLock", "Caps Lock"),
        ("Shift", "Shift (любой), короткое нажатие"),
        ("LeftShift", "Левый Shift, короткое нажатие"),
        ("RightShift", "Правый Shift, короткое нажатие"),
        ("Ctrl", "Ctrl (любой), короткое нажатие"),
        ("LeftCtrl", "Левый Ctrl, короткое нажатие"),
        ("RightCtrl", "Правый Ctrl, короткое нажатие"),
        ("Alt", "Alt (любой), короткое нажатие"),
        ("LeftAlt", "Левый Alt, короткое нажатие"),
        ("RightAlt", "Правый Alt, короткое нажатие"),
        ("Ctrl+Space", "Ctrl + Пробел"),
        ("Shift+Space", "Shift + Пробел"),
        ("Win+Space", "Win + Пробел"),
    };

    /// <summary>Direct mode choices for the window: conf value ("" = off) and Russian label.</summary>
    public static readonly (string value, string label)[] DirectPresets =
    {
        ("", "Выключено"),
        ("LeftShift:ru, RightShift:en", "Левый Shift — русская, правый Shift — английская"),
        ("LeftShift:en, RightShift:ru", "Левый Shift — английская, правый Shift — русская"),
        ("LeftCtrl:ru, RightCtrl:en", "Левый Ctrl — русская, правый Ctrl — английская"),
        ("LeftCtrl:en, RightCtrl:ru", "Левый Ctrl — английская, правый Ctrl — русская"),
    };

    /// <summary>Keys offered for manual fix (Shift + the same key turns auto-correction on/off). Insert is not offered: Shift+Insert is paste.</summary>
    public static readonly (string token, string label)[] FixPresets = BuildFixPresets();

    static (string, string)[] BuildFixPresets()
    {
        var l = new List<(string, string)> { ("Pause", "Pause / Break"), ("ScrollLock", "Scroll Lock"), ("Menu", "Клавиша меню (≣)") };
        for (int i = 1; i <= 12; i++) l.Add(("F" + i, "F" + i));
        return l.ToArray();
    }

    /// <summary>Virtual-key code of a fix-key token; unknown → Pause.</summary>
    public static uint FixVkOf(string? tok) => NormalizeFix(tok) switch
    {
        "Pause" => 0x13, "ScrollLock" => 0x91, "Menu" => 0x5D,
        var f when f.StartsWith('F') && int.TryParse(f[1..], out int n) && n >= 1 && n <= 24 => (uint)(0x6F + n),
        _ => 0x13,
    };

    /// <summary>"pause", "Break", "scroll lock", "f11" → canonical token; anything else → Pause.</summary>
    public static string NormalizeFix(string? raw)
    {
        string s = (raw ?? "").Replace(" ", "").Replace("/", "").Trim().ToLowerInvariant();
        switch (s)
        {
            case "pause": case "break": case "pausebreak": return "Pause";
            case "scrolllock": case "scroll": return "ScrollLock";
            case "menu": case "apps": case "меню": return "Menu";
        }
        if (s.Length >= 2 && s[0] == 'f' && int.TryParse(s[1..], out int n) && n >= 1 && n <= 24) return "F" + n;
        return DefaultFix;
    }

    public static string FixLabel(string tok) => FixPresets.FirstOrDefault(p => p.token == tok).label ?? tok;

    static readonly Dictionary<string, uint> Names = BuildNames();

    static Dictionary<string, uint> BuildNames()
    {
        var d = new Dictionary<string, uint>(StringComparer.OrdinalIgnoreCase);
        for (char c = 'A'; c <= 'Z'; c++) d[c.ToString()] = c;
        for (char c = '0'; c <= '9'; c++) d[c.ToString()] = c;
        for (int i = 1; i <= 24; i++) d["F" + i] = (uint)(0x6F + i);
        d["Space"] = 0x20; d["Пробел"] = 0x20; d["Tab"] = 0x09; d["Enter"] = 0x0D; d["Esc"] = 0x1B; d["Backspace"] = 0x08;
        d["Insert"] = 0x2D; d["Delete"] = 0x2E; d["Home"] = 0x24; d["End"] = 0x23; d["PageUp"] = 0x21; d["PageDown"] = 0x22;
        d["Left"] = 0x25; d["Up"] = 0x26; d["Right"] = 0x27; d["Down"] = 0x28;
        d["CapsLock"] = 0x14; d["ScrollLock"] = 0x91; d["Menu"] = 0x5D; d["PrintScreen"] = 0x2C;
        d["`"] = 0xC0; d["-"] = 0xBD; d["="] = 0xBB; d["["] = 0xDB; d["]"] = 0xDD; d["\\"] = 0xDC;
        d[";"] = 0xBA; d["'"] = 0xDE; d[","] = 0xBC; d["."] = 0xBE; d["/"] = 0xBF;
        return d;
    }

    /// <summary>Key name for a virtual-key code (inverse of the table above); null if unsupported.</summary>
    public static string? NameOfVk(uint vk)
    {
        foreach (var kv in Names) if (kv.Value == vk) return kv.Key;
        return null;
    }

    /// <summary>Parses one token ("Alt+Shift", "RightCtrl", "Ctrl+Alt+L", "Caps Lock"...). Returns null for garbage.</summary>
    public static Hotkey? Parse(string raw)
    {
        string s = (raw ?? "").Trim();
        if (s.Length == 0) return null;
        string norm = s.Replace(" ", "").Replace("-", "+");
        // keys whose own name is "+"-free but contain the separator char are not supported ("-" key: use the words)
        string low = norm.ToLowerInvariant();
        switch (low)
        {
            case "alt+shift": case "shift+alt": return new Hotkey("Alt+Shift", "Alt + Shift", HkKind.Chord, false, true, true, false, 0);
            case "ctrl+shift": case "control+shift": case "shift+ctrl": return new Hotkey("Ctrl+Shift", "Ctrl + Shift", HkKind.Chord, true, false, true, false, 0);
            case "ctrl+alt": case "control+alt": case "alt+ctrl": return new Hotkey("Ctrl+Alt", "Ctrl + Alt", HkKind.Chord, true, true, false, false, 0);
            case "capslock": case "caps": return new Hotkey("CapsLock", "Caps Lock", HkKind.Key, false, false, false, false, 0x14);
            case "rightctrl": case "rctrl": case "rightcontrol": case "правыйctrl": return new Hotkey("RightCtrl", "Правый Ctrl", HkKind.Solo, true, false, false, false, 0xA3);
            case "leftctrl": case "lctrl": case "leftcontrol": case "левыйctrl": return new Hotkey("LeftCtrl", "Левый Ctrl", HkKind.Solo, true, false, false, false, 0xA2);
            case "ctrl": case "control": return new Hotkey("Ctrl", "Ctrl", HkKind.Solo, true, false, false, false, 0x11);
            case "rightalt": case "ralt": case "правыйalt": return new Hotkey("RightAlt", "Правый Alt", HkKind.Solo, false, true, false, false, 0xA5);
            case "leftalt": case "lalt": case "левыйalt": return new Hotkey("LeftAlt", "Левый Alt", HkKind.Solo, false, true, false, false, 0xA4);
            case "alt": return new Hotkey("Alt", "Alt", HkKind.Solo, false, true, false, false, 0x12);
            case "shift": return new Hotkey("Shift", "Shift", HkKind.Solo, false, false, true, false, 0x10);
            case "leftshift": case "lshift": case "левыйshift": return new Hotkey("LeftShift", "Левый Shift", HkKind.Solo, false, false, true, false, 0xA0);
            case "rightshift": case "rshift": case "правыйshift": return new Hotkey("RightShift", "Правый Shift", HkKind.Solo, false, false, true, false, 0xA1);
            case "win+space": case "super+space": case "win+пробел": return new Hotkey("Win+Space", "Win + Пробел", HkKind.Key, false, false, false, true, 0x20, OsNative: true);
        }
        var parts = norm.Split('+', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 2) return null;
        bool ctrl = false, alt = false, shift = false, win = false;
        for (int i = 0; i < parts.Length - 1; i++)
            switch (parts[i].ToLowerInvariant())
            {
                case "ctrl": case "control": ctrl = true; break;
                case "alt": alt = true; break;
                case "shift": shift = true; break;
                case "win": case "super": case "meta": win = true; break;
                default: return null;
            }
        if (!Names.TryGetValue(parts[^1], out uint vk)) return null;
        if (!ctrl && !alt && !shift && !win) return null;
        var sb = new StringBuilder();
        if (ctrl) sb.Append("Ctrl+"); if (alt) sb.Append("Alt+"); if (shift) sb.Append("Shift+"); if (win) sb.Append("Win+");
        string keyName = parts[^1].Length == 1 ? parts[^1].ToUpperInvariant() : NameOfVk(vk) ?? parts[^1];
        string tok = sb + keyName;
        if (tok == "Win+Space") return Parse(tok);
        return new Hotkey(tok, tok.Replace("+", " + ").Replace("Space", "Пробел"), HkKind.Key, ctrl, alt, shift, win, vk);
    }

    /// <summary>"Alt+Shift, CapsLock" → list (duplicates and garbage skipped).</summary>
    public static List<Hotkey> ParseList(string? text)
    {
        var res = new List<Hotkey>();
        foreach (var part in (text ?? "").Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries))
            if (Parse(part) is { } h && res.All(x => x.Token != h.Token)) res.Add(h);
        return res;
    }

    public static string Join(IEnumerable<Hotkey> keys) => string.Join(", ", keys.Select(k => k.Target == null ? k.Token : k.Token + ":" + k.Target));

    /// <summary>"LeftShift:ru, RightShift:en" → direct keys. Only one-modifier keys (solo) with ru/en are accepted.</summary>
    public static List<Hotkey> ParseDirect(string? text)
    {
        var res = new List<Hotkey>();
        foreach (var part in (text ?? "").Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries))
        {
            int c = part.LastIndexOf(':'); if (c <= 0) continue;
            string lay = part[(c + 1)..].Trim().ToLowerInvariant();
            lay = lay switch { "ru" or "рус" or "русская" => "ru", "en" or "eng" or "англ" or "английская" => "en", _ => "" };
            if (lay.Length == 0) continue;
            if (Parse(part[..c]) is not { Kind: HkKind.Solo } h) continue;
            if (res.Any(x => x.Token == h.Token)) continue;
            res.Add(h with { Target = lay, Label = h.Label + " → " + (lay == "ru" ? "русская" : "английская") });
        }
        return res;
    }

    // ---------- file ----------
    const string Header =
        "# SmartumSwitch — клавиши переключения раскладки и клавиша исправления.\r\n" +
        "# Файл читается сам (раз в несколько секунд): сохранили — и работает, перезапуск не нужен.\r\n" +
        "# Удобнее задать через меню значка: «Клавиши переключения…».\r\n" +
        "#\r\n" +
        "# keys=…   через запятую то, чем переключать раскладку (английская ⇄ русская). Можно несколько сразу.\r\n" +
        "#   Alt+Shift   Ctrl+Shift   Ctrl+Alt   CapsLock   Win+Space   Ctrl+Space   Shift+Space\r\n" +
        "#   Shift  LeftShift  RightShift  Ctrl  LeftCtrl  RightCtrl  Alt  LeftAlt  RightAlt   — короткое нажатие одной клавиши\r\n" +
        "#   Своё сочетание: модификаторы Ctrl, Alt, Shift, Win и клавиша, например  Ctrl+Alt+L  или  Ctrl+F12.\r\n" +
        "# direct=… клавиша сразу включает нужную раскладку, например  LeftShift:ru, RightShift:en  (пусто — выключено).\r\n" +
        "# fix=…    клавиша исправления слова (по умолчанию Pause). Shift + она же — вкл./выкл. автоисправление.\r\n" +
        "#   Pause   ScrollLock   Menu   F1 … F12\r\n" +
        "#\r\n" +
        "# Короткое нажатие: раскладка меняется, только если нажать и сразу отпустить клавишу (до 0,5 с),\r\n" +
        "# ничего больше не нажимая и не щёлкая мышью. Удержание и сочетания (Shift+буква, Ctrl+C) не переключают.\r\n" +
        "# Win+Пробел в Windows работает всегда. Alt+Shift / Ctrl+Shift переключает сама Windows (иногда\r\n" +
        "# вступает только после выхода из Windows и входа заново). Caps Lock как переключатель не включает заглавные.\r\n";

    public static string ConfText(IEnumerable<Hotkey> keys) => ConfText(new KeysConfig(keys.ToList(), new(), DefaultFix));

    public static string ConfText(KeysConfig c) =>
        Header + "keys=" + Join(c.Keys) + "\r\n" + "direct=" + Join(c.Direct) + "\r\n" + "fix=" + NormalizeFix(c.Fix) + "\r\n";

    static string? Line(string? text, string name)
    {
        if (text == null) return null;
        foreach (var line in text.Split('\n'))
        {
            var t = line.Trim();
            if (t.StartsWith('#')) continue;
            int eq = t.IndexOf('=');
            if (eq > 0 && t[..eq].Trim().Equals(name, StringComparison.OrdinalIgnoreCase)) return t[(eq + 1)..];
        }
        return null;
    }

    /// <summary>Reads keys= from the file text. No file / no line → default (Alt+Shift, as Windows does by itself).</summary>
    public static List<Hotkey> ReadConf(string? text) => ParseList(Line(text, "keys") ?? Default);

    /// <summary>Whole file. Files from 0.3.0 have only keys=: direct is off and the fix key is Pause.</summary>
    public static KeysConfig ReadConfig(string? text) =>
        new(ReadConf(text), ParseDirect(Line(text, "direct")), NormalizeFix(Line(text, "fix")));

    /// <summary>Which of the two system-wide pairs Windows itself should use: "1" Alt+Shift, "2" Ctrl+Shift, "3" none.</summary>
    public static string OsToggleValue(IEnumerable<Hotkey> keys)
    {
        var t = keys.Select(k => k.Token).ToHashSet();
        return t.Contains("Alt+Shift") ? "1" : t.Contains("Ctrl+Shift") ? "2" : "3";
    }

    /// <summary>Hotkeys that SmartumSwitch must handle itself (everything except what the OS does natively).</summary>
    public static List<Hotkey> OwnKeys(IEnumerable<Hotkey> keys, string osToggle)
    {
        var res = new List<Hotkey>();
        foreach (var k in keys)
        {
            if (k.OsNative) continue;
            if (k.Token == "Alt+Shift" && osToggle == "1") continue;
            if (k.Token == "Ctrl+Shift" && osToggle == "2") continue;
            res.Add(k);
        }
        return res;
    }
}

/// <summary>Pure state machine for chord / solo / key hotkeys. Feed it physical key events; it says when to switch.</summary>
public sealed class HotkeyMatcher
{
    const uint LSHIFT = 0xA0, RSHIFT = 0xA1, LCTRL = 0xA2, RCTRL = 0xA3, LALT = 0xA4, RALT = 0xA5, LWIN = 0x5B, RWIN = 0x5C,
               SHIFT = 0x10, CTRL = 0x11, ALT = 0x12;
    /// <summary>A one-modifier key switches only if released within this time (Punto-style short press; holding does nothing).</summary>
    public const uint TapMaxMs = 500;
    public List<Hotkey> Keys = new();
    /// <summary>Target of the hotkey that fired last: null = toggle, "ru"/"en" = direct.</summary>
    public string? FiredTarget { get; private set; }
    readonly HashSet<uint> down = new();
    readonly HashSet<uint> chordSeen = new();   // modifiers pressed since the chord started
    bool otherKey;                              // a non-modifier key (or a mouse click) since the chord started
    uint chordStart;                            // time of the first modifier press of the chord, ms
    public static bool IsMod(uint vk) => vk is SHIFT or CTRL or ALT or (>= LSHIFT and <= RALT) or LWIN or RWIN;

    bool Ctrl => down.Contains(LCTRL) || down.Contains(RCTRL) || down.Contains(CTRL);
    bool Alt => down.Contains(LALT) || down.Contains(RALT) || down.Contains(ALT);
    bool Shift => down.Contains(LSHIFT) || down.Contains(RSHIFT) || down.Contains(SHIFT);
    bool Win => down.Contains(LWIN) || down.Contains(RWIN);

    public void Clear() { down.Clear(); chordSeen.Clear(); otherKey = false; }

    /// <summary>A mouse click or wheel: Shift+click, Ctrl+wheel and the like must not switch the layout.</summary>
    public void NoteOther() { if (down.Count > 0) otherKey = true; }

    /// <summary>Generic Shift/Ctrl/Alt solo tokens accept the left or the right key.</summary>
    static bool SoloMatches(Hotkey k, uint vk) => k.Vk == vk || k.Vk switch
    {
        SHIFT => vk is LSHIFT or RSHIFT,
        CTRL => vk is LCTRL or RCTRL,
        ALT => vk is LALT or RALT,
        _ => false,
    };

    /// <summary>Returns (fire, swallow): fire = switch the layout now (see FiredTarget); swallow = do not pass this key on.
    /// timeMs: event time (KBDLLHOOKSTRUCT.time); 0 in tests = an instant press.</summary>
    public (bool fire, bool swallow) Feed(uint vk, bool isDown, uint timeMs = 0)
    {
        bool repeat = isDown && down.Contains(vk);
        if (isDown) down.Add(vk); else down.Remove(vk);
        if (Keys.Count == 0) { if (down.Count == 0) { chordSeen.Clear(); otherKey = false; } return (false, false); }

        if (isDown)
        {
            if (IsMod(vk))
            {
                if (!repeat) { if (chordSeen.Count == 0) chordStart = timeMs; chordSeen.Add(vk); }
                return (false, false);
            }
            // normal key
            if (!repeat) otherKey = true;
            foreach (var k in Keys)
                if (k.Kind == HkKind.Key && k.Vk == vk && k.Ctrl == Ctrl && k.Alt == Alt && k.Shift == Shift && k.Win == Win)
                {
                    if (!repeat) FiredTarget = k.Target;
                    return (!repeat, true);
                }
            return (false, false);
        }
        // key up
        bool fire = false;
        if (IsMod(vk) && !otherKey && chordSeen.Contains(vk))
        {
            // fire when the LAST modifier of the chord is released
            bool anyModDown = down.Any(IsMod);
            if (!anyModDown)
            {
                bool c = chordSeen.Any(v => v is LCTRL or RCTRL or CTRL), a = chordSeen.Any(v => v is LALT or RALT or ALT),
                     s = chordSeen.Any(v => v is LSHIFT or RSHIFT or SHIFT), w = chordSeen.Any(v => v is LWIN or RWIN);
                bool shortPress = unchecked(timeMs - chordStart) <= TapMaxMs;
                Hotkey? hit = null;
                // direct keys (left Shift = Russian…) first, then toggles
                foreach (var k in Keys.OrderBy(k => k.Target == null ? 1 : 0))
                {
                    if (k.Kind == HkKind.Chord && !w && k.Ctrl == c && k.Alt == a && k.Shift == s) { hit = k; break; }
                    if (k.Kind == HkKind.Solo && shortPress && chordSeen.Count == 1 && SoloMatches(k, chordSeen.First())) { hit = k; break; }
                }
                if (hit != null) { fire = true; FiredTarget = hit.Target; }
            }
        }
        if (!down.Any(IsMod)) chordSeen.Clear();
        if (down.Count == 0) otherKey = false;
        return (fire, false);
    }
}
