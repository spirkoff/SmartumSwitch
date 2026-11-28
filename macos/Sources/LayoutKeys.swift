// SmartumSwitch for macOS — layout-switch keys: parser, config file text and the key-matching state machine.
// Foundation only (no AppKit), so it also builds and is tested on Linux (tests/keys-test.sh).
// Copyright (c) 2026 smARTum. MIT License.
import Foundation

enum HkKind {
    /// Two or more modifiers only (Option+Shift…): fires when all are released and nothing else was pressed.
    case chord
    /// One modifier tapped alone (right Control, right Option, left Option, right Command).
    case solo
    /// A normal key with or without modifiers (Caps Lock, Control+Option+L): fires on key down and the key is swallowed.
    case key
}

struct Hotkey: Equatable {
    let token: String
    let label: String
    let kind: HkKind
    let ctrl: Bool, alt: Bool, shift: Bool, cmd: Bool
    let code: Int            // macOS virtual key code (solo: the modifier key itself; key: the key)
}

enum MK {   // macOS virtual key codes of modifiers
    static let lcmd = 0x37, rcmd = 0x36, lshift = 0x38, rshift = 0x3C, lopt = 0x3A, ropt = 0x3D, lctrl = 0x3B, rctrl = 0x3E, caps = 0x39, fn = 0x3F
    static let mods: Set<Int> = [lcmd, rcmd, lshift, rshift, lopt, ropt, lctrl, rctrl]
    static let ctrlKeys: Set<Int> = [lctrl, rctrl], altKeys: Set<Int> = [lopt, ropt], shiftKeys: Set<Int> = [lshift, rshift], cmdKeys: Set<Int> = [lcmd, rcmd]
    /// Device-dependent bits of CGEventFlags.rawValue: which physical modifier key is held (flagsChanged has no up/down field).
    static let deviceBit: [Int: UInt64] = [lctrl: 0x1, lshift: 0x2, rshift: 0x4, lcmd: 0x8, rcmd: 0x10, lopt: 0x20, ropt: 0x40, rctrl: 0x2000]
}

enum LayoutKeys {
    static let defaultKeys = ""     // macOS already has its own Control+Space; the program adds more on top

    /// Presets in the order shown in the window: token, Russian label.
    static let presets: [(token: String, label: String)] = [
        ("Alt+Shift", "Option + Shift"),
        ("Ctrl+Shift", "Control + Shift"),
        ("Ctrl+Alt", "Control + Option"),
        ("CapsLock", "Caps Lock"),
        ("RightCtrl", "Правый Control"),
        ("RightAlt", "Правый Option"),
        ("LeftAlt", "Левый Option"),
        ("RightCmd", "Правый Command"),
    ]

    /// macOS virtual key codes by name.
    static let names: [String: Int] = {
        var d: [String: Int] = [:]
        let letters: [(String, Int)] = [("A", 0), ("S", 1), ("D", 2), ("F", 3), ("H", 4), ("G", 5), ("Z", 6), ("X", 7), ("C", 8), ("V", 9), ("B", 11),
            ("Q", 12), ("W", 13), ("E", 14), ("R", 15), ("Y", 16), ("T", 17), ("O", 31), ("U", 32), ("I", 34), ("P", 35), ("L", 37), ("J", 38),
            ("K", 40), ("N", 45), ("M", 46)]
        for (n, c) in letters { d[n] = c }
        let digits: [(String, Int)] = [("1", 18), ("2", 19), ("3", 20), ("4", 21), ("6", 22), ("5", 23), ("9", 25), ("7", 26), ("8", 28), ("0", 29)]
        for (n, c) in digits { d[n] = c }
        let fkeys: [(Int, Int)] = [(1, 122), (2, 120), (3, 99), (4, 118), (5, 96), (6, 97), (7, 98), (8, 100), (9, 101), (10, 109), (11, 103), (12, 111),
            (13, 105), (14, 107), (16, 106), (17, 64), (18, 79), (19, 80), (20, 90)]
        for (n, c) in fkeys { d["F\(n)"] = c }
        d["Space"] = 49; d["Tab"] = 48; d["Enter"] = 36; d["Esc"] = 53; d["Backspace"] = 51; d["Delete"] = 117
        d["Home"] = 115; d["End"] = 119; d["PageUp"] = 116; d["PageDown"] = 121
        d["Left"] = 123; d["Right"] = 124; d["Down"] = 125; d["Up"] = 126
        d["`"] = 50; d["="] = 24; d["["] = 33; d["]"] = 30; d["\\"] = 42; d[";"] = 41; d["'"] = 39; d[","] = 43; d["."] = 47; d["/"] = 44
        return d
    }()

    /// Name for a key code (inverse of `names`); nil when unsupported. F15 is the app's own Pause key and is not offered.
    static func name(ofCode c: Int) -> String? {
        for (k, v) in names where v == c { return k }
        return nil
    }

    static func parse(_ raw: String) -> Hotkey? {
        let s = raw.trimmingCharacters(in: .whitespaces)
        if s.isEmpty { return nil }
        let norm = s.replacingOccurrences(of: " ", with: "").replacingOccurrences(of: "-", with: "+")
        let low = norm.lowercased()
        func h(_ t: String, _ l: String, _ k: HkKind, c: Bool = false, a: Bool = false, s: Bool = false, m: Bool = false, code: Int = 0) -> Hotkey {
            Hotkey(token: t, label: l, kind: k, ctrl: c, alt: a, shift: s, cmd: m, code: code)
        }
        switch low {
        case "alt+shift", "shift+alt", "option+shift": return h("Alt+Shift", "Option + Shift", .chord, a: true, s: true)
        case "ctrl+shift", "control+shift", "shift+ctrl": return h("Ctrl+Shift", "Control + Shift", .chord, c: true, s: true)
        case "ctrl+alt", "control+alt", "alt+ctrl", "control+option": return h("Ctrl+Alt", "Control + Option", .chord, c: true, a: true)
        case "capslock", "caps": return h("CapsLock", "Caps Lock", .key, code: MK.caps)
        case "rightctrl", "rctrl", "rightcontrol": return h("RightCtrl", "Правый Control", .solo, c: true, code: MK.rctrl)
        case "rightalt", "ralt", "rightoption": return h("RightAlt", "Правый Option", .solo, a: true, code: MK.ropt)
        case "leftalt", "lalt", "leftoption": return h("LeftAlt", "Левый Option", .solo, a: true, code: MK.lopt)
        case "rightcmd", "rcmd", "rightwin", "rightcommand": return h("RightCmd", "Правый Command", .solo, m: true, code: MK.rcmd)
        default: break
        }
        let parts = norm.split(separator: "+").map(String.init)
        if parts.count < 2 { return nil }
        var c = false, a = false, sh = false, m = false
        for p in parts.dropLast() {
            switch p.lowercased() {
            case "ctrl", "control": c = true
            case "alt", "option": a = true
            case "shift": sh = true
            case "cmd", "command", "win", "super", "meta": m = true
            default: return nil
            }
        }
        guard let last = parts.last else { return nil }
        let key = names.first { $0.key.lowercased() == last.lowercased() }
        guard let k = key else { return nil }
        if !c && !a && !sh && !m { return nil }
        var t = ""
        if c { t += "Ctrl+" }; if a { t += "Alt+" }; if sh { t += "Shift+" }; if m { t += "Cmd+" }
        t += k.key
        return h(t, t.replacingOccurrences(of: "Alt", with: "Option").replacingOccurrences(of: "Ctrl", with: "Control").replacingOccurrences(of: "Cmd", with: "Command")
            .replacingOccurrences(of: "+", with: " + "), .key, c: c, a: a, s: sh, m: m, code: k.value)
    }

    static func parseList(_ text: String?) -> [Hotkey] {
        var res: [Hotkey] = []
        for part in (text ?? "").split(whereSeparator: { $0 == "," || $0 == ";" }) {
            if let h = parse(String(part)), !res.contains(where: { $0.token == h.token }) { res.append(h) }
        }
        return res
    }

    static func join(_ keys: [Hotkey]) -> String { keys.map { $0.token }.joined(separator: ", ") }

    static let header = """
    # SmartumSwitch — клавиши переключения раскладки (дополнительно к системным).
    # Файл читается сам (раз в несколько секунд): сохранили — и работает, перезапуск не нужен.
    #
    # Строка keys=… — через запятую то, чем ещё переключать раскладку. Можно несколько сразу.
    # Готовые варианты:
    #   Alt+Shift (Option+Shift)   Ctrl+Shift   Ctrl+Alt   CapsLock   RightCtrl   RightAlt   LeftAlt   RightCmd
    # Своё сочетание: модификаторы Ctrl, Alt (= Option), Shift, Cmd и клавиша, например  Ctrl+Alt+L  или  Ctrl+F12.
    # Удобнее задать через меню значка S: «Клавиши переключения…».
    #
    # Заметки: системные Control+Пробел и Control+Option+Пробел работают сами, пока не отключены в
    # Системные настройки → Клавиатура → Сочетания клавиш → Источники ввода (там же можно их поменять).
    # Если выбрать Caps Lock, он может по-прежнему зажигать индикатор; заглавные буквы им включать не стоит.

    """

    static func confText(_ keys: [Hotkey]) -> String { header + "keys=" + join(keys) + "\n" }

    /// keys= from the file text. No file / no line → default.
    static func readConf(_ text: String?) -> [Hotkey] {
        if let text = text {
            for line in text.split(whereSeparator: \.isNewline) {
                let t = line.trimmingCharacters(in: .whitespaces)
                if t.hasPrefix("#") { continue }
                guard let eq = t.firstIndex(of: "=") else { continue }
                if t[t.startIndex..<eq].trimmingCharacters(in: .whitespaces).lowercased() == "keys" {
                    return parseList(String(t[t.index(after: eq)...]))
                }
            }
        }
        return parseList(defaultKeys)
    }
}

/// Pure state machine: feed it physical key events (macOS key codes); it says when to switch and whether to swallow the key.
final class HotkeyMatcher {
    var keys: [Hotkey] = []
    private var down = Set<Int>()
    private var chordSeen = Set<Int>()
    private var otherKey = false

    func clear() { down.removeAll(); chordSeen.removeAll(); otherKey = false }

    private func any(_ s: Set<Int>) -> Bool { !down.isDisjoint(with: s) }

    /// Caps Lock events closer than this to the last accepted one belong to the same physical press.
    static let capsWindow: TimeInterval = 0.4
    private var lastCaps: TimeInterval = -.infinity

    /// Caps Lock flagsChanged (keycode 57) at time `t` (seconds). macOS sends one or two such events per physical press
    /// (on some keyboards both on press and on release), so a second event within `capsWindow` is the same press:
    /// it is swallowed like the first one but never switches again.
    func feedCaps(at t: TimeInterval) -> (fire: Bool, swallow: Bool) {
        if t - lastCaps < HotkeyMatcher.capsWindow {
            return (false, keys.contains { $0.kind == .key && $0.code == MK.caps })
        }
        lastCaps = t
        return feed(MK.caps, true)
    }

    func feed(_ code: Int, _ isDown: Bool) -> (fire: Bool, swallow: Bool) {
        // macOS reports each Caps Lock toggle as one flagsChanged with no release: treat it as press + release at once,
        // so the next press is not taken for a repeat and solo/chord keys are not blocked by a key that never goes up.
        if code == MK.caps && isDown { let r = step(code, true); _ = step(code, false); return r }
        return step(code, isDown)
    }

    private func step(_ code: Int, _ isDown: Bool) -> (fire: Bool, swallow: Bool) {
        if code == MK.fn { return (false, false) }
        let repeatKey = isDown && down.contains(code)
        if isDown { down.insert(code) } else { down.remove(code) }
        if keys.isEmpty {
            if down.isEmpty { chordSeen.removeAll(); otherKey = false }
            return (false, false)
        }
        let isMod = MK.mods.contains(code)
        if isDown {
            if isMod { if !repeatKey { chordSeen.insert(code) }; return (false, false) }
            if !repeatKey { otherKey = true }
            for k in keys where k.kind == .key && k.code == code
                && k.ctrl == any(MK.ctrlKeys) && k.alt == any(MK.altKeys) && k.shift == any(MK.shiftKeys) && k.cmd == any(MK.cmdKeys) {
                return (!repeatKey, true)
            }
            return (false, false)
        }
        var fire = false
        if isMod && !otherKey && chordSeen.contains(code) && down.isDisjoint(with: MK.mods) {
            let c = !chordSeen.isDisjoint(with: MK.ctrlKeys), a = !chordSeen.isDisjoint(with: MK.altKeys)
            let s = !chordSeen.isDisjoint(with: MK.shiftKeys), m = !chordSeen.isDisjoint(with: MK.cmdKeys)
            for k in keys {
                if k.kind == .chord && !m && k.ctrl == c && k.alt == a && k.shift == s { fire = true; break }
                if k.kind == .solo && chordSeen.count == 1 && chordSeen.contains(k.code) { fire = true; break }
            }
        }
        if down.isDisjoint(with: MK.mods) { chordSeen.removeAll() }
        if down.isEmpty { otherKey = false }
        return (fire, false)
    }
}

/// No auto-fix around a manual layout switch (hotkey or any switch not made by the fixer itself):
/// the word being typed at that moment, and a word started within `quiet` seconds after it, are not checked —
/// right after a switch the layout seen in the key events and the one the app types in can disagree.
struct SwitchGuard {
    static let quiet: TimeInterval = 0.8
    private(set) var lastSwitch: TimeInterval = -.infinity
    mutating func noteSwitch(at t: TimeInterval) { lastSwitch = max(lastSwitch, t) }
    func allowsFix(wordStart: TimeInterval) -> Bool {
        if lastSwitch >= wordStart { return false }                  // switched while the word was typed
        return wordStart - lastSwitch > SwitchGuard.quiet           // word started right after a switch
    }
}

/// Layout of each letter of the current word (from the key events). A word typed partly in one layout and partly
/// in the other is never auto-fixed: its keys cannot be rendered in a single layout.
struct WordLayouts {
    private(set) var first: String?
    private(set) var mixed = false
    mutating func start(_ l: String?) { first = l; mixed = false }
    mutating func add(_ l: String?) {
        guard let l = l else { return }
        if first == nil { first = l } else if l != first { mixed = true }
    }
}

/// Which layout was active shortly before a moment: the target of a layout-switch key is the opposite of the layout
/// the user had before pressing it, even if the system (its own Caps Lock option) already switched in the meantime.
struct LayoutHistory {
    static let settle: TimeInterval = 0.15
    private var items: [(t: TimeInterval, layout: String)] = []
    mutating func record(_ l: String?, at t: TimeInterval) {
        guard let l = l else { return }
        if items.last?.layout == l { return }
        items.append((t, l)); if items.count > 16 { items.removeFirst(items.count - 16) }
    }
    /// Latest layout recorded at least `settle` seconds before `t`; nil when unknown.
    func layout(before t: TimeInterval) -> String? { items.last(where: { $0.t <= t - LayoutHistory.settle })?.layout }
}
