"""Draws Assets/Wayshard.png (20x26): a splinter of a rift, a cyan crystal with a swirl of rift light inside.
Standard library only (zlib + struct), so it runs without Pillow:  python tools/make_wayshard.py
"""
import os
import struct
import zlib

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
W, H = 20, 26

OUTLINE = (10, 22, 44, 255)
DARK = (28, 92, 140, 255)
MID = (58, 170, 220, 255)
LIGHT = (130, 232, 255, 255)
GLINT = (235, 252, 255, 255)
CORE = (180, 120, 255, 255)   # the rift's violet heart

# The shard: a tall, slightly tilted crystal (polygon in pixel space).
SHARD = [(10, 1), (15, 7), (17, 15), (12, 24), (7, 24), (3, 15), (5, 7)]


def inside(x, y, poly):
    """Even-odd rule, sampled at pixel centres."""
    px, py = x + 0.5, y + 0.5
    hit = False
    for i in range(len(poly)):
        (x1, y1), (x2, y2) = poly[i], poly[(i + 1) % len(poly)]
        if (y1 > py) != (y2 > py) and px < x1 + (py - y1) * (x2 - x1) / (y2 - y1):
            hit = not hit
    return hit


img = [[(0, 0, 0, 0)] * W for _ in range(H)]
for y in range(H):
    for x in range(W):
        if not inside(x, y, SHARD):
            continue
        # Facets: the left face is lit, the right face in shade, a ridge down the middle.
        ridge = 10 + (y - 12) * 0.15
        if x < ridge - 3:
            c = LIGHT
        elif x < ridge:
            c = MID
        elif x < ridge + 3:
            c = MID if y < 14 else DARK
        else:
            c = DARK
        img[y][x] = c

# Outline: any transparent pixel touching the shard.
edge = []
for y in range(H):
    for x in range(W):
        if img[y][x][3] == 0 and any(0 <= y + dy < H and 0 <= x + dx < W and img[y + dy][x + dx][3] and img[y + dy][x + dx] != OUTLINE
                                     for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1))):
            edge.append((x, y))
for x, y in edge:
    img[y][x] = OUTLINE

# The swirl: a little spiral of rift light, like the Riftwalker's portals.
for x, y in [(9, 11), (10, 11), (11, 12), (11, 13), (10, 14), (9, 14), (8, 13), (8, 12), (9, 12), (10, 13)]:
    img[y][x] = CORE
img[12][10] = GLINT
# Glints on the lit face.
for x, y in [(7, 6), (6, 8), (6, 9), (7, 17)]:
    img[y][x] = GLINT


def png(path, rows):
    raw = b''.join(b'\x00' + bytes(v for px in row for v in px) for row in rows)
    def chunk(tag, data):
        return struct.pack('>I', len(data)) + tag + data + struct.pack('>I', zlib.crc32(tag + data) & 0xFFFFFFFF)
    data = b'\x89PNG\r\n\x1a\n' + chunk(b'IHDR', struct.pack('>IIBBBBB', W, H, 8, 6, 0, 0, 0)) + chunk(b'IDAT', zlib.compress(raw, 9)) + chunk(b'IEND', b'')
    with open(path, 'wb') as f:
        f.write(data)


out = os.path.join(ROOT, 'Assets', 'Wayshard.png')
png(out, img)
print('wrote', out)
