"""Pick candidate ids by line shape: python tools/loc_pick.py FILE MODE -> prints a SPEC for loc.py apply."""
import re, sys, os
sys.path.insert(0, os.path.dirname(__file__))
from loc import candidates

f, mode = sys.argv[1], sys.argv[2]
src, cs = candidates(os.path.abspath(f))
ids = []
for i, (s, e, lit, line, parts) in enumerate(cs, 1):
    ls = src.rfind('\n', 0, s) + 1
    le = src.find('\n', e)
    text = src[ls:le]
    col = s - ls
    if mode == 'kits':
        m = re.match(r'\s*new\("[^"]*", ("[^"]*"), HeirClass\.', text)
        if m:
            if col == m.start(1):
                ids.append(i)
            continue
        if re.search(r'new\("[^"]*", ItemID\.', text):          # variants
            if src[s - 4:s] == 'new(':
                ids.append(i)
            continue
        if re.match(r'\s*\[', text):
            continue
        ids.append(i)
    elif mode == 'notfirst':                                  # every literal but the first on a new( line
        first = re.match(r'\s*new\((")', text)
        if first and col == first.start(1):
            continue
        ids.append(i)
print(','.join(map(str, ids)))
