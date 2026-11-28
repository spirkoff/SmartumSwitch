// SmartumSwitch for Windows — tray app. Copyright (c) 2026 smARTum. MIT License.
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Text.Json;
using Microsoft.Win32;
using SmartumSwitch.Core;

namespace SmartumSwitch;

static class Program
{
    public static readonly string ConfigDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SmartumSwitch");
    public static string ExceptionsFile => Path.Combine(ConfigDir, "exceptions.txt");
    static string SettingsFile => Path.Combine(ConfigDir, "settings.json");
    public static string KeysFile => Path.Combine(ConfigDir, "layout-keys.conf");
    public static string WordsFile => Path.Combine(ConfigDir, "words.txt");
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

    [STAThread]
    static int Main(string[] args)
    {
        if (args.Contains("--uninstall")) { Uninstall(); return 0; }
        using var mutex = new Mutex(true, @"Local\SmartumSwitch", out bool first);
        if (!first) { MessageBox.Show("SmartumSwitch уже запущен (значок в трее).", "SmartumSwitch"); return 0; }
        ApplicationConfiguration.Initialize();
        Application.Run(new TrayApp());
        return 0;
    }

    public static void Uninstall()
    {
        try { using var k = Registry.CurrentUser.OpenSubKey(RunKey, true); k?.DeleteValue("SmartumSwitch", false); } catch { }
        try { if (Directory.Exists(ConfigDir)) Directory.Delete(ConfigDir, true); } catch { }
        try { if (Directory.Exists(Log.Dir)) Directory.Delete(Log.Dir, true); } catch { }
        MessageBox.Show("Автозапуск и настройки SmartumSwitch удалены. Сам файл SmartumSwitch.exe удалите вручную.", "SmartumSwitch");
    }

    public static bool Autostart
    {
        get { using var k = Registry.CurrentUser.OpenSubKey(RunKey); return k?.GetValue("SmartumSwitch") != null; }
        set
        {
            using var k = Registry.CurrentUser.CreateSubKey(RunKey);
            if (value) k.SetValue("SmartumSwitch", $"\"{Environment.ProcessPath}\"");
            else k.DeleteValue("SmartumSwitch", false);
        }
    }

    // ---- layout-switch keys: Windows' own Alt+Shift / Ctrl+Shift setting (HKCU\Keyboard Layout\Toggle)
    const string ToggleKey = @"Keyboard Layout\Toggle";
    static readonly string[] ToggleValues = { "Hotkey", "Language Hotkey", "Layout Hotkey" };

    /// <summary>"1" Alt+Shift, "2" Ctrl+Shift, "3" off. Missing value = Windows default (Alt+Shift).</summary>
    public static string OsToggle()
    {
        try { using var k = Registry.CurrentUser.OpenSubKey(ToggleKey); return (k?.GetValue("Language Hotkey") ?? k?.GetValue("Hotkey")) as string ?? "1"; }
        catch { return "1"; }
    }

    public static void SetOsToggle(string v)
    {
        try
        {
            using var k = Registry.CurrentUser.CreateSubKey(ToggleKey);
            foreach (var n in ToggleValues) k.SetValue(n, v, RegistryValueKind.String);
            Native.SystemParametersInfo(Native.SPI_SETLANGTOGGLE, 0, IntPtr.Zero, 0); // ask Windows to re-read it (otherwise: after the next sign-in)
        }
        catch { }
    }

    public static string? ReadKeysFile() { try { return File.ReadAllText(KeysFile); } catch { return null; } }

    public static void WriteKeysFile(KeysConfig cfg)
    {
        Directory.CreateDirectory(ConfigDir);
        File.WriteAllText(KeysFile, LayoutKeys.ConfText(cfg), new System.Text.UTF8Encoding(true));
    }

    public static string Version =>
        System.Reflection.Assembly.GetExecutingAssembly().GetName().Version is { } v ? $"{v.Major}.{v.Minor}.{v.Build}" : "?";

    public static bool LoadEnabled()
    {
        try { return JsonDocument.Parse(File.ReadAllText(SettingsFile)).RootElement.GetProperty("enabled").GetBoolean(); }
        catch { return true; }
    }
    public static void SaveEnabled(bool on)
    {
        Directory.CreateDirectory(ConfigDir);
        File.WriteAllText(SettingsFile, JsonSerializer.Serialize(new { enabled = on }));
    }
}

sealed class TrayApp : ApplicationContext
{
    readonly NotifyIcon tray;
    readonly Engine engine;
    readonly ToolStripMenuItem miEnabled, miAutostart;
    readonly System.Windows.Forms.Timer timer;
    readonly Control ui = new();
    readonly Dictionary<(string kind, int size, bool muted), Icon> icons = new();
    readonly System.Windows.Forms.Timer layoutTimer;
    KeysConfig cfg = new(new(), new(), LayoutKeys.DefaultFix);
    string keysText = "";
    readonly KeyHintItem miFix;
    readonly ThemedMenu menu;
    DateTime wordsTime = DateTime.MinValue;
    DateTime keysTime = DateTime.MinValue;
    string curLayout = "en";
    int curSize = 16;
    DateTime excTime = DateTime.MinValue, lastStats = DateTime.Now;

    public TrayApp()
    {
        ui.CreateControl(); _ = ui.Handle;
        Theme.Init(ui);
        Directory.CreateDirectory(Program.ConfigDir);
        if (!File.Exists(Program.ExceptionsFile))
            File.WriteAllText(Program.ExceptionsFile,
                "# Слова, которые SmartumSwitch никогда не исправляет (по одному в строке, любой регистр).\r\n" +
                "# Можно писать как набрано или как было бы после исправления.\r\n", new System.Text.UTF8Encoding(true));
        if (!File.Exists(Program.WordsFile))
            File.WriteAllText(Program.WordsFile,
                "# Свои слова: названия, которые вы всегда пишете одинаково (по одному в строке, регистр не важен).\r\n" +
                "# Набранное правильно такое слово не трогается; набранное не в той раскладке — исправляется.\r\n" +
                "# Уже встроены: CraftReports, EasyKitchen.\r\n", new System.Text.UTF8Encoding(true));
        using (var r = Res.Json("data.rules.json"))
        {
            Engine.BlockApps = r.RootElement.GetProperty("block_apps_windows").EnumerateArray().Select(e => e.GetString()!).ToHashSet();
            Engine.BlockTitles = r.RootElement.GetProperty("block_titles").EnumerateArray().Select(e => e.GetString()!).ToHashSet();
        }
        curSize = IconSize(); curLayout = Engine.ForegroundLayout() ?? curLayout;
        engine = new Engine { Enabled = Program.LoadEnabled() };
        InitKeys();
        engine.Notify += m => ui.BeginInvoke(() => Balloon(m));
        engine.ToggleRequested += () => ui.BeginInvoke(Toggle);

        miEnabled = new ToolStripMenuItem("Автоисправление", null, (_, _) => Toggle()) { Checked = engine.Enabled, ShowShortcutKeys = true, ShortcutKeyDisplayString = "Shift+Pause" };
        miAutostart = new ToolStripMenuItem("Запускать при входе в Windows", null, (_, _) =>
        { Program.Autostart = !Program.Autostart; miAutostart!.Checked = Program.Autostart; }) { Checked = Program.Autostart };
        menu = new ThemedMenu();
        menu.Items.Add(miEnabled);
        miFix = new KeyHintItem();
        menu.Items.Add(miFix);
        UpdateFixLabel();
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(new ToolStripMenuItem("Клавиши переключения…", null, (_, _) => OpenKeysDialog()) { ToolTipText = "Выбрать, какими клавишами переключать раскладку" });
        menu.Items.Add(new ToolStripMenuItem("Исключения…", null, (_, _) => OpenListDialog(
            "Исключения", "Слова, которые SmartumSwitch никогда не исправляет: по одному в строке, регистр не важен. Строки с # — заметки. Можно писать как набрано или как было бы после исправления.", Program.ExceptionsFile, ref excForm))
            { ToolTipText = "Слова, которые не нужно исправлять" });
        menu.Items.Add(new ToolStripMenuItem("Свои слова…", null, (_, _) => OpenListDialog(
            "Свои слова", "Названия и слова, которые вы всегда пишете одинаково, например CraftReports. Набранное правильно не трогается, набранное не в той раскладке исправляется. По одному в строке, регистр не важен.", Program.WordsFile, ref wordsForm))
            { ToolTipText = "Названия, которые программа должна знать" });
        menu.Items.Add(miAutostart);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(new ToolStripMenuItem("О программе", null, (_, _) => ShowAbout()));
        menu.Items.Add(new ToolStripMenuItem("Выход", null, (_, _) => ExitThread()));
        Theme.Changed += () => { menu.ApplyMetrics(); menu.Invalidate(); };
        tray = new NotifyIcon { Text = "SmartumSwitch", ContextMenuStrip = menu, Visible = true };
        tray.DoubleClick += (_, _) => Toggle();
        UpdateIcon();

        Task.Run(() =>
        {
            try { var j = new Judge(); j.Exceptions = ReadExceptions(); j.UserWords = ReadWords(); engine.Judge = j; Log.Write("start: dictionaries loaded"); }
            catch (Exception ex) { Log.Write($"error: dictionaries {ex.GetType().Name}"); }
        });
        RefreshConflict();
        if (engine.Conflict != null)
            Balloon($"Пауза — уже работает {engine.Conflict}. Автоисправление включится, когда его закроете.");
        else if (!Engine.HasBothLayouts())
            Balloon("Нужны раскладки «Английская (США)» и «Русская». Автоисправление заработает, когда обе будут добавлены.");
        else Balloon(engine.Enabled ? "Запущен. Автоисправление включено." : "Запущен. Автоисправление выключено.");

        timer = new System.Windows.Forms.Timer { Interval = 3000 };
        timer.Tick += (_, _) => Tick();
        timer.Start();
        // The tray flag follows the keyboard layout of the active window (like Punto Switcher).
        layoutTimer = new System.Windows.Forms.Timer { Interval = 200 };
        layoutTimer.Tick += (_, _) => LayoutTick();
        layoutTimer.Start();
    }

    // ---------------- layout-switch keys ----------------
    /// <summary>First start: no file yet → keep what Windows does now (Alt+Shift by default) and write a commented file.</summary>
    void InitKeys()
    {
        if (File.Exists(Program.KeysFile)) { LoadKeysFromFile(true); return; }
        string os = Program.OsToggle();
        var list = LayoutKeys.ParseList(os == "2" ? "Ctrl+Shift" : os == "3" ? "" : "Alt+Shift");
        cfg = new KeysConfig(list, new(), LayoutKeys.DefaultFix);
        try { Program.WriteKeysFile(cfg); keysTime = File.GetLastWriteTimeUtc(Program.KeysFile); } catch { }
        keysText = cfg.Signature;
        engine.SetHotkeys(cfg.Direct.Concat(LayoutKeys.OwnKeys(list, os)).ToList());
        engine.FixVk = cfg.FixVk;
    }

    void LoadKeysFromFile(bool startup)
    {
        keysTime = File.GetLastWriteTimeUtc(Program.KeysFile);
        var c = LayoutKeys.ReadConfig(Program.ReadKeysFile());
        if (!startup && c.Signature == keysText) return;
        ApplyKeys(c, false);
        if (!startup) Balloon(Describe("Клавиши переключения: "));
    }

    string Describe(string prefix)
    {
        var parts = new List<string>();
        if (cfg.Keys.Count > 0) parts.Add(string.Join(" · ", cfg.Keys.Select(k => k.Label.Replace("  (как в Windows)", ""))));
        if (cfg.Direct.Count > 0) parts.Add(string.Join(" · ", cfg.Direct.Select(k => k.Label)));
        string keysPart = parts.Count == 0 ? "клавиш не выбрано (работает только Win+Пробел)" : string.Join(" · ", parts);
        return prefix + keysPart + ". Исправление: " + LayoutKeys.FixLabel(cfg.Fix);
    }

    void ApplyKeys(KeysConfig c, bool writeFile)
    {
        cfg = c; keysText = c.Signature;
        string os = LayoutKeys.OsToggleValue(c.Keys);
        if (Program.OsToggle() != os) Program.SetOsToggle(os);
        engine.SetHotkeys(c.Direct.Concat(LayoutKeys.OwnKeys(c.Keys, os)).ToList());
        engine.FixVk = c.FixVk;
        UpdateFixLabel();
        if (writeFile)
        {
            try { Program.WriteKeysFile(c); keysTime = File.GetLastWriteTimeUtc(Program.KeysFile); } catch { }
        }
        Log.Write("layout keys: " + (c.Keys.Count == 0 ? "-" : LayoutKeys.Join(c.Keys)) + " direct: " + (c.Direct.Count == 0 ? "-" : LayoutKeys.Join(c.Direct)) + " fix: " + c.Fix);
    }

    void UpdateFixLabel()
    {
        if (miFix == null || miEnabled == null) return;
        string f = LayoutKeys.FixLabel(cfg.Fix);
        miFix.Set(f, "исправить выделенное или последнее слово");
        miEnabled.ShortcutKeyDisplayString = $"Shift+{f}";
    }

    KeysForm? keysForm;
    void OpenKeysDialog()
    {
        if (keysForm != null && !keysForm.IsDisposed) { keysForm.Activate(); return; }
        keysForm = new KeysForm(cfg);
        keysForm.Saved += c =>
        {
            ApplyKeys(c, true);
            Balloon(Describe("Сохранено. "));
        };
        keysForm.Show();
    }

    TextEditForm? excForm, wordsForm;
    void OpenListDialog(string title, string intro, string file, ref TextEditForm? slot)
    {
        if (slot != null && !slot.IsDisposed) { slot.Activate(); return; }
        slot = new TextEditForm(title, intro, file);
        slot.Show();
    }

    AboutForm? aboutForm;
    void ShowAbout()
    {
        if (aboutForm != null && !aboutForm.IsDisposed) { aboutForm.Activate(); return; }
        aboutForm = new AboutForm();
        aboutForm.Show();
    }

    HashSet<string> ReadWords()
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            foreach (var l in File.ReadAllLines(Program.WordsFile))
                if (l.Trim() is { Length: > 0 } t && !t.StartsWith('#')) set.Add(t);
            wordsTime = File.GetLastWriteTimeUtc(Program.WordsFile);
        }
        catch { }
        return set;
    }

    HashSet<string> ReadExceptions()
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            foreach (var l in File.ReadAllLines(Program.ExceptionsFile))
                if (l.Trim() is { Length: > 0 } t && !t.StartsWith('#')) set.Add(t);
            excTime = File.GetLastWriteTimeUtc(Program.ExceptionsFile);
        }
        catch { }
        return set;
    }

    void Tick()
    {
        try
        {
            if (engine.Judge != null && File.Exists(Program.ExceptionsFile) && File.GetLastWriteTimeUtc(Program.ExceptionsFile) != excTime)
                engine.Judge.Exceptions = ReadExceptions();
            if (engine.Judge != null && File.Exists(Program.WordsFile) && File.GetLastWriteTimeUtc(Program.WordsFile) != wordsTime)
                engine.Judge.UserWords = ReadWords();
        }
        catch { }
        try { Theme.Refresh(); } catch { }
        try
        {
            if (File.Exists(Program.KeysFile) && File.GetLastWriteTimeUtc(Program.KeysFile) != keysTime) LoadKeysFromFile(false);
        }
        catch { }
        RefreshConflict();
        if ((DateTime.Now - lastStats).TotalMinutes >= 10) FlushStats();
    }

    void RefreshConflict()
    {
        string? c = Engine.FindConflict();
        if (c == engine.Conflict) return;
        engine.Conflict = c;
        if (c != null) { Log.Write($"pause conflict={c}"); Balloon($"Пауза — работает {c}"); }
        else Log.Write("conflict cleared");
        UpdateIcon();
    }

    void FlushStats()
    {
        lastStats = DateTime.Now;
        if (engine.Stats.IsEmpty) return;
        Log.Write("stats " + JsonSerializer.Serialize(engine.Stats.ToDictionary(k => k.Key, k => k.Value)));
        engine.Stats.Clear();
    }

    void Toggle()
    {
        engine.Enabled = !engine.Enabled;
        Program.SaveEnabled(engine.Enabled);
        miEnabled.Checked = engine.Enabled;
        UpdateIcon();
        Balloon("Автоисправление раскладки: " + (engine.Enabled ? "ВКЛЮЧЕНО" : "ВЫКЛЮЧЕНО"));
        Log.Write($"toggle enabled={engine.Enabled}");
    }

    void UpdateIcon()
    {
        bool active = engine.Enabled && engine.Conflict == null;
        tray.Icon = FlagIcon(curLayout, curSize, !active);
        string lay = curLayout == "ru" ? "RU" : "EN";
        tray.Text = engine.Conflict != null
            ? "SmartumSwitch — пауза, работает " + engine.Conflict
            : $"SmartumSwitch · {lay} · " + (engine.Enabled ? "автоисправление вкл." : "автоисправление выкл.");
    }

    void LayoutTick()
    {
        bool changed = false;
        var l = Engine.ForegroundLayout();
        try { engine.ObserveLayout(Native.GetForegroundWindow(), l); } catch { }
        if (l != null && l != curLayout) { curLayout = l; changed = true; }
        int sz = IconSize();
        if (sz != curSize) { curSize = sz; changed = true; }
        if (changed) UpdateIcon();
    }

    /// <summary>Tray icon edge in pixels for the current display scale: 16 (100%), 20 (125%), 24 (150%), 32 (200% and more).</summary>
    static int IconSize()
    {
        int w = SystemInformation.SmallIconSize.Width;
        return w <= 16 ? 16 : w <= 20 ? 20 : w <= 24 ? 24 : 32;
    }

    Icon FlagIcon(string kind, int size, bool muted)
    {
        if (icons.TryGetValue((kind, size, muted), out var ic)) return ic;
        var px = FlagIcons.Render(kind, size, muted);
        using var bmp = new Bitmap(size, size, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        var data = bmp.LockBits(new Rectangle(0, 0, size, size), System.Drawing.Imaging.ImageLockMode.WriteOnly, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        System.Runtime.InteropServices.Marshal.Copy(px, 0, data.Scan0, px.Length);
        bmp.UnlockBits(data);
        IntPtr h = bmp.GetHicon();
        try { ic = (Icon)Icon.FromHandle(h).Clone(); } finally { Native.DestroyIcon(h); }
        icons[(kind, size, muted)] = ic;
        return ic;
    }

    void Balloon(string text) => tray.ShowBalloonTip(2500, "SmartumSwitch", text, ToolTipIcon.None);

    protected override void ExitThreadCore()
    {
        FlushStats(); Log.Write("stop");
        timer.Stop(); layoutTimer.Stop(); engine.Dispose();
        tray.Visible = false; tray.Dispose();
        base.ExitThreadCore();
    }
}
