// SmartumSwitch for Windows — window «Клавиши переключения». Copyright (c) 2026 smARTum. MIT License.
using System.Drawing;
using SmartumSwitch.Core;
using static SmartumSwitch.Native;

namespace SmartumSwitch;

/// <summary>Choose which keys switch the layout: ready presets (several at once), own combinations,
/// direct mode (left/right key = a fixed layout) and the manual-fix key. 0.4.1: Windows 11 look; the layout is
/// measured (not fixed pixels), so no caption is cut off at any display scale.</summary>
sealed class KeysForm : ThemedForm
{
    public event Action<KeysConfig>? Saved;
    // state (the controls are rebuilt on a DPI change, so the state lives here)
    readonly HashSet<string> sel;
    readonly List<string> custom = new();
    int directIdx, fixIdx;
    // controls of the current build
    readonly Dictionary<string, ThemedCheck> boxes = new();
    DropSelect direct = null!, fix = null!;
    TLabel warn = null!;
    ThemedButton reset = null!, cancel = null!, save = null!;
    int bottomY, formW;

    public KeysForm(KeysConfig current)
    {
        Text = "Клавиши переключения раскладки";
        ShowInTaskbar = true;
        sel = current.Keys.Select(k => k.Token).ToHashSet();
        foreach (var k in current.Keys) if (!LayoutKeys.Presets.Any(p => p.token == k.Token)) custom.Add(k.Token);
        string curDirect = LayoutKeys.Join(current.Direct);
        int di = Array.FindIndex(LayoutKeys.DirectPresets, p => p.value == curDirect);
        directIdx = di >= 0 ? di : 0;
        int fi = Array.FindIndex(LayoutKeys.FixPresets, p => p.token == current.Fix);
        fixIdx = fi >= 0 ? fi : 0;
        Rebuild();
    }

    protected override void BuildUi()
    {
        float s = S;
        int m = (int)(16 * s), pad = (int)(16 * s), gap = (int)(12 * s);
        int W = (int)(660 * s), cw = W - 2 * m, inner = cw - 2 * pad;
        formW = W;
        boxes.Clear();
        int y = m;

        // ---- card 1: presets
        int top = y; y += pad;
        var t1 = AddLabel("Чем переключать раскладку (английская ⇄ русская)?", m + pad, y, inner, LabelKind.Title, true, 11f, FontStyle.Bold);
        y = t1.Bottom + (int)(2 * s);
        var t1b = AddLabel("Можно выбрать несколько.", m + pad, y, inner, LabelKind.Muted, true, 9.5f);
        y = t1b.Bottom + (int)(6 * s);
        int rows = (LayoutKeys.Presets.Length + 1) / 2, colW = inner / 2, textW = colW - (int)(36 * s);
        var rowH = new int[rows];
        var presets = LayoutKeys.Presets;
        string LabelOf(int i) => presets[i].token == "Win+Space" ? presets[i].label + "  (работает всегда)" : presets[i].label;
        for (int i = 0; i < presets.Length; i++)
            rowH[i % rows] = Math.Max(rowH[i % rows], Theme.MeasureH(LabelOf(i), F(), textW) + (int)(12 * s));
        var rowY = new int[rows];
        for (int r = 0; r < rows; r++) { rowY[r] = y; y += rowH[r]; }
        for (int i = 0; i < presets.Length; i++)
        {
            var (token, _) = presets[i];
            bool win = token == "Win+Space";
            int col = i / rows, row = i % rows;
            var cb = new ThemedCheck
            {
                Text = LabelOf(i), Font = F(), Left = m + pad + col * colW, Top = rowY[row], Width = colW - (int)(8 * s), Height = rowH[row],
                Checked = sel.Contains(token) || win, Enabled = !win,
            };
            string tk = token;
            cb.CheckedChanged += (_, _) => { if (cb.Checked) sel.Add(tk); else sel.Remove(tk); UpdateWarn(); };
            boxes[token] = cb; Controls.Add(cb);
        }
        y += (int)(4 * s);
        var note = AddLabel("«Короткое нажатие»: нажать и сразу отпустить (до 0,5 с), ничего больше не нажимая. Удержание и сочетания (Shift+буква, Ctrl+C, Shift+щелчок) раскладку не меняют.",
            m + pad, y, inner, LabelKind.Muted, true, 9f);
        y = note.Bottom + pad;
        cards.Add(new Rectangle(m, top, cw, y - top));
        y += gap;

        // ---- card 2: direct mode and the fix key
        top = y; y += pad;
        int lw = (int)(Math.Min(inner * 0.45, 290 * s)), selX = m + pad + lw, selW = inner - lw, selH = (int)(34 * s);
        var l1 = AddLabel("Сразу включать нужную раскладку:", m + pad, y, lw - (int)(8 * s), LabelKind.Normal, true);
        direct = new DropSelect { Font = F(), Left = selX, Top = y, Width = selW, Height = selH };
        foreach (var (_, label) in LayoutKeys.DirectPresets) direct.Items.Add(label);
        direct.SetIndexSilently(directIdx);
        direct.SelectedIndexChanged += (_, _) => { directIdx = direct.SelectedIndex; UpdateWarn(); };
        Controls.Add(direct);
        l1.Top = y + (selH - l1.Height) / 2;
        y += Math.Max(selH, l1.Height) + (int)(10 * s);

        var l2 = AddLabel("Исправить слово / выделенное:", m + pad, y, lw - (int)(8 * s), LabelKind.Normal, true);
        fix = new DropSelect { Font = F(), Left = selX, Top = y, Width = Math.Min(selW, (int)(220 * s)), Height = selH };
        foreach (var (_, label) in LayoutKeys.FixPresets) fix.Items.Add(label);
        fix.SetIndexSilently(fixIdx);
        fix.SelectedIndexChanged += (_, _) => { fixIdx = fix.SelectedIndex; UpdateWarn(); };
        Controls.Add(fix);
        l2.Top = y + (selH - l2.Height) / 2;
        y += Math.Max(selH, l2.Height) + (int)(4 * s);
        var l3 = AddLabel("Shift + эта клавиша — вкл./выкл. автоисправление", selX, y, selW, LabelKind.Muted, true, 9f);
        y = l3.Bottom + pad;
        cards.Add(new Rectangle(m, top, cw, y - top));
        y += gap;

        // ---- card 3: own combinations
        top = y; y += pad;
        var add = AddButton("Добавить…", m + cw - pad, y - (int)(4 * s), false, DialogResult.None, 110);
        add.Click += (_, _) => AddCustom();
        var t3 = AddLabel("Свои сочетания:", m + pad, y, inner - add.Width - (int)(8 * s), LabelKind.Normal, true, 9.5f, FontStyle.Bold);
        y = Math.Max(t3.Bottom, add.Bottom - (int)(4 * s)) + (int)(8 * s);
        if (custom.Count == 0)
        {
            var none = AddLabel("пока нет", m + pad, y, inner, LabelKind.Muted, true);
            y = none.Bottom;
        }
        else
        {
            int x = m + pad, ch = (int)(30 * s), rowTop = y;
            foreach (var tok in custom.ToList())
            {
                var chip = new Chip { Text = tok, Font = F(), Height = ch };
                chip.Width = chip.PreferredWidth();
                if (x + chip.Width > m + pad + inner && x > m + pad) { x = m + pad; rowTop += ch + (int)(6 * s); }
                chip.Left = x; chip.Top = rowTop; x += chip.Width + (int)(8 * s);
                string t = tok;
                chip.Removed += (_, _) => { custom.Remove(t); RebuildLater(); };
                Controls.Add(chip);
            }
            y = rowTop + ch;
        }
        y += pad;
        cards.Add(new Rectangle(m, top, cw, y - top));
        y += gap;

        // ---- notes, conflicts, buttons
        var info = AddLabel("Alt+Shift и Ctrl+Shift переключает сама Windows: после смены они могут заработать или перестать только после выхода из Windows и входа заново. " +
                            "Caps Lock как переключатель не включает заглавные. Короткое нажатие Alt может открыть меню программы.",
            m + 2, y, cw - 4, LabelKind.Muted, false, 9f);
        y = info.Bottom + (int)(8 * s);
        warn = AddLabel("", m + 2, y, cw - 4, LabelKind.Muted, false, 9.5f);
        bottomY = y;

        reset = AddButton("Как было (Alt+Shift, Pause)", m + (int)(220 * s), 0, false, DialogResult.None, 120);
        reset.Left = m;
        cancel = AddButton("Отмена", 0, 0, false, DialogResult.None, 96);
        save = AddButton("Сохранить", 0, 0, true, DialogResult.None, 120);
        reset.Click += (_, _) =>
        {
            sel.Clear(); sel.Add("Alt+Shift"); sel.Add("Win+Space"); custom.Clear(); directIdx = 0; fixIdx = 0;
            RebuildLater();
        };
        cancel.Click += (_, _) => Close();
        save.Click += (_, _) =>
        {
            var c = Collect();
            if (Problem(c) is { } p) { warn.Text = p; warn.Kind = LabelKind.Danger; warn.Recolor(); PlaceBottom(); return; }
            Saved?.Invoke(c); Close();
        };
        AcceptButton = save; CancelButton = cancel;
        UpdateWarn();
    }

    /// <summary>The conflict / hint line changes its height: move the buttons and resize the window.</summary>
    void PlaceBottom()
    {
        float s = S; int m = (int)(16 * s);
        Refit(warn);
        int y = warn.Top + (warn.Text.Length > 0 ? warn.Height + (int)(10 * s) : 0);
        save.Top = cancel.Top = reset.Top = y;
        save.Left = formW - m - save.Width; cancel.Left = save.Left - (int)(8 * s) - cancel.Width;
        FitClient(formW, y + save.Height + m);
    }

    KeysConfig Collect()
    {
        var list = new List<Hotkey>();
        foreach (var (token, _) in LayoutKeys.Presets)
            if (token != "Win+Space" && sel.Contains(token) && LayoutKeys.Parse(token) is { } h) list.Add(h);
        foreach (var it in custom) if (LayoutKeys.Parse(it) is { } h && list.All(x => x.Token != h.Token)) list.Add(h);
        var dir = LayoutKeys.ParseDirect(LayoutKeys.DirectPresets[Math.Max(directIdx, 0)].value);
        string fx = LayoutKeys.FixPresets[Math.Max(fixIdx, 0)].token;
        return new KeysConfig(list, dir, fx);
    }

    /// <summary>Blocking conflicts (the same physical key used for two jobs).</summary>
    static string? Problem(KeysConfig c)
    {
        uint fv = c.FixVk;
        if (c.Keys.Any(k => k.Kind == HkKind.Key && k.Vk == fv && !k.Ctrl && !k.Alt && !k.Shift && !k.Win))
            return "Клавиша исправления совпадает с клавишей переключения. Выберите другую.";
        var dirVks = c.Direct.Select(d => d.Vk).ToHashSet();
        bool shiftDirect = dirVks.Contains(0xA0) || dirVks.Contains(0xA1), ctrlDirect = dirVks.Contains(0xA2) || dirVks.Contains(0xA3);
        foreach (var k in c.Keys.Where(k => k.Kind == HkKind.Solo))
            if (dirVks.Contains(k.Vk) || (k.Vk == 0x10 && shiftDirect) || (k.Vk == 0x11 && ctrlDirect))
                return $"«{k.Label}» уже занят режимом «Сразу включать нужную раскладку». Снимите одну из галочек.";
        return null;
    }

    void UpdateWarn()
    {
        if (warn == null) return;
        var c = Collect();
        string? p = Problem(c);
        if (p == null)
        {
            var notes = new List<string>();
            if (c.Fix.StartsWith('F')) notes.Add($"{c.Fix} перестанет работать в программах (например, F11 — полный экран).");
            if (c.Keys.Any(k => k.Token == "Ctrl+Space")) notes.Add("Ctrl+Пробел занят в редакторах кода (подсказки).");
            if (c.Keys.Any(k => k.Token == "Shift+Space")) notes.Add("Shift+Пробел: если не отпустить Shift после заглавной, вместо пробела сменится раскладка.");
            p = string.Join(" ", notes);
            warn.Kind = LabelKind.Muted;
        }
        else warn.Kind = LabelKind.Danger;
        warn.Text = p; warn.Recolor();
        PlaceBottom();
    }

    void AddCustom()
    {
        using var f = new CaptureForm();
        if (f.ShowDialog(this) != DialogResult.OK || f.Token == null) return;
        var h = LayoutKeys.Parse(f.Token);
        if (h == null) return;
        if (boxes.TryGetValue(h.Token, out var cb)) { cb.Checked = true; return; }   // it is a preset: just tick it
        if (!custom.Contains(h.Token)) custom.Add(h.Token);
        RebuildLater();
    }

    /// <summary>Controls must not be disposed inside their own event handler.</summary>
    void RebuildLater() => BeginInvoke(Rebuild);
}

/// <summary>«Нажмите клавиши…»: waits for a combination and returns its token (Ctrl+Alt+L, RightCtrl, Alt+Shift…).</summary>
sealed class CaptureForm : ThemedForm
{
    public string? Token;
    TLabel shown = null!, hint = null!;
    ThemedButton ok = null!;
    readonly HashSet<uint> modsSeen = new();
    string? pending;
    string lastShown = "…", lastHint = "";
    static readonly uint[] ModVks = { 0xA0, 0xA1, 0xA2, 0xA3, 0xA4, 0xA5, 0x5B, 0x5C };

    public CaptureForm()
    {
        Text = "Нажмите клавиши"; ShowInTaskbar = false; StartPosition = FormStartPosition.CenterParent; KeyPreview = true;
        Rebuild();
    }

    protected override void BuildUi()
    {
        float s = S; int m = (int)(16 * s), W = (int)(460 * s), cw = W - 2 * m;
        int y = m;
        var intro = AddLabel("Нажмите нужные клавиши (и отпустите). Например Ctrl+Alt+L, левый Shift, правый Ctrl или Alt+Shift.", m, y, cw);
        y = intro.Bottom + (int)(12 * s);
        int top = y, pad = (int)(14 * s);
        shown = AddLabel(lastShown, m + pad, y + pad, cw - 2 * pad, LabelKind.Normal, true, 16f, FontStyle.Bold);
        shown.TextAlign = ContentAlignment.MiddleCenter; shown.Height = (int)(44 * s);
        y = shown.Bottom + (int)(4 * s);
        hint = AddLabel(lastHint, m + pad, y, cw - 2 * pad, LabelKind.Muted, true, 9.5f);
        hint.Height = Math.Max(hint.Height, (int)(Theme.MeasureH("Ag", F(), 1000) * 3));
        y = hint.Bottom + pad;
        cards.Add(new Rectangle(m, top, cw, y - top));
        y += (int)(14 * s);
        var cancel = AddButton("Отмена", W - m, y, false, DialogResult.Cancel, 96);
        ok = AddButton("Готово", cancel.Left - (int)(8 * s), y, true, DialogResult.OK, 96);
        ok.Enabled = pending != null;
        ok.Click += (_, _) => Token = pending;
        CancelButton = cancel;
        ClientSize = new Size(W, y + ok.Height + m);
    }

    /// <summary>Hint texts change while the user presses keys: keep the card height (three lines reserved).</summary>
    void SetTexts(string a, string b) { lastShown = a; lastHint = b; shown.Text = a; hint.Text = b; }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (msg.Msg is WM_KEYDOWN or WM_SYSKEYDOWN) { OnPress((uint)(int)msg.WParam); return true; }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    protected override void OnKeyUp(KeyEventArgs e) { OnRelease(); e.Handled = true; e.SuppressKeyPress = true; }

    static bool Down(uint vk) => (GetKeyState((int)vk) & 0x8000) != 0;

    bool gotNormal;     // a normal key was already handled in this round (the round ends when all modifiers are released)

    void OnPress(uint vk)
    {
        foreach (var m in ModVks) if (Down(m)) modsSeen.Add(m);
        if (HotkeyMatcher.IsMod(vk)) { ShowMods(); return; }
        gotNormal = true;
        bool ctrl = Down(0xA2) || Down(0xA3), alt = Down(0xA4) || Down(0xA5), shift = Down(0xA0) || Down(0xA1), win = Down(0x5B) || Down(0x5C);
        string? name = LayoutKeys.NameOfVk(vk);
        if (name == null) { Reject("эта клавиша не подходит", "Попробуйте другую."); return; }
        var parts = new List<string>();
        if (ctrl) parts.Add("Ctrl"); if (alt) parts.Add("Alt"); if (shift) parts.Add("Shift"); if (win) parts.Add("Win");
        if (parts.Count == 0 && name != "CapsLock")
        { Reject(name, "Одну обычную клавишу выбрать нельзя: добавьте Ctrl, Alt или Shift (или выберите Caps Lock)."); return; }
        parts.Add(name);
        Set(string.Join("+", parts));
    }

    void OnRelease()
    {
        if (ModVks.Any(Down)) return;            // wait until everything is released
        if (!gotNormal && modsSeen.Count > 0)
        {
            bool c = modsSeen.Any(v => v is 0xA2 or 0xA3), a = modsSeen.Any(v => v is 0xA4 or 0xA5),
                 s = modsSeen.Any(v => v is 0xA0 or 0xA1), w = modsSeen.Any(v => v is 0x5B or 0x5C);
            string? tok = null;
            if (!w && modsSeen.Count == 1) tok = modsSeen.First() switch
            {
                0xA3 => "RightCtrl", 0xA2 => "LeftCtrl", 0xA5 => "RightAlt", 0xA4 => "LeftAlt", 0xA0 => "LeftShift", 0xA1 => "RightShift", _ => null,
            };
            else if (!w && a && s && !c) tok = "Alt+Shift";
            else if (!w && c && s && !a) tok = "Ctrl+Shift";
            else if (!w && c && a && !s) tok = "Ctrl+Alt";
            if (tok != null) Set(tok);
            else Reject("так нельзя", "Из одних модификаторов можно: Alt+Shift, Ctrl+Shift, Ctrl+Alt или одну клавишу Shift, Ctrl, Alt (левую или правую).");
        }
        modsSeen.Clear(); gotNormal = false;
    }

    void Reject(string what, string why) { pending = null; SetTexts(what, why); ok.Enabled = false; }

    void ShowMods()
    {
        var names = new List<string>();
        if (modsSeen.Any(v => v is 0xA2 or 0xA3)) names.Add(modsSeen.Contains(0xA3) && !modsSeen.Contains(0xA2) ? "правый Ctrl" : "Ctrl");
        if (modsSeen.Any(v => v is 0xA4 or 0xA5)) names.Add(modsSeen.Contains(0xA5) && !modsSeen.Contains(0xA4) ? "правый Alt" : modsSeen.Contains(0xA4) && !modsSeen.Contains(0xA5) && modsSeen.Count == 1 ? "левый Alt" : "Alt");
        if (modsSeen.Any(v => v is 0xA0 or 0xA1)) names.Add("Shift");
        if (modsSeen.Any(v => v is 0x5B or 0x5C)) names.Add("Win");
        SetTexts(string.Join(" + ", names), "Отпустите клавиши.");
    }

    void Set(string tok)
    {
        var h = LayoutKeys.Parse(tok);
        if (h == null) { Reject("так нельзя", "Попробуйте другое сочетание."); return; }
        pending = h.Token;
        SetTexts(h.Label, "Нажмите «Готово» или нажмите другие клавиши.");
        ok.Enabled = true;
    }
}
