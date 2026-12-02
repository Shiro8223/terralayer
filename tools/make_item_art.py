"""Draws the item sprites added after 1.3 (standard library only, no Pillow):  python tools/make_item_art.py
  Assets/Wayshard.png          20x26  (1.3.2) a splinter of a rift: a cyan crystal with violet rift light inside
  Assets/SpelunkersCharter.png 24x24  (1.3.3) a parchment charter with a gold pickaxe crest and a wax seal
"""
import os
import struct
import zlib

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
CLEAR = (0, 0, 0, 0)


def canvas(w, h):
    return [[CLEAR] * w for _ in range(h)]


def inside(x, y, poly):
    """Even-odd rule, sampled at pixel centres."""
    px, py = x + 0.5, y + 0.5
    hit = False
    for i in range(len(poly)):
        (x1, y1), (x2, y2) = poly[i], poly[(i + 1) % len(poly)]
        if (y1 > py) != (y2 > py) and px < x1 + (py - y1) * (x2 - x1) / (y2 - y1):
            hit = not hit
    return hit


def outline(img, color):
    h, w = len(img), len(img[0])
    edge = [(x, y) for y in range(h) for x in range(w)
            if img[y][x][3] == 0 and any(0 <= y + dy < h and 0 <= x + dx < w and img[y + dy][x + dx][3] and img[y + dy][x + dx] != color
                                         for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)))]
    for x, y in edge:
        img[y][x] = color


def save(name, img):
    h, w = len(img), len(img[0])
    raw = b''.join(b'\x00' + bytes(v for px in row for v in px) for row in img)

    def chunk(tag, data):
        return struct.pack('>I', len(data)) + tag + data + struct.pack('>I', zlib.crc32(tag + data) & 0xFFFFFFFF)
    data = b'\x89PNG\r\n\x1a\n' + chunk(b'IHDR', struct.pack('>IIBBBBB', w, h, 8, 6, 0, 0, 0)) + chunk(b'IDAT', zlib.compress(raw, 9)) + chunk(b'IEND', b'')
    path = os.path.join(ROOT, 'Assets', name)
    with open(path, 'wb') as f:
        f.write(data)
    print('wrote', path)


def wayshard():
    W, H = 20, 26
    OUTLINE, DARK, MID, LIGHT, GLINT, CORE = (10, 22, 44, 255), (28, 92, 140, 255), (58, 170, 220, 255), (130, 232, 255, 255), (235, 252, 255, 255), (180, 120, 255, 255)
    shard = [(10, 1), (15, 7), (17, 15), (12, 24), (7, 24), (3, 15), (5, 7)]
    img = canvas(W, H)
    for y in range(H):
        for x in range(W):
            if inside(x, y, shard):
                ridge = 10 + (y - 12) * 0.15
                img[y][x] = LIGHT if x < ridge - 3 else MID if x < ridge else (MID if y < 14 else DARK) if x < ridge + 3 else DARK
    outline(img, OUTLINE)
    for x, y in [(9, 11), (10, 11), (11, 12), (11, 13), (10, 14), (9, 14), (8, 13), (8, 12), (9, 12), (10, 13)]:
        img[y][x] = CORE
    img[12][10] = GLINT
    for x, y in [(7, 6), (6, 8), (6, 9), (7, 17)]:
        img[y][x] = GLINT
    save('Wayshard.png', img)


def charter():
    W, H = 24, 24
    OUTLINE = (40, 24, 12, 255)
    ROLL, ROLL_DARK, ROLL_LIGHT = (176, 122, 70, 255), (120, 78, 40, 255), (214, 166, 108, 255)
    PAPER, PAPER_SHADE, INK = (240, 222, 178, 255), (214, 190, 140, 255), (150, 120, 80, 255)
    GOLD, GOLD_DARK, GOLD_LIGHT = (240, 190, 50, 255), (170, 120, 20, 255), (255, 236, 140, 255)
    HANDLE = (130, 86, 46, 255)
    SEAL, SEAL_DARK = (200, 40, 50, 255), (130, 20, 30, 255)
    img = canvas(W, H)
    # Paper body, with its lower edge in shade.
    for y in range(4, 20):
        for x in range(4, 20):
            img[y][x] = PAPER_SHADE if y >= 18 or x >= 18 else PAPER
    # Rolled ends top and bottom.
    for y, x0, x1 in [(2, 3, 21), (3, 2, 22), (4, 2, 22), (19, 2, 22), (20, 2, 22), (21, 3, 21)]:
        for x in range(x0, x1):
            img[y][x] = ROLL_LIGHT if y in (2, 19) else ROLL_DARK if y in (4, 21) else ROLL
    # A few lines of writing.
    for y in (7, 15, 17):
        for x in range(6, 18, 1):
            if (x + y) % 5:
                img[y][x] = INK if y != 7 else PAPER_SHADE
    # The crest: a gold pickaxe, head across the top, handle down the diagonal.
    for x, y in [(8, 9), (9, 8), (10, 8), (11, 8), (12, 8), (13, 8), (14, 8), (15, 9)]:
        img[y][x] = GOLD
    for x, y in [(9, 9), (14, 9)]:
        img[y][x] = GOLD_DARK
    for x, y in [(10, 7), (11, 7), (12, 7), (13, 7)]:
        img[y][x] = GOLD_LIGHT
    for x, y in [(11, 9), (11, 10), (12, 11), (12, 12), (13, 13), (13, 14)]:
        img[y][x] = HANDLE
    # Wax seal, bottom right.
    for x, y in [(16, 16), (17, 16), (15, 17), (16, 17), (17, 17), (18, 17), (16, 18), (17, 18)]:
        img[y][x] = SEAL
    img[17][17] = SEAL_DARK
    img[18][18] = SEAL_DARK
    outline(img, OUTLINE)
    save('SpelunkersCharter.png', img)


wayshard()
charter()
