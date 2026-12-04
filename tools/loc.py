"""
Terralayer localization helper (dev only; not shipped).

  python tools/loc.py scan FILE...          list the user-facing string literals in each file, numbered
  python tools/loc.py apply FILE SPEC [N]   wrap the chosen literals: SPEC = "all", "all-3,7", "1,2,5-9"
                                            (N: wrap with Loc.N, a marker for data tables, instead of Loc.T)
  python tools/loc.py extract               collect every Loc.T / Loc.N template into tools/loc/en.json
                                            and write Localization/en-US_Mods.Terralayer.Text.hjson
  python tools/loc.py export [START] [END]  print templates START..END numbered (for translating)
  python tools/loc.py build                 tools/loc/<culture>.txt ("N<TAB>text" lines) -> hjson files
  python tools/loc.py missing CULTURE       numbers with no translation yet

Keys are "T" + 12 hex digits of the FNV-1a 64 hash of the runtime English text (see Common/Utilities/Loc.cs).
"""
import json
import os
import re
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
LOCDIR = os.path.join(ROOT, 'tools', 'loc')
CULTURES = ['de-DE', 'es-ES', 'fr-FR', 'it-IT', 'pl-PL', 'pt-BR', 'ru-RU', 'zh-Hans']


def key_of(text):
    h = 14695981039346656037
    for b in text.encode('utf-8'):
        h ^= b
        h = (h * 1099511628211) & 0xFFFFFFFFFFFFFFFF
    return 'T%012x' % (h & 0xFFFFFFFFFFFF)


# ---------------------------------------------------------------- C# literal parsing

def unescape(s):
    out = []
    i = 0
    while i < len(s):
        c = s[i]
        if c == '\\' and i + 1 < len(s):
            n = s[i + 1]
            m = {'n': '\n', 't': '\t', 'r': '\r', '"': '"', "'": "'", '\\': '\\', '0': '\0'}
            if n in m:
                out.append(m[n]); i += 2; continue
            if n == 'u':
                out.append(chr(int(s[i + 2:i + 6], 16))); i += 6; continue
        out.append(c)
        i += 1
    return ''.join(out)


def skip_string(src, i):
    """src[i] starts a literal ("..", $"..", @"..", $@".."); returns end index (exclusive)."""
    interp = verbatim = False
    while src[i] in '$@':
        if src[i] == '$':
            interp = True
        else:
            verbatim = True
        i += 1
    assert src[i] == '"'
    i += 1
    while True:
        c = src[i]
        if interp and c == '{':
            if src[i + 1] == '{':
                i += 2; continue
            i = skip_hole(src, i + 1)
            continue
        if c == '\\' and not verbatim:
            i += 2; continue
        if c == '"':
            if verbatim and src[i + 1] == '"':
                i += 2; continue
            return i + 1
        i += 1


def skip_hole(src, i):
    depth = 0
    while True:
        c = src[i]
        if c in '"$@' and (c == '"' or src[i + 1] in '"$@'):
            i = skip_string(src, i); continue
        if c == "'":
            i = skip_char(src, i); continue
        if c in '({[':
            depth += 1
        elif c in ')]':
            depth -= 1
        elif c == '}':
            if depth == 0:
                return i + 1
            depth -= 1
        i += 1


def skip_char(src, i):
    i += 1
    if src[i] == '\\':
        i += 2
        while src[i] != "'":
            i += 1
        return i + 1
    return i + 2


def literals(src):
    """Every top-level string literal: (start, end)."""
    out = []
    i, n = 0, len(src)
    while i < n:
        c = src[i]
        if c == '/' and i + 1 < n and src[i + 1] == '/':
            i = src.find('\n', i)
            if i < 0:
                break
            continue
        if c == '/' and i + 1 < n and src[i + 1] == '*':
            i = src.find('*/', i) + 2
            continue
        if c == "'":
            i = skip_char(src, i); continue
        if c == '"' or (c in '$@' and i + 1 < n and (src[i + 1] == '"' or (src[i + 1] in '$@' and i + 2 < n and src[i + 2] == '"'))):
            # not part of an identifier like a@"..
            e = skip_string(src, i)
            out.append((i, e))
            i = e
            continue
        i += 1
    return out


def parse_literal(lit):
    """-> (parts, interp): parts = [('text', runtime_text) | ('hole', expr, fmt)]"""
    interp = lit.startswith('$') or lit.startswith('@$')
    verbatim = '@' in lit[:2]
    body_start = lit.index('"') + 1
    body = lit[body_start:-1]
    parts = []
    if not interp:
        txt = body.replace('""', '"') if verbatim else unescape(body)
        return [('text', txt)], False
    i = 0
    buf = []
    while i < len(body):
        c = body[i]
        if c == '{':
            if body[i + 1] == '{':
                buf.append('{'); i += 2; continue
            if buf:
                parts.append(('text', ''.join(buf) if verbatim else unescape(''.join(buf)))); buf = []
            e = skip_hole(body + '}', i + 1)  # end after the closing brace
            hole = body[i + 1:e - 1]
            expr, fmt = split_hole(hole)
            parts.append(('hole', expr.strip(), fmt))
            i = e
            continue
        if c == '}' and i + 1 < len(body) and body[i + 1] == '}':
            buf.append('}'); i += 2; continue
        if c == '\\' and not verbatim:
            buf.append(body[i:i + 2]); i += 2; continue
        buf.append(c)
        i += 1
    if buf:
        parts.append(('text', ''.join(buf) if verbatim else unescape(''.join(buf))))
    return parts, True


def split_hole(h):
    depth = 0
    i = 0
    while i < len(h):
        c = h[i]
        if c in '"$@' and (c == '"' or (i + 1 < len(h) and h[i + 1] in '"$@')):
            i = skip_string(h + ' ', i); continue
        if c == "'":
            i = skip_char(h, i); continue
        if c in '([{':
            depth += 1
        elif c in ')]}':
            depth -= 1
        elif c in ':,' and depth == 0:
            return h[:i], h[i:]
        i += 1
    return h, ''


def text_of(parts):
    return ''.join(p[1] if p[0] == 'text' else '{}' for p in parts)


# ---------------------------------------------------------------- what counts as user-facing

SKIP_LINE = re.compile(
    r'tag\[|tag\.Get|tag\.ContainsKey|ContainsKey\(|Logger\.|Request<|Texture|Terraria/Images|Assets/|GetSource_|'
    r'SoundStyle|case "|nameof\(|Mod\.Find|TryFind|GetLocalization|Language\.GetText|RegisterKeybind|Regex|'
    r'const string|\[Label|\[Tooltip|\[Header|GetShopName|NPCShop\(|Condition\(\$?"Mods\.|'
    r'"Mods\.|LocalizationCategory|DllImport|Equals\(|StartsWith\(|EndsWith\(|\.Contains\("|Split\(|'
    r'override string (Texture|Name|HeadTexture|Command|LocalizationCategory)|AddRecipeGroup|'
    r'ModContent\.Find|Find<|"Terralayer[A-Za-z]*"\)|throw new')


def user_facing(text, line):
    t = text.replace('{}', '').strip()
    if not re.search(r'[A-Za-z]', t):
        return False
    if SKIP_LINE.search(line):
        return False
    if re.fullmatch(r'[a-z][A-Za-z0-9_.]*', t):        # identifiers, tag keys
        return False
    if re.fullmatch(r'[A-Za-z0-9_./\\-]+\.(png|cs|hjson|json|txt|ogg|wav)', t):
        return False
    if re.fullmatch(r'[A-Z][A-Za-z0-9]*(/[A-Za-z0-9]+)+', t):   # paths
        return False
    if re.fullmatch(r'[A-Za-z0-9]+_[A-Za-z0-9_]+', t):
        return False
    if re.fullmatch(r'#?[0-9A-Fa-f]{6}', t) or re.fullmatch(r'[xX]\d*|[NFD]\d|0\.0+|#,?0', t):
        return False
    return True


def candidates(path):
    src = open(path, encoding='utf-8').read()
    out = []
    for s, e in literals(src):
        lit = src[s:e]
        ls = src.rfind('\n', 0, s) + 1
        le = src.find('\n', e)
        line = src[ls:le if le >= 0 else len(src)]
        before = src[max(0, s - 7):s]
        if before.endswith('Loc.T(') or before.endswith('Loc.N('):
            continue
        try:
            parts, interp = parse_literal(lit)
        except Exception:
            continue
        prev = src[max(0, s - 4):s].rstrip()
        in_ternary = 'Loc.' in line and (prev.endswith('?') or prev.endswith(':')) and             re.search(r'[A-Za-z]', text_of(parts)) and not re.fullmatch(r'#?[0-9A-Fa-f]{6}', text_of(parts))
        worded_hole = interp and any(p[0] == 'hole' for p in parts) and re.search(r'[A-Za-z]{3,}', text_of(parts).replace('{}', ' '))             and not SKIP_LINE.search(line)
        if not in_ternary and not worded_hole and not user_facing(text_of(parts), line):
            continue
        out.append((s, e, lit, src.count('\n', 0, s) + 1, parts))
    return src, out


# ---------------------------------------------------------------- rewriting

PLURAL = re.compile(r'^\(?\s*(.+?)\s*(==|!=|>)\s*1\s*\?\s*"([^"]*)"\s*:\s*"([^"]*)"\s*\)?$', re.S)


def to_call(parts, fn):
    template = []
    args = []
    for k, p in enumerate(parts):
        if p[0] == 'text':
            template.append(p[1].replace('{', '{{').replace('}', '}}') if any(q[0] == 'hole' for q in parts) else p[1])
            continue
        expr, fmt = p[1], p[2]
        m = PLURAL.match(expr)
        if m and not fmt:
            count, op, a, b = m.groups()
            one, many = (a, b) if op == '==' else (b, a)
            # the word the suffix belongs to: trailing letters of the template so far
            joined = ''.join(template)
            w = re.search(r"[A-Za-z']*$", joined).group(0)
            joined = joined[:len(joined) - len(w)]
            template = [joined]
            args.append(count)
            template.append('{^%d:%s%s;%s%s}' % (len(args) - 1, w, one, w, many))
            continue
        args.append(expr)
        template.append('{%d%s}' % (len(args) - 1, fmt))
    t = ''.join(template)
    lit = json.dumps(t, ensure_ascii=False)
    return f'Loc.{fn}({lit}' + ''.join(', ' + a for a in args) + ')'


def parse_spec(spec, n):
    if spec.startswith('all'):
        chosen = set(range(1, n + 1))
        if spec.startswith('all-'):
            chosen -= parse_ids(spec[4:])
        return chosen
    return parse_ids(spec)


def parse_ids(s):
    ids = set()
    for part in s.split(','):
        part = part.strip()
        if not part:
            continue
        if '-' in part:
            a, b = part.split('-')
            ids |= set(range(int(a), int(b) + 1))
        else:
            ids.add(int(part))
    return ids


def ensure_using(src):
    if 'using Terralayer.Common.Utilities;' in src or re.search(r'namespace Terralayer\.Common\.Utilities\b', src):
        return src
    m = list(re.finditer(r'^using [^;]+;\r?\n', src, re.M))
    nl = '\r\n' if '\r\n' in src else '\n'
    if m:
        at = m[-1].end()
        return src[:at] + 'using Terralayer.Common.Utilities;' + nl + src[at:]
    return 'using Terralayer.Common.Utilities;' + nl + src


def cmd_scan(files):
    for f in files:
        _, cs = candidates(f)
        print(f'== {os.path.relpath(f, ROOT)} ({len(cs)})')
        for i, (s, e, lit, line, parts) in enumerate(cs, 1):
            show = lit if len(lit) < 150 else lit[:147] + '...'
            print(f'{i:3} L{line}: {show}')


def cmd_apply(f, spec, fn='T'):
    src, cs = candidates(f)
    chosen = parse_spec(spec, len(cs))
    out = src
    for i in sorted(chosen, reverse=True):
        s, e, lit, line, parts = cs[i - 1]
        out = out[:s] + to_call(parts, fn) + out[e:]
    if chosen:
        out = ensure_using(out)
    open(f, 'w', encoding='utf-8', newline='').write(out)
    print(f'{os.path.relpath(f, ROOT)}: wrapped {len(chosen)} of {len(cs)}')


# ---------------------------------------------------------------- extraction / translation files

CALL = re.compile(r'Loc\.[TN]\(\s*"')


def all_cs():
    for d, _, fs in os.walk(ROOT):
        if any(x in d for x in ('\\obj', '/obj', '\\bin', '/bin', '.git', 'tools')):
            continue
        for f in fs:
            if f.endswith('.cs') and f != 'Loc.cs':
                yield os.path.join(d, f)


def cmd_extract():
    texts = []
    seen = set()
    for f in sorted(all_cs()):
        src = open(f, encoding='utf-8').read()
        for m in CALL.finditer(src):
            s = m.end() - 1
            e = skip_string(src, s)
            t = unescape(src[s + 1:e - 1])
            if t not in seen:
                seen.add(t)
                texts.append(t)
    os.makedirs(LOCDIR, exist_ok=True)
    old = []
    p = os.path.join(LOCDIR, 'en.json')
    if os.path.exists(p):
        old = json.load(open(p, encoding='utf-8'))
    # Numbers never change (the translation files are numbered): texts no longer used keep their place, new
    # ones go on the end. Only the texts in use are written out.
    order = old + [t for t in texts if t not in set(old)]
    json.dump(order, open(p, 'w', encoding='utf-8'), ensure_ascii=False, indent=0)
    write_hjson('en-US', {key_of(t): t for t in order if t in seen})
    print(f'{len(order)} texts ({len(order) - len(old)} new, {len(order) - len(seen)} unused)')


def write_hjson(culture, entries):
    path = os.path.join(ROOT, 'Localization', f'{culture}_Mods.Terralayer.Text.hjson')
    lines = ['# Terralayer text. Keys are hashes of the English (see Common/Utilities/Loc.cs); generated by tools/loc.py.', '']
    for k, v in entries.items():
        lines.append(f'{k}: {json.dumps(v, ensure_ascii=False)}')
    open(path, 'w', encoding='utf-8', newline='\n').write('\n'.join(lines) + '\n')


def english():
    return json.load(open(os.path.join(LOCDIR, 'en.json'), encoding='utf-8'))


def cmd_export(a=1, b=None):
    en = english()
    b = b or len(en)
    for i in range(a, min(b, len(en)) + 1):
        print(f'{i}\t{json.dumps(en[i - 1], ensure_ascii=False)[1:-1]}')


def read_tr(culture):
    import glob
    tr = {}
    for p in sorted(glob.glob(os.path.join(LOCDIR, f'{culture}*.txt'))):
        tr.update(read_tr_file(p))
    return tr


def read_tr_file(p):
    tr = {}
    for line in open(p, encoding='utf-8'):
        line = line.rstrip('\n')
        m = re.match(r'^(\d+)[\t|](.*)$', line)
        if not m:
            continue
        tr[int(m.group(1))] = json.loads('"' + m.group(2) + '"')
    return tr


def cmd_build():
    en = english()
    for c in CULTURES:
        tr = read_tr(c)
        entries = {}
        bad = []
        for i, t in enumerate(en, 1):
            if i not in tr:
                continue
            v = tr[i]
            # Same placeholders as the English, or it's not used.
            if sorted(re.findall(r'\{\d+[^}]*\}', v)) != sorted(re.findall(r'\{\d+[^}]*\}', t)) or \
                    sorted(re.findall(r'\{\^\d+:', v)) != sorted(re.findall(r'\{\^\d+:', t)):
                bad.append(i)
                continue
            entries[key_of(t)] = v
        write_hjson(c, entries)
        print(f'{c}: {len(entries)}/{len(en)}' + (f'  placeholder mismatch: {bad}' if bad else ''))


def cmd_missing(c):
    en = english()
    tr = read_tr(c)
    print([i for i in range(1, len(en) + 1) if i not in tr])


if __name__ == '__main__':
    a = sys.argv[1:]
    if a[0] == 'scan':
        cmd_scan([os.path.abspath(x) for x in a[1:]])
    elif a[0] == 'apply':
        cmd_apply(os.path.abspath(a[1]), a[2], a[3] if len(a) > 3 else 'T')
    elif a[0] == 'extract':
        cmd_extract()
    elif a[0] == 'export':
        cmd_export(int(a[1]) if len(a) > 1 else 1, int(a[2]) if len(a) > 2 else None)
    elif a[0] == 'build':
        cmd_build()
    elif a[0] == 'missing':
        cmd_missing(a[1])


# ---------------------------------------------------------------- the main hjson (names, configs, keybinds)

MAIN = os.path.join(ROOT, 'Localization', 'en-US_Mods.Terralayer.hjson')
VALUE = re.compile(r'^(\s*[A-Za-z0-9_.]+:\s)(.+)$')


def main_values():
    out = []
    for line in open(MAIN, encoding='utf-8'):
        m = VALUE.match(line.rstrip('\n'))
        if m and m.group(2).strip() not in ('{', '""') and m.group(2).strip() not in out:
            out.append(m.group(2).strip())
    return out


def cmd_main_export():
    for i, v in enumerate(main_values(), 1):
        print(f'{i}|{v}')


def cmd_main_build():
    vals = main_values()
    for c in CULTURES:
        p = os.path.join(LOCDIR, f'main.{c}.txt')
        if not os.path.exists(p):
            continue
        tr = read_tr_file(p)
        lines = []
        for line in open(MAIN, encoding='utf-8'):
            line = line.rstrip('\n')
            m = VALUE.match(line)
            if m and m.group(2).strip() in vals:
                n = vals.index(m.group(2).strip()) + 1
                if n in tr:
                    line = m.group(1) + tr[n]
            lines.append(line)
        out = os.path.join(ROOT, 'Localization', f'{c}_Mods.Terralayer.hjson')
        open(out, 'w', encoding='utf-8', newline='\n').write('\n'.join(lines) + '\n')
        print(f'{c}: {len(tr)}/{len(vals)}')


if __name__ == '__main__' and sys.argv[1] == 'main-export':
    cmd_main_export()
elif __name__ == '__main__' and sys.argv[1] == 'main-build':
    cmd_main_build()
