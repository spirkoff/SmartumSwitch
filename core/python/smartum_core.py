"""SmartumSwitch core (reference implementation): decides whether a word was typed in the wrong layout.
Data lives in core/data and core/dict; the same rules are implemented in C# (windows/SmartumSwitch.Core)."""
import ctypes, json, math, os, re

CORE = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
LAYOUT = json.load(open(os.path.join(CORE, "data", "layout.json"), encoding="utf-8"))
RULES = json.load(open(os.path.join(CORE, "data", "rules.json"), encoding="utf-8"))
OTHER = {"en": "ru", "ru": "en"}
_LET = re.compile(r"[a-zA-Zа-яёА-ЯЁ]")

def is_letter(c):
    return bool(_LET.fullmatch(c))

def maps():
    L = LAYOUT
    e2r = dict(zip(L["en_lower"] + L["en_upper"], L["ru_lower"] + L["ru_upper"]))
    return e2r, {v: k for k, v in e2r.items()}

E2R, R2E = maps()

def retype(text, frm):
    """What the same keys give in the other layout."""
    m = E2R if frm == "en" else R2E
    return "".join(m.get(c, c) for c in text)

def core_word(s):
    return re.sub(r"^[^a-zA-Zа-яёА-ЯЁ]+|[^a-zA-Zа-яёА-ЯЁ]+$", "", s)

class Speller:
    def __init__(self):
        L = ctypes.CDLL("libhunspell-1.7.so.0")
        L.Hunspell_create.restype = ctypes.c_void_p
        L.Hunspell_create.argtypes = [ctypes.c_char_p, ctypes.c_char_p]
        L.Hunspell_spell.argtypes = [ctypes.c_void_p, ctypes.c_char_p]
        d = os.path.join(CORE, "dict")
        self.L = L
        self.h = {lay: L.Hunspell_create(os.path.join(d, f + ".aff").encode(), os.path.join(d, f + ".dic").encode())
                  for lay, f in (("ru", "ru_RU"), ("en", "en_US"))}
    def ok(self, lay, w):
        return bool(self.L.Hunspell_spell(self.h[lay], w.encode()))

# 0.4.2 (same rules as Windows 0.4.1 / macOS 0.1.7, see RULES.md 1a, 1b, 3b)
BUILTIN_BRANDS = {"craftreports", "easykitchen"}
# Russian one-letter words typed on the Latin keys: и=b в=d к=r о=j с=c у=e я=z а=f
SINGLE_RU = {"b": "и", "d": "в", "r": "к", "j": "о", "c": "с", "e": "у", "z": "я", "f": "а"}
_CAMEL = re.compile(r"(?<=[a-zа-яё])(?=[A-ZА-ЯЁ])")

class Judge:
    def __init__(self, exceptions=(), user_words=()):
        self.sp = Speller()
        self.bg = json.load(open(os.path.join(CORE, "data", "bigrams.json"), encoding="utf-8"))
        self.short = {k: set(v) for k, v in RULES["short_words"].items()}
        cs = RULES.get("common_short", {})
        self.common = {k: set(self.short[k]) | set(cs.get(k, [])) for k in ("ru", "en")}
        self.suspect = {k: set(cs.get("suspect_valid", {}).get(k, [])) for k in ("ru", "en")}
        self.exc = {w.lower() for w in exceptions}
        self.words = {w.lower() for w in user_words}
    def is_brand(self, s):
        s = s.lower()
        return len(s) >= 2 and (s in BUILTIN_BRANDS or s in self.words)
    def camel_valid(self, w, lay):
        if len(w) < 5 or not all(map(is_letter, w)):
            return False
        parts = _CAMEL.split(w)
        return len(parts) >= 2 and all(len(p) >= 2 for p in parts) and all(self.sp.ok(lay, p) for p in parts)
    @staticmethod
    def single_letter(d, L, prev):
        """A lone Latin letter between words: after a Russian word any of the eight, after an English one only lower-case b/d."""
        if L != "en" or len(d) != 1 or not ("a" <= d.lower() <= "z") or d.lower() not in SINGLE_RU:
            return False, "short"
        if prev == "ru":
            return True, "single"
        if prev == "en" and d.islower() and d in "bd":
            return True, "single"
        return False, "short"
    def score(self, w, lay):
        b = self.bg[lay]; tot = b["tot"]; c = b["c"]; sm = RULES["bigram_smoothing"]
        w = "^" + w.lower() + "$"
        s = [math.log((c.get(x + y, 0) + sm) / tot) for x, y in zip(w, w[1:])]
        return sum(s) / len(s), min(s)
    def should_fix(self, disp, other, L, O, prev=None):
        d, o = core_word(disp), core_word(other)
        if d.lower() in self.exc or o.lower() in self.exc or disp.lower() in self.exc:
            return False, "exception"
        if self.is_brand(d):
            return False, "brand"
        if self.is_brand(o) and all(map(is_letter, o)):
            return True, "brand_other"
        nd = sum(map(is_letter, d)); no = sum(map(is_letter, o))
        if nd == 1 and no == 1 and prev is not None:
            return self.single_letter(d, L, prev)
        if no < RULES["min_letters"] or no < nd:
            return False, "short"
        if not all(map(is_letter, o)):
            return False, "punct"
        if d and self.sp.ok(L, d):
            # Rule 3a: a short word the dictionary accepts only as an abbreviation (jr, vs, kb), or with an edge key
            # that is a letter in the other layout (dc` = всё), may still be the other layout's common word.
            allcaps = nd >= 2 and d.isupper()
            if no <= 3 and nd <= 3 and not allcaps and o.lower() in self.common[O]:
                dl = d.lower()
                if no > nd or dl in self.suspect[L] or (nd == 2 and dl not in self.common[L]):
                    return True, "short_valid"
            return False, "valid"
        if self.camel_valid(d, L):
            return False, "camel_valid"
        if self.camel_valid(o, O):
            return True, "camel"
        if no == 2:
            return (o.lower() in self.short[O] and d.lower() not in self.short[L]), "short2"
        if self.sp.ok(O, o):
            return True, "dict"
        if no >= RULES["bigram_min_letters"] and d and all(map(is_letter, d)):
            sd = self.score(d, L); so = self.score(o, O)
            if (so[0] - sd[0] >= RULES["bigram_avg_margin"] and sd[1] <= RULES["bigram_displayed_min_max"]
                    and so[1] >= RULES["bigram_other_min_min"]):
                return True, "bigram"
        return False, "unsure"
