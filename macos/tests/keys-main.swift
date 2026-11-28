// Linux/CI test for Sources/LayoutKeys.swift (parser, config, matcher). Run: tests/keys-test.sh
import Foundation

var bad = 0, total = 0
func eq<T: Equatable>(_ what: String, _ got: T, _ want: T) {
    total += 1
    if got != want { bad += 1; print("  FAIL keys: \(what): got [\(got)] want [\(want)]") }
}
func run(_ conf: String, _ ev: [(Int, Bool)]) -> String {
    let m = HotkeyMatcher(); m.keys = LayoutKeys.parseList(conf)
    return ev.map { let r = m.feed($0.0, $0.1); return (r.fire ? "F" : "-") + (r.swallow ? "S" : "-") }.joined(separator: " ")
}
let LS = MK.lshift, LC = MK.lctrl, LA = MK.lopt, RC = MK.rctrl, RA = MK.ropt, RCMD = MK.rcmd, CAPS = MK.caps
let TAB = 48, L = 37, C = 8

eq("default empty", LayoutKeys.join(LayoutKeys.readConf(nil)), "")
eq("parse list", LayoutKeys.join(LayoutKeys.parseList("Alt+Shift, caps lock; Right Ctrl, ctrl+alt+l, мусор, Option+Shift")), "Alt+Shift, CapsLock, RightCtrl, Ctrl+Alt+L")
eq("cmd alias", LayoutKeys.parse("Win+F12")?.token ?? "nil", "Cmd+F12")
eq("label", LayoutKeys.parse("Ctrl+Alt+L")?.label ?? "nil", "Control + Option + L")
eq("single key rejected", LayoutKeys.parse("L") == nil, true)
eq("unknown key rejected", LayoutKeys.parse("Ctrl+Блин") == nil, true)
let conf = LayoutKeys.confText(LayoutKeys.parseList("Ctrl+Shift, CapsLock, RightCmd"))
eq("conf roundtrip", LayoutKeys.join(LayoutKeys.readConf(conf)), "Ctrl+Shift, CapsLock, RightCmd")
eq("conf empty keys", LayoutKeys.readConf("keys=\n").count, 0)
eq("name of code", LayoutKeys.name(ofCode: 37) ?? "nil", "L")

eq("opt+shift", run("Alt+Shift", [(LA, true), (LS, true), (LS, false), (LA, false)]), "-- -- -- F-")
eq("opt+shift other order", run("Alt+Shift", [(LS, true), (LA, true), (LA, false), (LS, false)]), "-- -- -- F-")
eq("opt+shift+tab no fire", run("Alt+Shift", [(LA, true), (LS, true), (TAB, true), (TAB, false), (LS, false), (LA, false)]), "-- -- -- -- -- --")
eq("ctrl+shift is not opt+shift", run("Alt+Shift", [(LC, true), (LS, true), (LS, false), (LC, false)]), "-- -- -- --")
eq("ctrl+shift", run("Ctrl+Shift", [(LC, true), (LS, true), (LC, false), (LS, false)]), "-- -- -- F-")
eq("option alone is not chord", run("Alt+Shift", [(LA, true), (LA, false)]), "-- --")
eq("right ctrl tap", run("RightCtrl", [(RC, true), (RC, false)]), "-- F-")
eq("right ctrl + c no fire", run("RightCtrl", [(RC, true), (C, true), (C, false), (RC, false)]), "-- -- -- --")
eq("left ctrl is not right", run("RightCtrl", [(LC, true), (LC, false)]), "-- --")
eq("right option tap", run("RightAlt", [(RA, true), (RA, false)]), "-- F-")
eq("right cmd tap", run("RightCmd", [(RCMD, true), (RCMD, false)]), "-- F-")
eq("right option + shift not solo", run("RightAlt", [(RA, true), (LS, true), (LS, false), (RA, false)]), "-- -- -- --")
eq("caps", run("CapsLock", [(CAPS, true), (CAPS, false)]), "FS --")
eq("ctrl+alt+l", run("Ctrl+Alt+L", [(LC, true), (LA, true), (L, true), (L, false), (LA, false), (LC, false)]), "-- -- FS -- -- --")
eq("ctrl+l other", run("Ctrl+Alt+L", [(LC, true), (L, true), (L, false), (LC, false)]), "-- -- -- --")
eq("two keys", run("CapsLock, RightCtrl", [(RC, true), (RC, false), (CAPS, true), (CAPS, false)]), "-- F- FS --")
eq("caps x4 without release (as Engine feeds it)", run("CapsLock", [(CAPS, true), (CAPS, true), (CAPS, true), (CAPS, true)]), "FS FS FS FS")
eq("right ctrl tap after caps", run("CapsLock, RightCtrl", [(CAPS, true), (RC, true), (RC, false)]), "FS -- F-")
eq("opt+shift after caps", run("CapsLock, Alt+Shift", [(CAPS, true), (LA, true), (LS, true), (LS, false), (LA, false)]), "FS -- -- -- F-")
eq("no keys, nothing", run("", [(CAPS, true), (CAPS, false)]), "-- --")
eq("fn ignored", run("RightCtrl", [(RC, true), (MK.fn, true), (MK.fn, false), (RC, false)]), "-- -- -- F-")
// 0.1.6: one physical Caps Lock press = exactly one switch, whatever macOS sends for it
func caps(_ conf: String, _ times: [Double]) -> String {
    let m = HotkeyMatcher(); m.keys = LayoutKeys.parseList(conf)
    return times.map { let r = m.feedCaps(at: $0); return (r.fire ? "F" : "-") + (r.swallow ? "S" : "-") }.joined(separator: " ")
}
eq("caps one press, one event", caps("CapsLock", [10.0]), "FS")
eq("caps one press, two events (press+release 0.12 s apart)", caps("CapsLock", [10.0, 10.12]), "FS -S")
eq("caps 4 presses, two events each", caps("CapsLock", [10.0, 10.11, 10.6, 10.72, 11.2, 11.3, 11.8, 11.95]), "FS -S FS -S FS -S FS -S")
eq("caps 4 presses, one event each", caps("CapsLock", [10.0, 10.6, 11.2, 11.8]), "FS FS FS FS")
eq("caps 30 events in 30 s = 15 presses x2", caps("CapsLock", (0..<15).flatMap { [Double($0) * 2, Double($0) * 2 + 0.1] }).split(separator: " ").filter { $0.hasPrefix("F") }.count, 15)
eq("caps not configured: dup not swallowed", caps("RightCtrl", [10.0, 10.1]), "-- --")
let mc = HotkeyMatcher(); mc.keys = LayoutKeys.parseList("CapsLock, RightCtrl")
_ = mc.feedCaps(at: 5.0)
eq("right ctrl right after caps", [mc.feed(RC, true), mc.feed(RC, false)].map { ($0.fire ? "F" : "-") + ($0.swallow ? "S" : "-") }.joined(separator: " "), "-- F-")

// 0.1.6: no auto-fix right after a hotkey switch
var g = SwitchGuard()
eq("guard: no switch yet", g.allowsFix(wordStart: 100), true)
g.noteSwitch(at: 100.5)
eq("guard: switched while the word was typed", g.allowsFix(wordStart: 100), false)
eq("guard: word started 0.3 s after switch", g.allowsFix(wordStart: 100.8), false)
eq("guard: word started 2 s after switch", g.allowsFix(wordStart: 102.5), true)
var wl = WordLayouts(); wl.start("ru"); for l in ["ru", "ru", nil, "ru"] { wl.add(l) }
eq("word all ru not mixed", wl.mixed, false)
wl.start("ru"); wl.add("ru"); wl.add("en"); wl.add("en")
eq("word ru+en mixed", wl.mixed, true)
var h = LayoutHistory(); h.record("ru", at: 0)
h.record("en", at: 50.01)          // the system's own Caps Lock switch, reported just before our tap sees the press
eq("target from layout before press", h.layout(before: 50.05) ?? "nil", "ru")
eq("later press sees the switched layout", h.layout(before: 51) ?? "nil", "en")

print("layout keys: \(total - bad)/\(total) passed")
exit(bad == 0 ? 0 : 1)
