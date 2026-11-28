// SmartumSwitch for macOS — window «Клавиши переключения»: ready presets (several at once) and own combinations.
// Copyright (c) 2026 smARTum. MIT License.
import Cocoa

final class KeysWindow: NSObject, NSWindowDelegate {
    private var window: NSWindow?
    private var checked = Set<String>()        // tokens ticked among presets
    private var custom: [String] = []          // own combinations (tokens)
    private var capture: CaptureWindow?
    var onSave: (([Hotkey]) -> Void)?

    init(current: [Hotkey]) {
        super.init()
        let presetTokens = Set(LayoutKeys.presets.map { $0.token })
        for k in current {
            if presetTokens.contains(k.token) { checked.insert(k.token) } else { custom.append(k.token) }
        }
    }

    func show() {
        if window == nil {
            let w = NSWindow(contentRect: NSRect(x: 0, y: 0, width: 460, height: 400), styleMask: [.titled, .closable], backing: .buffered, defer: false)
            w.title = "Клавиши переключения раскладки"
            w.isReleasedWhenClosed = false
            w.delegate = self
            w.center()
            window = w
        }
        rebuild()
        NSApp.activate(ignoringOtherApps: true)
        window?.makeKeyAndOrderFront(nil)
    }

    func windowWillClose(_ notification: Notification) { window = nil }

    private func label(_ text: String, _ frame: NSRect, gray: Bool = false, wrap: Bool = false) -> NSTextField {
        let l = wrap ? NSTextField(wrappingLabelWithString: text) : NSTextField(labelWithString: text)
        l.frame = frame
        if gray { l.textColor = .secondaryLabelColor; l.font = .systemFont(ofSize: 11) }
        return l
    }

    private func rebuild() {
        guard let w = window, let content = w.contentView else { return }
        content.subviews.forEach { $0.removeFromSuperview() }
        let width: CGFloat = 460
        let rows = LayoutKeys.presets.count + max(custom.count, 1)
        let height = CGFloat(60 + rows * 26 + 24 + 36 + 64 + 56)
        w.setContentSize(NSSize(width: width, height: height))
        var top: CGFloat = 14                              // distance from the top edge
        func f(_ h: CGFloat, x: CGFloat = 20, wd: CGFloat = 420) -> NSRect { NSRect(x: x, y: height - top - h, width: wd, height: h) }

        content.addSubview(label("Чем переключать раскладку? Можно выбрать несколько.", f(20, x: 16)))
        top += 30
        for (token, text) in LayoutKeys.presets {
            let b = NSButton(checkboxWithTitle: text, target: self, action: #selector(togglePreset(_:)))
            b.frame = f(22); b.identifier = NSUserInterfaceItemIdentifier(token)
            b.state = checked.contains(token) ? .on : .off
            content.addSubview(b); top += 26
        }
        top += 8
        content.addSubview(label("Свои сочетания:", f(20, x: 16))); top += 24
        if custom.isEmpty {
            content.addSubview(label("пока нет", f(20), gray: true)); top += 26
        } else {
            for token in custom {
                let b = NSButton(checkboxWithTitle: token.replacingOccurrences(of: "+", with: " + "), target: self, action: #selector(toggleCustom(_:)))
                b.frame = f(22); b.identifier = NSUserInterfaceItemIdentifier(token); b.state = .on
                content.addSubview(b); top += 26
            }
        }
        let add = NSButton(title: "Добавить своё сочетание…", target: self, action: #selector(addCustom))
        add.frame = f(28, x: 16, wd: 220); content.addSubview(add); top += 38
        let info = label("В macOS уже есть свои Control+Пробел и Control+Option+Пробел — они работают сами, пока вы не отключите их в " +
                         "Системные настройки → Клавиатура → Сочетания клавиш → Источники ввода. Здесь — дополнительные клавиши.",
                         f(48, x: 16, wd: 428), gray: true, wrap: true)
        content.addSubview(info)

        let save = NSButton(title: "Сохранить", target: self, action: #selector(save)); save.keyEquivalent = "\r"
        save.frame = NSRect(x: width - 16 - 100, y: 14, width: 100, height: 30)
        let cancel = NSButton(title: "Отмена", target: self, action: #selector(cancelTapped)); cancel.keyEquivalent = "\u{1b}"
        cancel.frame = NSRect(x: width - 16 - 100 - 8 - 90, y: 14, width: 90, height: 30)
        let reset = NSButton(title: "Только системные", target: self, action: #selector(resetTapped))
        reset.frame = NSRect(x: 16, y: 14, width: 150, height: 30)
        [save, cancel, reset].forEach { content.addSubview($0) }
    }

    @objc private func togglePreset(_ s: NSButton) {
        guard let t = s.identifier?.rawValue else { return }
        if s.state == .on { checked.insert(t) } else { checked.remove(t) }
    }

    @objc private func toggleCustom(_ s: NSButton) {
        guard let t = s.identifier?.rawValue else { return }
        if s.state == .off { custom.removeAll { $0 == t }; rebuild() }
    }

    @objc private func addCustom() {
        guard let w = window else { return }
        let c = CaptureWindow()
        capture = c
        c.begin(over: w) { [weak self] token in
            guard let self = self, let token = token, let h = LayoutKeys.parse(token) else { self?.capture = nil; return }
            if LayoutKeys.presets.contains(where: { $0.token == h.token }) { self.checked.insert(h.token) }
            else if !self.custom.contains(h.token) { self.custom.append(h.token) }
            self.capture = nil
            self.rebuild()
        }
    }

    @objc private func resetTapped() { checked = []; custom = []; rebuild() }
    @objc private func cancelTapped() { window?.close() }

    @objc private func save() {
        var list: [Hotkey] = []
        for (token, _) in LayoutKeys.presets where checked.contains(token) {
            if let h = LayoutKeys.parse(token) { list.append(h) }
        }
        for t in custom { if let h = LayoutKeys.parse(t), !list.contains(where: { $0.token == h.token }) { list.append(h) } }
        onSave?(list)
        window?.close()
    }
}

/// «Нажмите клавиши…»: a sheet that waits for a combination and returns its token (Ctrl+Alt+L, RightCtrl, Alt+Shift…).
final class CaptureWindow: NSObject {
    private var panel: NSPanel?
    private weak var parent: NSWindow?
    private var monitor: Any?
    private let shown = NSTextField(labelWithString: "…")
    private let hint = NSTextField(wrappingLabelWithString: "")
    private var okButton: NSButton!
    private var pending: String?
    private var modsSeen = Set<Int>()
    private var gotNormal = false
    private var done: ((String?) -> Void)?

    func begin(over parent: NSWindow, done: @escaping (String?) -> Void) {
        self.parent = parent; self.done = done
        let p = NSPanel(contentRect: NSRect(x: 0, y: 0, width: 400, height: 190), styleMask: [.titled], backing: .buffered, defer: false)
        p.title = "Нажмите клавиши"
        let c = p.contentView!
        let intro = NSTextField(wrappingLabelWithString: "Нажмите нужные клавиши и отпустите. Например Control+Option+L, правый Control или Option+Shift.")
        intro.frame = NSRect(x: 16, y: 130, width: 368, height: 40); c.addSubview(intro)
        shown.font = .systemFont(ofSize: 20, weight: .bold); shown.alignment = .center
        shown.frame = NSRect(x: 16, y: 88, width: 368, height: 30); c.addSubview(shown)
        hint.textColor = .secondaryLabelColor; hint.font = .systemFont(ofSize: 11)
        hint.frame = NSRect(x: 16, y: 52, width: 368, height: 32); c.addSubview(hint)
        okButton = NSButton(title: "Готово", target: self, action: #selector(ok)); okButton.isEnabled = false
        okButton.frame = NSRect(x: 296, y: 12, width: 88, height: 30)
        let cancel = NSButton(title: "Отмена", target: self, action: #selector(cancelTapped))
        cancel.frame = NSRect(x: 200, y: 12, width: 88, height: 30)
        c.addSubview(okButton); c.addSubview(cancel)
        panel = p
        monitor = NSEvent.addLocalMonitorForEvents(matching: [.keyDown, .flagsChanged]) { [weak self] ev in self?.handle(ev); return nil }
        parent.beginSheet(p, completionHandler: nil)
    }

    private func finish(_ token: String?) {
        if let m = monitor { NSEvent.removeMonitor(m); monitor = nil }
        if let p = panel { parent?.endSheet(p); p.orderOut(nil) }
        panel = nil
        let d = done; done = nil
        d?(token)
    }

    @objc private func ok() { finish(pending) }
    @objc private func cancelTapped() { finish(nil) }

    private func reject(_ what: String, _ why: String) { pending = nil; shown.stringValue = what; hint.stringValue = why; okButton.isEnabled = false }

    private func set(_ token: String) {
        guard let h = LayoutKeys.parse(token) else { reject("так нельзя", "Попробуйте другое сочетание."); return }
        pending = h.token; shown.stringValue = h.label
        hint.stringValue = "Нажмите «Готово» или нажмите другие клавиши."; okButton.isEnabled = true
    }

    private func absorb(_ raw: UInt64) { for (c, bit) in MK.deviceBit where raw & bit != 0 { modsSeen.insert(c) } }

    private func showMods() {
        var names: [String] = []
        if !modsSeen.isDisjoint(with: MK.ctrlKeys) { names.append(modsSeen.contains(MK.rctrl) && !modsSeen.contains(MK.lctrl) ? "правый Control" : "Control") }
        if !modsSeen.isDisjoint(with: MK.altKeys) { names.append(modsSeen.contains(MK.ropt) && !modsSeen.contains(MK.lopt) ? "правый Option" : "Option") }
        if !modsSeen.isDisjoint(with: MK.shiftKeys) { names.append("Shift") }
        if !modsSeen.isDisjoint(with: MK.cmdKeys) { names.append(modsSeen.contains(MK.rcmd) && !modsSeen.contains(MK.lcmd) ? "правый Command" : "Command") }
        shown.stringValue = names.joined(separator: " + "); hint.stringValue = "Отпустите клавиши."
    }

    private func handle(_ ev: NSEvent) {
        let raw = UInt64(ev.modifierFlags.rawValue)
        let code = Int(ev.keyCode)
        absorb(raw)
        if ev.type == .flagsChanged {
            if code == MK.caps { set("CapsLock"); return }
            let anyDown = MK.deviceBit.contains { raw & $0.value != 0 }
            if anyDown { showMods(); return }
            // everything released: modifier-only combination
            if !gotNormal && !modsSeen.isEmpty {
                let c = !modsSeen.isDisjoint(with: MK.ctrlKeys), a = !modsSeen.isDisjoint(with: MK.altKeys)
                let s = !modsSeen.isDisjoint(with: MK.shiftKeys), m = !modsSeen.isDisjoint(with: MK.cmdKeys)
                var tok: String? = nil
                if modsSeen.count == 1, let only = modsSeen.first {
                    switch only {
                    case MK.rctrl: tok = "RightCtrl"
                    case MK.ropt: tok = "RightAlt"
                    case MK.lopt: tok = "LeftAlt"
                    case MK.rcmd: tok = "RightCmd"
                    default: tok = nil
                    }
                } else if !m && a && s && !c { tok = "Alt+Shift" }
                else if !m && c && s && !a { tok = "Ctrl+Shift" }
                else if !m && c && a && !s { tok = "Ctrl+Alt" }
                if let t = tok { set(t) }
                else { reject("так нельзя", "Из одних модификаторов можно: Option+Shift, Control+Shift, Control+Option, правый Control, правый или левый Option, правый Command.") }
            }
            modsSeen.removeAll(); gotNormal = false
            return
        }
        // key down
        if ev.isARepeat { return }
        gotNormal = true
        let ctrl = raw & (0x1 | 0x2000) != 0, alt = raw & (0x20 | 0x40) != 0, shift = raw & (0x2 | 0x4) != 0, cmd = raw & (0x8 | 0x10) != 0
        guard let name = LayoutKeys.name(ofCode: code) else { reject("эта клавиша не подходит", "Попробуйте другую."); return }
        var parts: [String] = []
        if ctrl { parts.append("Ctrl") }; if alt { parts.append("Alt") }; if shift { parts.append("Shift") }; if cmd { parts.append("Cmd") }
        if parts.isEmpty { reject(name, "Одну обычную клавишу выбрать нельзя: добавьте Control, Option, Shift или Command (или выберите Caps Lock)."); return }
        parts.append(name)
        set(parts.joined(separator: "+"))
        // the round ends when all modifiers are released
        if !MK.deviceBit.contains(where: { raw & $0.value != 0 }) { modsSeen.removeAll(); gotNormal = false }
    }
}
