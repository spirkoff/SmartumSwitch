#!/usr/bin/env python3
"""0.4.2: checks the Linux daemon's context of the previous word (lone letter «b» → «и») without a keyboard:
the daemon's key handler and do_pending run with the injection stubbed out. Needs libhunspell and the hunspell dictionaries."""
import os, sys, types, collections, tempfile
here = os.path.dirname(os.path.abspath(__file__))
ev = types.ModuleType("evdev"); ev.InputDevice = ev.UInput = ev.list_devices = None
names = ("RESERVED ESC 1 2 3 4 5 6 7 8 9 0 MINUS EQUAL BACKSPACE TAB Q W E R T Y U I O P LEFTBRACE RIGHTBRACE ENTER LEFTCTRL A S D F G H J K L "
         "SEMICOLON APOSTROPHE GRAVE LEFTSHIFT BACKSLASH Z X C V B N M COMMA DOT SLASH RIGHTSHIFT KPASTERISK LEFTALT SPACE CAPSLOCK").split()
class _E(types.SimpleNamespace):
    def __getattr__(self, k): return 1000 + abs(hash(k)) % 1000
ev.ecodes = _E(**{f"KEY_{k}": i for i, k in enumerate(names)}); sys.modules["evdev"] = ev
os.environ["HOME"] = tempfile.mkdtemp()
src = open(os.path.join(here, "..", "..", "linux", "smartum-switch"), encoding="utf-8").read().split('if __name__ == "__main__"')[0]
ns = {"__name__": "smartum_linux"}; exec(src, ns)
Daemon, E, CH = ns["Daemon"], ns["E"], ns["CH"]
ns["set_layout"] = lambda lay, srcs: True
ns["time"].sleep = lambda *_: None
ns["focused"] = lambda: {"uid": "w1", "app": "gedit", "title": "doc"}
ns["window_allowed"] = lambda w: True
ns["session_active"] = lambda: True

def new_daemon(words=()):
    d = object.__new__(Daemon)
    d.enabled = True; d.judge = ns["Judge"](); d.sources = ["en", "ru"]; d.layout = "en"; d.held = {}; d.kbds = {}
    d.pending = d.rollback = d.last = d.prev = d.rw = None; d.session_ignore = set(); d.stats = collections.Counter()
    d.word = []; d.dirty = False; d.word_uid = None; d.injected = []
    d.judge.words_mtime = 0; d.judge.words = {"en": set(w for w in words if w.isascii()), "ru": set(w for w in words if not w.isascii())}
    d.judge.user_words = lambda: d.judge.words
    d.note_rw = lambda *a: None; d.caps = lambda: False; d.env_ok = lambda uid: True
    d.begin = lambda token, attr: ([], [])
    d.finish = lambda g, later: None
    d.tap = lambda code, shift=False: d.injected.append((code, shift))
    return d

def key(ch, lay):
    for code, (lo, up) in CH[lay].items():
        if ch == lo: return code, False
        if ch == up: return code, True
    raise KeyError(ch)

def type_word(d, text, lay, space=True):
    d.layout = lay
    for c in text:
        code, sh = key(c, lay)
        d.on_key(code, 1)
        d.word = d.word  # (shift is read from held; the case does not matter for these checks)
    if space:
        d.on_key(E.KEY_SPACE, 1)
        d.do_pending() if d.pending else None

bad = 0; n = 0
def check(what, got, want):
    global bad, n
    n += 1
    if got != want:
        bad += 1; print(f"  FAIL linux-ctx: {what}: got {got!r} want {want!r}")

def fixed(d, text, lay):
    """Types a word and returns whether the daemon corrected it."""
    before = len(d.injected)
    type_word(d, text, lay)
    return len(d.injected) > before

# 1. lone «b» after a Russian word → fixed; after an English word → also «и» (lower-case b/d only); «c» after English → kept
d = new_daemon(); type_word(d, "привет", "ru"); check("prev layout after a Russian word", d.prev and d.prev["layout"], "ru")
check("b after Russian word", fixed(d, "b", "en"), True)
d = new_daemon(); type_word(d, "hello", "en"); check("b after English word", fixed(d, "b", "en"), True)
d = new_daemon(); type_word(d, "hello", "en"); check("c after English word is kept", fixed(d, "c", "en"), False)
d = new_daemon(); type_word(d, "привет", "ru"); check("c after Russian word", fixed(d, "c", "en"), True)
# 2. no previous word: kept
d = new_daemon(); check("b without a previous word", fixed(d, "b", "en"), False)
# 3. the context is dropped by Enter, a mouse click path (prev=None), Ctrl, a word with digits
d = new_daemon(); type_word(d, "привет", "ru"); d.on_key(E.KEY_ENTER, 1); check("Enter clears the context", d.prev, None)
d = new_daemon(); type_word(d, "привет", "ru"); d.held = {"k": {E.KEY_LEFTCTRL}}; d.on_key(E.KEY_C, 1); d.held = {}
check("Ctrl+key clears the context", d.prev, None)
d = new_daemon(); type_word(d, "привет", "ru"); d.on_key(E.KEY_1, 1); d.on_key(E.KEY_SPACE, 1)
check("a word with a digit clears the context", d.prev, None)
# 4. the context expires after 30 s and does not cross windows
d = new_daemon(); type_word(d, "привет", "ru"); d.prev["t"] -= 31; check("expired context", d.prev_layout("w1"), None)
d = new_daemon(); type_word(d, "привет", "ru"); check("other window", d.prev_layout("w2"), None)
# 5. a double space keeps the context
d = new_daemon(); type_word(d, "привет", "ru"); d.on_key(E.KEY_SPACE, 1); check("double space keeps it", d.prev_layout("w1"), "ru")
# 6. words: EasyKitchen typed in the Russian layout is fixed, a brand typed right is kept
d = new_daemon(); check("EasyKitchen typed in RU", fixed(d, "уфынлшесрут", "ru"), True)
d = new_daemon(); check("easykitchen typed right", fixed(d, "easykitchen", "en"), False)
def retype(text, frm, to):
    return "".join(CH[to][key(c, frm)[0]][0] for c in text)
d = new_daemon(words=["qwertyfoo"]); check("user word typed in RU", fixed(d, retype("qwertyfoo", "en", "ru"), "ru"), True)
print(f"linux-daemon-ctx: {n - bad}/{n} passed")
sys.exit(1 if bad else 0)
