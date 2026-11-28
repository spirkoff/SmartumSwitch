// SmartumSwitch — small state helpers ported from the macOS version 0.1.6 (no Windows API, unit-testable on Linux).
// Copyright (c) 2026 smARTum. MIT License.
namespace SmartumSwitch.Core;

/// <summary>No auto-fix around a manual layout switch (hotkey, Alt+Shift, Win+Space, the tray menu…):
/// the word being typed at that moment, and a word started within Quiet seconds after it, are not checked.</summary>
public sealed class SwitchGuard
{
    public const double Quiet = 0.8;
    public double LastSwitch { get; private set; } = double.NegativeInfinity;
    public void NoteSwitch(double t) { if (t > LastSwitch) LastSwitch = t; }
    public bool AllowsFix(double wordStart)
    {
        if (LastSwitch >= wordStart) return false;            // switched while the word was typed
        return wordStart - LastSwitch > Quiet;                // word started right after a switch
    }
}

/// <summary>Layout of each letter of the current word. A word typed partly in one layout and partly in the other is never auto-fixed.</summary>
public sealed class WordLayouts
{
    public string? First { get; private set; }
    public bool Mixed { get; private set; }
    public void Start(string? l) { First = l; Mixed = false; }
    public void Add(string? l)
    {
        if (l == null) return;
        if (First == null) First = l; else if (l != First) Mixed = true;
    }
}

public static class SwitchRules
{
    /// <summary>After a hotkey switch: select the target again only if the window went back to the layout it had before
    /// (the app refused or something switched it back). A third layout or a newer switch is left alone.</summary>
    public static bool NeedReassert(string? current, string target, string? before) =>
        current != target && current != null && current == before;

    /// <summary>Where a hotkey goes: its fixed target (direct mode), else the opposite of the current layout.</summary>
    public static string TargetFor(string? fixedTarget, string? current) =>
        fixedTarget ?? (current == "ru" ? "en" : "ru");
}
