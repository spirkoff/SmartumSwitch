# SmartumSwitch core rules (shared by Linux, Windows, macOS)

Input: the keys of one word (physical key index 0..33 from `data/layout.json` + Shift flag), the layout it was
shown in (L = en|ru) and Caps Lock. `shown` = the keys rendered in L, `other` = the same keys rendered in O.

1. Exceptions (`exceptions.txt`, case-insensitive, either form) → keep.
2. Strip non-letters at both ends. If `other` has fewer than 2 letters, or fewer letters than `shown`
   (e.g. `ютуб` → `.ne,`) → keep. If `other` still contains inner non-letters → keep.
3. `shown` is a valid word in L (hunspell) → keep, except rule 3a.
3a. (0.2.2, Windows + Python reference) If `shown` is valid but both have ≤ 3 letters, `other` is in `common_short[O]`
    (+ `short_words[O]`) and it is not ALL CAPS, fix when: the stripped edge keys of `shown` are letters in O
    (`dc`` = всё: `nd < no`), or `shown` is in `suspect_valid[L]`, or `shown` has 2 letters and is not in the common words of L
    (abbreviations such as `jr`, `kb`, `pf`, `ye`; real words like in/on/it/is/vs stay).
4. Exactly 2 letters: fix only if `other` is in `short_words[O]` and `shown` is not in `short_words[L]`.
5. `other` is a valid word in O → **fix**.
6. ≥4 letters, `shown` letters only: bigram scores (avg and min of log((count+0.1)/total), with ^ $ boundaries).
   Fix if avg(other)−avg(shown) ≥ 1.5 and min(shown) ≤ −9.0 and min(other) ≥ −9.5.
7. Otherwise keep.

Thresholds are in `data/rules.json`; letter-pair counts in `data/bigrams.json` (rebuild: `tools/build_bigrams.py`).
Tests: `tests/cases.json` (171 words) and `tests/cases_022.json` (63 words: short words, ё, edge letter keys; Windows + Python only for now), run with `python3 tests/run_tests.py` and
`dotnet run --project windows/SmartumSwitch.Tests`. Every platform must pass all of them.
Privacy rule for all platforms: typed text is never logged or sent; only counters and errors.

## 0.4.1 / macOS 0.1.7 additions (Windows .NET core and Swift core; Python/Linux: see linux/README)
These rules sit before 2 and between 3 and 4/5; `prev` = layout ("ru"/"en") of the word typed just before this one in the same place
(same window, ≤ 30 s, ended by a plain space; cleared by a click, Enter, Ctrl/Alt/Cmd or a navigation key), or unknown.
- 1a. **Names.** Built-in `CraftReports`, `EasyKitchen` plus the user's `words.txt` (case-insensitive). `shown` is a name → keep (`brand`);
  `other` is a name → **fix** (`brand_other`). `exceptions.txt` is checked first and wins (it blocks both).
- 1b. **Lone letter** (`shown` and `other` are one letter, L = en, `other` ∈ и в к о с у я а, `shown` not a/I): with `prev` = ru → fix;
  with `prev` = en → fix only a lower-case `b` (и) or `d` (в); otherwise keep. Unknown `prev`: Windows, Python and Linux keep; macOS fixes as in 0.1.6.
- 3b. **CamelCase.** Split a letters-only word of ≥ 5 letters at every capital that follows a lower-case letter; every part ≥ 2 letters.
  `shown` parts all valid in L → keep (`camel_valid`); `other` parts all valid in O → **fix** (`camel`). Case is kept.
