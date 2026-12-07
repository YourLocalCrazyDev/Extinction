"""
Makes "Shell Pixel", the game's own chunky pixel font, as a TrueType file. Every glyph is drawn below
as a little grid ('#' = pixel on), made bold by smearing one pixel to the right, and written out as
square outlines. No other font is used or copied.

    python Tools/fonts/make_shell_pixel.py

Writes Assets/Extinction/Resources/Fonts/ShellPixel.ttf. The game turns it into a TextMeshPro font
at runtime (Scripts/UI/UiTheme.cs). Lowercase letters use the capitals (an all-caps arcade look).
"""
import os
import struct
import time

PIXEL = 90          # font units per pixel
EM = 1000
CAP_ROWS = 7        # rows above the baseline; extra rows in a glyph go below it

G = {}

def glyph(ch, *rows):
    G[ch] = list(rows)

# ---------------------------------------------------------------- capitals (5 x 7, a few rounded corners)
glyph('A', ".###.", "#...#", "#...#", "#####", "#...#", "#...#", "#...#")
glyph('B', "####.", "#...#", "#...#", "####.", "#...#", "#...#", "####.")
glyph('C', ".###.", "#...#", "#....", "#....", "#....", "#...#", ".###.")
glyph('D', "####.", "#...#", "#...#", "#...#", "#...#", "#...#", "####.")
glyph('E', "#####", "#....", "#....", "####.", "#....", "#....", "#####")
glyph('F', "#####", "#....", "#....", "####.", "#....", "#....", "#....")
glyph('G', ".###.", "#...#", "#....", "#.###", "#...#", "#...#", ".####")
glyph('H', "#...#", "#...#", "#...#", "#####", "#...#", "#...#", "#...#")
glyph('I', "###", ".#.", ".#.", ".#.", ".#.", ".#.", "###")
glyph('J', "..###", "...#.", "...#.", "...#.", "#..#.", "#..#.", ".##..")
glyph('K', "#...#", "#..#.", "#.#..", "##...", "#.#..", "#..#.", "#...#")
glyph('L', "#....", "#....", "#....", "#....", "#....", "#....", "#####")
glyph('M', "#...#", "##.##", "#.#.#", "#.#.#", "#...#", "#...#", "#...#")
glyph('N', "#...#", "##..#", "#.#.#", "#..##", "#...#", "#...#", "#...#")
glyph('O', ".###.", "#...#", "#...#", "#...#", "#...#", "#...#", ".###.")
glyph('P', "####.", "#...#", "#...#", "####.", "#....", "#....", "#....")
glyph('Q', ".###.", "#...#", "#...#", "#...#", "#.#.#", "#..#.", ".##.#")
glyph('R', "####.", "#...#", "#...#", "####.", "#.#..", "#..#.", "#...#")
glyph('S', ".####", "#....", "#....", ".###.", "....#", "....#", "####.")
glyph('T', "#####", "..#..", "..#..", "..#..", "..#..", "..#..", "..#..")
glyph('U', "#...#", "#...#", "#...#", "#...#", "#...#", "#...#", ".###.")
glyph('V', "#...#", "#...#", "#...#", "#...#", "#...#", ".#.#.", "..#..")
glyph('W', "#...#", "#...#", "#...#", "#.#.#", "#.#.#", "##.##", "#...#")
glyph('X', "#...#", "#...#", ".#.#.", "..#..", ".#.#.", "#...#", "#...#")
glyph('Y', "#...#", "#...#", ".#.#.", "..#..", "..#..", "..#..", "..#..")
glyph('Z', "#####", "....#", "...#.", "..#..", ".#...", "#....", "#####")

# ---------------------------------------------------------------- digits
glyph('0', ".###.", "#...#", "#..##", "#.#.#", "##..#", "#...#", ".###.")
glyph('1', ".#.", "##.", ".#.", ".#.", ".#.", ".#.", "###")
glyph('2', ".###.", "#...#", "....#", "...#.", "..#..", ".#...", "#####")
glyph('3', "####.", "....#", "....#", ".###.", "....#", "....#", "####.")
glyph('4', "...#.", "..##.", ".#.#.", "#..#.", "#####", "...#.", "...#.")
glyph('5', "#####", "#....", "####.", "....#", "....#", "#...#", ".###.")
glyph('6', "..##.", ".#...", "#....", "####.", "#...#", "#...#", ".###.")
glyph('7', "#####", "....#", "...#.", "..#..", ".#...", ".#...", ".#...")
glyph('8', ".###.", "#...#", "#...#", ".###.", "#...#", "#...#", ".###.")
glyph('9', ".###.", "#...#", "#...#", ".####", "....#", "...#.", ".##..")

# ---------------------------------------------------------------- punctuation and symbols
glyph('.', ".", ".", ".", ".", ".", ".", "#")
glyph(',', ".", ".", ".", ".", ".", ".", "#", "#")
glyph('!', "#", "#", "#", "#", "#", ".", "#")
glyph('?', ".###.", "#...#", "....#", "...#.", "..#..", ".....", "..#..")
glyph(':', ".", ".", "#", ".", ".", "#", ".")
glyph(';', ".", ".", "#", ".", ".", "#", "#", "#")
glyph('-', "...", "...", "...", "###", "...", "...", "...")
glyph('+', ".....", "..#..", "..#..", "#####", "..#..", "..#..", ".....")
glyph('=', "....", "....", "####", "....", "####", "....", "....")
glyph('/', "....#", "....#", "...#.", "..#..", ".#...", "#....", "#....")
glyph('\'', "#", "#", ".", ".", ".", ".", ".")
glyph('"', "#.#", "#.#", "...", "...", "...", "...", "...")
glyph('(', ".#", "#.", "#.", "#.", "#.", "#.", ".#")
glyph(')', "#.", ".#", ".#", ".#", ".#", ".#", "#.")
glyph('[', "##", "#.", "#.", "#.", "#.", "#.", "##")
glyph(']', "##", ".#", ".#", ".#", ".#", ".#", "##")
glyph('%', "##..#", "##..#", "...#.", "..#..", ".#...", "#..##", "#..##")
glyph('#', ".#.#.", "#####", ".#.#.", ".#.#.", ".#.#.", "#####", ".#.#.")
glyph('_', ".....", ".....", ".....", ".....", ".....", ".....", "#####")
glyph('>', "#...", ".#..", "..#.", "...#", "..#.", ".#..", "#...")
glyph('<', "...#", "..#.", ".#..", "#...", ".#..", "..#.", "...#")
glyph('*', ".....", "#.#.#", ".###.", "#####", ".###.", "#.#.#", ".....")
glyph('&', ".##..", "#..#.", "#.#..", ".#...", "#.#.#", "#..#.", ".##.#")
glyph('|', "#", "#", "#", "#", "#", "#", "#")
glyph('·', ".", ".", ".", "#", ".", ".", ".")            # middle dot
glyph('●', ".....", ".###.", "#####", "#####", "#####", ".###.", ".....")  # filled egg
glyph('○', ".....", ".###.", "#...#", "#...#", "#...#", ".###.", ".....")  # empty egg
glyph('◐', ".....", ".###.", "##..#", "##..#", "##..#", ".###.", ".....")  # half egg
glyph('…', ".....", ".....", ".....", ".....", ".....", ".....", "#.#.#")  # ellipsis

SPACE_PIXELS = 4


def bold(rows):
    """Smear each pixel one to the right: chunky 2-pixel strokes."""
    out = []
    for r in rows:
        r2 = r + "."
        out.append("".join("#" if (r2[i] == "#" or (i > 0 and r2[i - 1] == "#")) else "." for i in range(len(r2))))
    return out


def rects(rows):
    """Pixels to rectangles: runs per row, merged downwards when the run below is the same."""
    runs = []  # (x0, x1, row)
    for ri, r in enumerate(rows):
        x = 0
        while x < len(r):
            if r[x] == "#":
                s = x
                while x < len(r) and r[x] == "#":
                    x += 1
                runs.append([s, x, ri, ri + 1])
            else:
                x += 1
    merged = []
    for run in runs:
        for m in merged:
            if m[0] == run[0] and m[1] == run[1] and m[3] == run[2]:
                m[3] = run[3]
                break
        else:
            merged.append(run)
    out = []
    for x0, x1, r0, r1 in merged:
        # rows count down from the top; row CAP_ROWS-1 sits on the baseline
        y_top = (CAP_ROWS - r0) * PIXEL
        y_bot = (CAP_ROWS - r1) * PIXEL
        out.append((x0 * PIXEL, y_bot, x1 * PIXEL, y_top))
    return out


def glyph_data(boxes):
    """A simple TrueType glyph: one clockwise square contour per box."""
    if not boxes:
        return b"", (0, 0, 0, 0), 0, 0
    xs = [b[0] for b in boxes] + [b[2] for b in boxes]
    ys = [b[1] for b in boxes] + [b[3] for b in boxes]
    bbox = (min(xs), min(ys), max(xs), max(ys))
    pts, ends = [], []
    for x0, y0, x1, y1 in boxes:
        pts += [(x0, y0), (x0, y1), (x1, y1), (x1, y0)]
        ends.append(len(pts) - 1)
    data = struct.pack(">hhhhh", len(boxes), *bbox)
    data += struct.pack(">" + "H" * len(ends), *ends)
    data += struct.pack(">H", 0)                       # no instructions
    data += bytes([0x01] * len(pts))                   # on-curve, 16-bit deltas
    px = py = 0
    xd, yd = b"", b""
    for x, y in pts:
        xd += struct.pack(">h", x - px)
        yd += struct.pack(">h", y - py)
        px, py = x, y
    data += xd + yd
    return data, bbox, len(pts), len(boxes)


def checksum(data):
    data += b"\0" * ((4 - len(data) % 4) % 4)
    return sum(struct.unpack(">%dI" % (len(data) // 4), data)) & 0xFFFFFFFF


def build(path):
    chars = list(G.keys())
    order = [".notdef", " "] + chars
    glyphs = []   # (data, bbox, advance, lsb, npts, ncont)
    # .notdef: a hollow box
    nd = ["#####", "#...#", "#...#", "#...#", "#...#", "#...#", "#####"]
    d, bb, npt, nc = glyph_data(rects(nd))
    glyphs.append((d, bb, 6 * PIXEL, bb[0], npt, nc))
    glyphs.append((b"", (0, 0, 0, 0), SPACE_PIXELS * PIXEL, 0, 0, 0))
    for ch in chars:
        rows = bold(G[ch])
        width = max(len(r.rstrip(".")) for r in rows)
        d, bb, npt, nc = glyph_data(rects(rows))
        glyphs.append((d, bb, (width + 1) * PIXEL, bb[0], npt, nc))

    # cmap: each character (and its lowercase twin) to its glyph
    cmap = {32: 1}
    for i, ch in enumerate(chars):
        gid = i + 2
        cmap[ord(ch)] = gid
        if ch.isalpha() and ch.isupper():
            cmap[ord(ch.lower())] = gid
    codes = sorted(cmap)

    # ---- glyf + loca
    glyf, loca = b"", []
    for g in glyphs:
        loca.append(len(glyf))
        data = g[0] + b"\0" * ((4 - len(g[0]) % 4) % 4)
        glyf += data
    loca.append(len(glyf))
    loca_t = struct.pack(">%dI" % len(loca), *loca)

    n = len(glyphs)
    all_bb = [g[1] for g in glyphs if g[0]]
    xmin = min(b[0] for b in all_bb); ymin = min(b[1] for b in all_bb)
    xmax = max(b[2] for b in all_bb); ymax = max(b[3] for b in all_bb)
    adv_max = max(g[2] for g in glyphs)
    asc, desc = CAP_ROWS * PIXEL + 2 * PIXEL, -3 * PIXEL

    now = int(time.time()) + 2082844800  # seconds since 1904
    head = struct.pack(">IIIIHHqqhhhhHHhhh", 0x00010000, 0x00010000, 0, 0x5F0F3CF5, 0x000B, EM,
                       now, now, xmin, ymin, xmax, ymax, 0, 8, 2, 1, 0)
    hhea = struct.pack(">IhhhH" + "h" * 11 + "H", 0x00010000, asc, desc, PIXEL, adv_max,
                       min(g[3] for g in glyphs), 0, xmax, 1, 0, 0, 0, 0, 0, 0, 0, n)
    maxp = struct.pack(">IHHHHHHHHHHHHHH", 0x00010000, n, max(g[4] for g in glyphs), max(g[5] for g in glyphs),
                       0, 0, 2, 0, 0, 0, 0, 0, 0, 0, 0)
    hmtx = b"".join(struct.pack(">Hh", g[2], g[3]) for g in glyphs)
    avg = int(sum(g[2] for g in glyphs) / n)
    os2 = struct.pack(">HhHHH" + "h" * 11, 4, avg, 700, 5, 0,
                      PIXEL * 6, PIXEL * 6, 0, PIXEL, PIXEL * 6, PIXEL * 6, 0, PIXEL * 4,   # sub / superscript
                      PIXEL, PIXEL * 3, 0)                                                 # strikeout, family
    os2 += bytes(10)                                   # panose
    os2 += struct.pack(">IIII", 1, 0, 0, 0)            # unicode ranges (basic latin)
    os2 += b"XTNC"
    os2 += struct.pack(">HHHhhhHHIIhhHHH", 0x0040, codes[0], min(codes[-1], 0xFFFF),
                       asc, desc, PIXEL, asc, -desc, 1, 0, 5 * PIXEL, CAP_ROWS * PIXEL, 0, 32, 1)

    # cmap format 4: one segment per code, then the 0xFFFF end segment
    segs = [(c, c, cmap[c]) for c in codes] + [(0xFFFF, 0xFFFF, 0)]
    segx2 = len(segs) * 2
    search = 2
    while search * 2 <= segx2:
        search *= 2
    entry = 0
    while (2 ** (entry + 1)) <= len(segs):
        entry += 1
    ends = b"".join(struct.pack(">H", s[1]) for s in segs)
    starts = b"".join(struct.pack(">H", s[0]) for s in segs)
    deltas = b"".join(struct.pack(">H", (s[2] - s[0]) & 0xFFFF if s[0] != 0xFFFF else 1) for s in segs)
    ranges = b"".join(struct.pack(">H", 0) for _ in segs)
    sub = struct.pack(">HHHHHHH", 4, 0, 0, segx2, search, entry, segx2 - search) + ends + b"\0\0" + starts + deltas + ranges
    sub = sub[:2] + struct.pack(">H", len(sub)) + sub[4:]
    cmap_t = struct.pack(">HHHHI", 0, 1, 3, 1, 12) + sub

    names = {1: "Shell Pixel", 2: "Regular", 3: "Extinction: Shell Pixel", 4: "Shell Pixel", 5: "Version 1.0",
             6: "ShellPixel-Regular"}
    recs, strings = b"", b""
    for nid, text in names.items():
        enc = text.encode("utf-16-be")
        recs += struct.pack(">HHHHHH", 3, 1, 0x409, nid, len(enc), len(strings))
        strings += enc
    name_t = struct.pack(">HHH", 0, len(names), 6 + len(recs)) + recs + strings
    post = struct.pack(">IIhhIIIII", 0x00030000, 0, -PIXEL, PIXEL, 0, 0, 0, 0, 0)

    tables = {b"OS/2": os2, b"cmap": cmap_t, b"glyf": glyf, b"head": head, b"hhea": hhea,
              b"hmtx": hmtx, b"loca": loca_t, b"maxp": maxp, b"name": name_t, b"post": post}
    tags = sorted(tables)
    num = len(tags)
    es = 0
    while (2 ** (es + 1)) <= num:
        es += 1
    sr = (2 ** es) * 16
    font = struct.pack(">IHHHH", 0x00010000, num, sr, es, num * 16 - sr)
    offset = 12 + 16 * num
    directory, body = b"", b""
    head_offset = 0
    for tag in tags:
        data = tables[tag]
        if tag == b"head":
            head_offset = offset
        directory += struct.pack(">4sIII", tag, checksum(data), offset, len(data))
        padded = data + b"\0" * ((4 - len(data) % 4) % 4)
        body += padded
        offset += len(padded)
    font += directory + body
    adjust = (0xB1B0AFBA - checksum(font)) & 0xFFFFFFFF
    font = font[:head_offset + 8] + struct.pack(">I", adjust) + font[head_offset + 12:]
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, "wb") as f:
        f.write(font)
    print("wrote", path, len(font), "bytes,", n, "glyphs,", len(codes), "characters")


if __name__ == "__main__":
    here = os.path.dirname(os.path.abspath(__file__))
    root = os.path.normpath(os.path.join(here, "..", ".."))
    build(os.path.join(root, "Assets", "Extinction", "Resources", "Fonts", "ShellPixel.ttf"))
