// SmartumSwitch for Windows — small windows in the Windows 11 look: word lists («Исключения…», «Свои слова…») and «О программе».
// Copyright (c) 2026 smARTum. MIT License.
using System.Drawing;
using SmartumSwitch.Core;

namespace SmartumSwitch;

/// <summary>Edits a plain word list (one word per line, # = comment). The file is the same one the program reads, so changes apply within seconds.</summary>
sealed class TextEditForm : ThemedForm
{
    readonly string title, intro, path;
    string content;
    TextBox box = null!;
    TLabel? error;

    public TextEditForm(string title, string intro, string path)
    {
        this.title = title; this.intro = intro; this.path = path;
        Text = title; ShowInTaskbar = true;
        try { content = File.ReadAllText(path).Replace("\r\n", "\n").Replace("\n", "\r\n"); } catch { content = ""; }
        Rebuild();
    }

    protected override void BeforeRebuild() { if (box != null && !box.IsDisposed) content = box.Text; }

    protected override void BuildUi()
    {
        float s = S; int m = (int)(16 * s), W = (int)(620 * s), cw = W - 2 * m, pad = (int)(12 * s);
        int y = m;
        var l = AddLabel(intro, m, y, cw, LabelKind.Muted, false, 9.5f);
        y = l.Bottom + (int)(10 * s);
        int top = y, bh = (int)(260 * s);
        box = new TextBox
        {
            Multiline = true, AcceptsReturn = true, WordWrap = true, ScrollBars = ScrollBars.Vertical, BorderStyle = BorderStyle.None,
            Font = F(), Left = m + pad, Top = y + pad, Width = cw - 2 * pad, Height = bh - 2 * pad, Text = content,
        };
        box.HandleCreated += (_, _) => Theme.ApplyControl(box.Handle);
        Controls.Add(box);
        cards.Add(new Rectangle(m, top, cw, bh));
        y = top + bh + (int)(8 * s);
        error = AddLabel("", m, y, cw, LabelKind.Danger, false, 9.5f);
        y += (int)(6 * s);
        var cancel = AddButton("Отмена", W - m, y, false, DialogResult.Cancel, 96);
        var save = AddButton("Сохранить", cancel.Left - (int)(8 * s), y, true, DialogResult.None, 110);
        save.Click += (_, _) =>
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                File.WriteAllText(path, box.Text.Replace("\r\n", "\n").Replace("\n", "\r\n"), new System.Text.UTF8Encoding(true));
                DialogResult = DialogResult.OK; Close();
            }
            catch (Exception ex) { error!.Text = "Не удалось сохранить: " + ex.Message; Refit(error); error.Recolor(); }
        };
        AcceptButton = null; CancelButton = cancel;
        ClientSize = new Size(W, y + save.Height + m);
    }
}

/// <summary>«О программе».</summary>
sealed class AboutForm : ThemedForm
{
    public AboutForm() { Text = "О программе"; ShowInTaskbar = false; Rebuild(); }

    protected override void BuildUi()
    {
        float s = S; int m = (int)(20 * s), W = (int)(460 * s), cw = W - 2 * m, pad = (int)(16 * s);
        int y = m, top = y;
        y += pad;
        var t = AddLabel($"SmartumSwitch {Program.Version}", m + pad, y, cw - 2 * pad, LabelKind.Title, true, 14f, FontStyle.Bold);
        y = t.Bottom + (int)(4 * s);
        var d = AddLabel("Свободный переключатель раскладки (QWERTY ⇄ ЙЦУКЕН).", m + pad, y, cw - 2 * pad, LabelKind.Normal, true);
        y = d.Bottom + (int)(10 * s);
        var c = AddLabel("© 2026 smARTum, лицензия MIT. Бесплатно, без рекламы.", m + pad, y, cw - 2 * pad, LabelKind.Muted, true, 9.5f);
        y = c.Bottom + (int)(10 * s);
        var p = AddLabel("Набранный текст нигде не сохраняется и никуда не отправляется.", m + pad, y, cw - 2 * pad, LabelKind.Normal, true);
        y = p.Bottom + pad;
        cards.Add(new Rectangle(m, top, cw, y - top));
        y += (int)(16 * s);
        var ok = AddButton("ОК", W - m, y, true, DialogResult.OK, 96);
        AcceptButton = ok; CancelButton = ok;
        ClientSize = new Size(W, y + ok.Height + m);
    }
}
