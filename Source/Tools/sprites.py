"""Obstacles (solid / hazard) and decoration sprites."""
import numpy as np
from engine import Canvas, SS, hexc
from palette import *
from tiles import ogive, _talavera_strip


# ---------------------------------------------------------------- helpers
def lens(p0, p1, width, n=14, bend=0.0):
    """Leaf / blade polygon from base p0 to tip p1."""
    (x0, y0), (x1, y1) = p0, p1
    dx, dy = x1 - x0, y1 - y0
    ln = np.hypot(dx, dy)
    nx, ny = -dy / ln, dx / ln
    left, right = [], []
    for t in np.linspace(0, 1, n):
        w = width * np.sin(np.pi * min(1, t * 1.15 + 0.06)) * (1 - t) ** 0.35 / 2
        b = bend * ln * t * t
        cx, cy = x0 + dx * t + nx * b, y0 + dy * t + ny * b
        left.append((cx + nx * w, cy + ny * w))
        right.append((cx - nx * w, cy - ny * w))
    return left + [(x1 + nx * bend * ln, y1 + ny * bend * ln)] + right[::-1]


def rot_ellipse(cx, cy, rx, ry, ang_deg, n=48):
    a = np.deg2rad(ang_deg)
    t = np.linspace(0, 2 * np.pi, n, endpoint=False)
    x = rx * np.cos(t)
    y = ry * np.sin(t)
    return list(zip((cx + x * np.cos(a) - y * np.sin(a)).tolist(), (cy + x * np.sin(a) + y * np.cos(a)).tolist()))


def angle_of(p0, p1):
    return float(np.degrees(np.arctan2(p1[1] - p0[1], p1[0] - p0[0])))


def flower(c, cx, cy, r, seed, cols=(MARIGOLD, GOLD, ORANGE)):
    """Embroidered marigold / pompom flower: concentric satin rings."""
    outer = c.mask(lambda d: d.ellipse((cx - r, cy - r, cx + r, cy + r)))
    c.stitch(outer, cols[0], angle=60, tw=1.6, L=r * 0.9, seed=seed, shadow=0.4, slant=1.5)
    mid = c.mask(lambda d: d.ellipse((cx - r * 0.62, cy - r * 0.62, cx + r * 0.62, cy + r * 0.62)))
    c.stitch(mid, cols[1], angle=-30, tw=1.4, L=r * 0.6, seed=seed + 1, slant=1.5)
    core = c.mask(lambda d: d.ellipse((cx - r * 0.28, cy - r * 0.28, cx + r * 0.28, cy + r * 0.28)))
    c.stitch(core, cols[2], angle=0, tw=1.2, L=3, seed=seed + 2)
    c.outline(outer, 0.8, '#7a3a12', seed=seed + 3)


# -------------------------------------------------------------- obstacles
def spikes_maguey():
    """Hazard. 64x32. Row of agave thorns with red tips."""
    c = Canvas(64, 32)
    base = c.mask(lambda d: d.rrect((0, 22, 64, 32), 3))
    c.stitch(base, AGAVE_DARK, angle=0, tw=2.4, L=10, seed=1)
    spikes = [(8, 5), (20, 1), (32, 4), (44, 0), (56, 5)]
    allm = base.copy()
    for i, (x, ty) in enumerate(spikes):
        pts = [(x - 6.5, 28), (x, ty), (x + 6.5, 28)]
        m = c.mask(lambda d, pts=pts: d.poly(pts))
        c.stitch(m, AGAVE, angle=90, tw=1.8, L=8, seed=10 + i, shadow=0.0)
        hl = c.mask(lambda d, x=x, ty=ty: d.poly([(x - 1.2, 26), (x, ty + 3), (x + 1.8, 26)]))
        c.stitch(hl, ['#a9c7bd', '#b9d4c8'], angle=90, tw=1.2, L=6, seed=20 + i)
        tip = c.mask(lambda d, x=x, ty=ty: d.poly([(x - 2.6, ty + 9), (x, ty), (x + 2.6, ty + 9)]))
        c.stitch(tip, RED, angle=90, tw=1.2, L=4, seed=30 + i)
        allm = np.maximum(allm, m)
    c.outline(allm, 1.4, OUTLINE, inside=True, seed=40)
    c.a = allm
    return c.image()


def nopal():
    """Hazard. 64x96. Prickly-pear cactus with spines and tunas."""
    c = Canvas(64, 96)
    pads = [(32, 70, 19, 25, 0), (18, 36, 12, 17, -25), (44, 32, 13, 18, 20), (31, 14, 9, 12, -5)]
    allm = np.zeros((c.H, c.W), np.float32)
    trunk = c.mask(lambda d: d.poly([(26, 96), (28, 84), (36, 84), (38, 96)]))
    c.stitch(trunk, WOOD, angle=90, tw=2, L=6, seed=2)
    allm = np.maximum(allm, trunk)
    for i, (x, y, rx, ry, ang) in enumerate(pads):
        m = c.mask(lambda d, a=(x, y, rx, ry, ang): d.poly(rot_ellipse(*a)))
        c.stitch(m, NOPAL, angle=90 + ang, tw=2.2, L=9, seed=50 + i, shadow=0.45, slant=1.2)
        # lighter centre
        m2 = c.mask(lambda d, a=(x - 2, y - 2, rx * 0.55, ry * 0.6, ang): d.poly(rot_ellipse(*a)))
        c.stitch(m2, ['#86b04c', '#93ba55'], angle=90 + ang, tw=2.0, L=8, seed=60 + i)
        c.outline(m, 1.3, '#1f3a1c', seed=70 + i)
        allm = np.maximum(allm, m)
        # spine clusters: tiny cream cross-stitches
        rng = np.random.default_rng(i + 3)
        for k in range(int(rx * ry / 28)):
            t = rng.uniform(0, 2 * np.pi)
            rr = np.sqrt(rng.uniform(0.05, 0.75))
            a = np.deg2rad(ang)
            px = x + rr * rx * np.cos(t) * np.cos(a) - rr * ry * np.sin(t) * np.sin(a)
            py = y + rr * rx * np.cos(t) * np.sin(a) + rr * ry * np.sin(t) * np.cos(a)
            sp = c.mask(lambda d, px=px, py=py: (d.line([(px - 2, py - 2), (px + 2, py + 2)], 0.9),
                                                d.line([(px - 2, py + 2), (px + 2, py - 2)], 0.9)))
            c.paint(sp, hexc('#f3ead0'))
    # tunas (fruit)
    for i, (x, y) in enumerate([(24, 4), (38, 6), (52, 17)]):
        m = c.mask(lambda d, x=x, y=y: d.ellipse((x - 4, y - 4.5, x + 4, y + 4.5)))
        c.stitch(m, MAGENTA, angle=80, tw=1.5, L=5, seed=80 + i)
        c.outline(m, 1.0, '#4a1028', seed=90 + i)
        allm = np.maximum(allm, m)
    c.a = np.maximum(c.a * (allm > 0.01), allm)
    return c.image()


def crate():
    """Solid block. 64x64. Huacal (slatted wooden crate) with a flat top."""
    c = Canvas(64, 64)
    body = c.mask(lambda d: d.rect((0, 0, 64, 64)))
    c.stitch(body, ['#3a2518', '#2f1e14'], angle=0, tw=2.4, L=10, seed=3)  # dark interior
    for i, (y0, y1) in enumerate(((0, 11), (17, 28), (34, 45), (51, 64))):
        sl = c.mask(lambda d, y0=y0, y1=y1: d.rect((0, y0, 64, y1)))
        c.stitch(sl, WOOD, angle=0, tw=2.2, L=20, seed=100 + i, lvar=0.6, slant=0.3)
        ln = c.mask(lambda d, y1=y1: d.rect((0, y1 - 1.3, 64, y1)))
        c.paint(ln, hexc(WOOD_DARK[0]))
    for i, x0 in enumerate((0, 52)):
        post = c.mask(lambda d, x0=x0: d.rect((x0, 0, x0 + 12, 64)))
        c.stitch(post, ['#9a6a3e', '#a87545', '#8c5e36'], angle=90, tw=2.2, L=18, seed=120 + i, slant=0.3)
        c.outline(post, 0.9, WOOD_DARK[1], inside=True, seed=130 + i)
        for ny in (5, 22, 39, 56):
            nail = c.mask(lambda d, x0=x0, ny=ny: d.ellipse((x0 + 4.5, ny - 1.5, x0 + 7.5, ny + 1.5)))
            c.paint(nail, hexc('#2a2a2e'))
    diag = c.mask(lambda d: d.line([(12, 58), (52, 6)], width=6))
    c.stitch(diag, ['#9a6a3e', '#a87545'], angle=-52, tw=2.0, L=16, seed=140)
    c.outline(diag, 0.9, WOOD_DARK[1], seed=141)
    top = c.mask(lambda d: d.rect((0, 0, 64, 3)))
    c.stitch(top, ['#c08a55', '#b07a48'], angle=0, tw=1.4, L=10, seed=150)
    c.outline(body, 2.0, OUTLINE, inside=True, seed=160)
    c.a = body
    return c.image()


def pillar():
    """Solid block. 64x128. Broken Gothic column with flat walkable top."""
    c = Canvas(64, 128)
    shaft = c.mask(lambda d: d.rect((6, 14, 58, 112)))
    c.stitch(shaft, CANTERA, angle=90, tw=3.0, L=16, seed=5)
    for i, x in enumerate((16, 25, 34, 43, 50)):
        fl = c.mask(lambda d, x=x: d.rect((x - 1, 18, x + 1, 108)))
        c.paint(fl * 0.85, hexc(CANTERA_DARK[0]))
    shade = c.mask(lambda d: d.rect((44, 14, 58, 112)))
    c.rgb = c.rgb * (1 - 0.22 * shade[..., None])
    cap = c.mask(lambda d: d.poly([(0, 0), (64, 0), (64, 9), (58, 15), (6, 15), (0, 9)]))
    c.stitch(cap, CANTERA_TRIM, angle=0, tw=1.9, L=10, seed=6, shadow=0.4)
    band = c.mask(lambda d: d.rect((3, 9, 61, 11)))
    c.paint(band * 0.8, hexc(CANTERA_DARK[1]))
    # crack across the shaft (it's broken)
    cr = c.mask(lambda d: d.line([(6, 58), (20, 62), (28, 56), (40, 66), (58, 60)], width=1.3))
    c.paint(cr, hexc(OUTLINE))
    base = c.mask(lambda d: d.poly([(6, 112), (58, 112), (64, 118), (64, 128), (0, 128), (0, 118)]))
    c.stitch(base, CANTERA_TRIM, angle=0, tw=1.9, L=10, seed=7)
    allm = np.clip(shaft + cap + base, 0, 1)
    c.outline(allm, 1.8, OUTLINE, inside=True, seed=8)
    c.a = allm
    return c.image()


# ------------------------------------------------------------------ decor
def cempasuchil():
    """Decor. 96x48. Marigold bush (sits on the ground)."""
    c = Canvas(96, 48)
    allm = np.zeros((c.H, c.W), np.float32)
    rng = np.random.default_rng(11)
    for i in range(16):
        bx = rng.uniform(10, 86)
        ang = rng.uniform(-150, -30)
        ln = rng.uniform(14, 24)
        tip = (bx + ln * np.cos(np.deg2rad(ang)), 48 + ln * np.sin(np.deg2rad(ang)))
        m = c.mask(lambda d, bx=bx, tip=tip: d.poly(lens((bx, 48), tip, 7)))
        c.stitch(m, GREEN_MID + GREEN_DARK[:1], angle=ang, tw=1.6, L=6, seed=200 + i)
        allm = np.maximum(allm, m)
    c.outline(allm, 0.9, '#1c2a18', seed=230)
    for i, (x, y, r) in enumerate([(20, 26, 9), (40, 16, 10), (60, 24, 9.5), (78, 30, 8), (50, 34, 7)]):
        flower(c, x, y, r, 240 + 5 * i)
        allm = np.maximum(allm, c.mask(lambda d, x=x, y=y, r=r: d.ellipse((x - r - 1, y - r - 1, x + r + 1, y + r + 1))))
    c.a = np.where(allm > 0.01, np.maximum(c.a, allm), 0)
    return c.image()


def grass_tuft():
    """Decor. 64x32."""
    c = Canvas(64, 32)
    allm = np.zeros((c.H, c.W), np.float32)
    rng = np.random.default_rng(4)
    for i in range(14):
        bx = rng.uniform(6, 58)
        ang = rng.uniform(-125, -55)
        ln = rng.uniform(12, 28)
        tip = (bx + ln * np.cos(np.deg2rad(ang)), 32 + ln * np.sin(np.deg2rad(ang)))
        m = c.mask(lambda d, bx=bx, tip=tip, i=i: d.poly(lens((bx, 32), tip, 4.5, bend=0.08 * (1 if i % 2 else -1))))
        c.stitch(m, GRASS[1:5], angle=ang, tw=1.3, L=7, seed=300 + i, t=lambda x, y: 1 - y / 32)
        allm = np.maximum(allm, m)
    c.outline(allm, 0.8, '#1c2a18', seed=330)
    c.a = np.where(allm > 0.01, np.maximum(c.a, allm), 0)
    return c.image()


def agave_plant():
    """Decor. 128x96. Blue agave rosette (no red tips: decoration, not hazard)."""
    c = Canvas(128, 96)
    allm = np.zeros((c.H, c.W), np.float32)
    leaves = [(-172, 52), (-8, 52), (-155, 62), (-25, 62), (-138, 74), (-42, 74), (-120, 84), (-60, 84),
              (-104, 90), (-76, 90), (-90, 70)]
    base = (64, 92)
    for i, (ang, ln) in enumerate(leaves):
        a = np.deg2rad(ang)
        tip = (base[0] + ln * np.cos(a), base[1] + ln * np.sin(a) * 0.98)
        bend = 0.06 if ang < -90 else -0.06
        m = c.mask(lambda d, tip=tip, bend=bend: d.poly(lens(base, tip, 15, bend=bend)))
        c.stitch(m, AGAVE, angle=ang, tw=1.9, L=12, seed=400 + i, shadow=0.35)
        mid = c.mask(lambda d, tip=tip, bend=bend: d.poly(lens(base, tip, 5, bend=bend)))
        c.stitch(mid, ['#86aba3', '#93b6ad'], angle=ang, tw=1.4, L=10, seed=420 + i)
        c.outline(m, 1.0, '#203432', seed=440 + i)
        allm = np.maximum(allm, m)
    c.a = np.where(allm > 0.01, np.maximum(c.a, allm), 0)
    return c.image()


def papel_picado():
    """Decor. 512x96. String of cut-paper flags (holes are transparent)."""
    c = Canvas(512, 96)
    allm = np.zeros((c.H, c.W), np.float32)
    sag = lambda x: 8 + 14 * np.sin(np.pi * x / 512)
    cols = [RED, MARIGOLD, MAGENTA, TEAL, CREAM, PURPLE, ORANGE, GOLD]
    n = 8
    for i in range(n):
        x0 = 8 + i * 62
        x1 = x0 + 52
        yt = sag((x0 + x1) / 2)
        yb = yt + 58
        # body with zig-zag bottom
        pts = [(x0, yt), (x1, yt), (x1, yb)]
        for k in range(8, -1, -1):
            pts.append((x0 + k * 52 / 8, yb + (5 if k % 2 else 0)))
        m = c.mask(lambda d, pts=pts: d.poly(pts))
        cx, cy = (x0 + x1) / 2, yt + 28
        holes = c.mask(lambda d, cx=cx, cy=cy, x0=x0, x1=x1, yt=yt: (
            [d.ellipse((cx + 9 * np.cos(t) - 4, cy + 9 * np.sin(t) - 4, cx + 9 * np.cos(t) + 4, cy + 9 * np.sin(t) + 4))
             for t in np.linspace(0, 2 * np.pi, 8, endpoint=False)],
            [d.poly([(x, yt + 7), (x + 3, yt + 10), (x, yt + 13), (x - 3, yt + 10)]) for x in np.linspace(x0 + 7, x1 - 7, 5)],
            [d.poly([(x, yt + 44), (x + 3, yt + 48), (x, yt + 52), (x - 3, yt + 48)]) for x in np.linspace(x0 + 9, x1 - 9, 4)]))
        core = c.mask(lambda d, cx=cx, cy=cy: d.ellipse((cx - 3.5, cy - 3.5, cx + 3.5, cy + 3.5)))
        flag = np.clip(m - holes + core, 0, 1)
        c.stitch(flag, cols[i % len(cols)], angle=90, tw=1.8, L=14, seed=500 + i, slant=0.4)
        c.outline(flag, 0.9, OUTLINE, inside=True, seed=520 + i)
        allm = np.maximum(allm, flag)
    xs = np.linspace(0, 512, 64)
    cord = c.mask(lambda d: d.line(list(zip(xs.tolist(), [sag(x) for x in xs])), width=2.2))
    c.stitch(cord, ROPE, angle=0, tw=1.1, L=5, seed=560)
    allm = np.maximum(allm, cord)
    c.a = np.where(allm > 0.01, np.maximum(c.a, allm) * (allm > 0.01), 0)
    return c.image()


def talavera_pot():
    """Decor. 64x80. Talavera planter with red geraniums."""
    c = Canvas(64, 80)
    allm = np.zeros((c.H, c.W), np.float32)
    rng = np.random.default_rng(9)
    for i in range(12):
        bx = rng.uniform(18, 46)
        ang = rng.uniform(-160, -20)
        ln = rng.uniform(14, 22)
        tip = (bx + ln * np.cos(np.deg2rad(ang)), 40 + ln * np.sin(np.deg2rad(ang)))
        m = c.mask(lambda d, bx=bx, tip=tip: d.poly(lens((bx, 40), tip, 9)))
        c.stitch(m, GREEN_MID, angle=ang, tw=1.6, L=6, seed=600 + i)
        allm = np.maximum(allm, m)
    c.outline(allm, 0.8, '#1c2a18', seed=620)
    for i, (x, y) in enumerate([(22, 18), (36, 12), (46, 22), (30, 26)]):
        flower(c, x, y, 6, 630 + 5 * i, cols=(RED, ['#d8453a'], ['#f0c44a']))
        allm = np.maximum(allm, c.mask(lambda d, x=x, y=y: d.ellipse((x - 7, y - 7, x + 7, y + 7))))
    body = c.mask(lambda d: d.poly([(10, 44), (54, 44), (50, 76), (46, 80), (18, 80), (14, 76)]))
    c.stitch(body, TAL_WHITE, angle=90, tw=1.8, L=10, seed=650, shadow=0.4)
    band = c.mask(lambda d: d.rect((10, 52, 54, 58)))
    c.stitch(band * body, TAL_BLUE, angle=0, tw=1.4, L=6, seed=651)
    for i, x in enumerate((20, 32, 44)):
        dm = c.mask(lambda d, x=x: d.poly([(x, 61), (x + 5, 67), (x, 73), (x - 5, 67)]))
        c.stitch(dm * body, TAL_BLUE, angle=45, tw=1.3, L=4, seed=660 + i)
        dt = c.mask(lambda d, x=x: d.ellipse((x - 1.8, 65.2, x + 1.8, 68.8)))
        c.paint(dt, hexc(TAL_YELLOW[0]))
    rim = c.mask(lambda d: d.rrect((7, 40, 57, 47), 2))
    c.stitch(rim, TAL_BLUE, angle=0, tw=1.5, L=8, seed=670)
    pot = np.clip(body + rim, 0, 1)
    c.outline(pot, 1.2, OUTLINE, inside=True, seed=680)
    allm = np.maximum(allm, pot)
    c.a = np.where(allm > 0.01, np.maximum(c.a, allm), 0)
    return c.image()


def olla():
    """Decor. 64x64. Clay pot with painted band."""
    c = Canvas(64, 64)
    body = c.mask(lambda d: (d.ellipse((6, 16, 58, 64)), d.rect((20, 6, 44, 20))))
    c.stitch(body, ['#b5643a', '#a85a33', '#c06e42'], angle=90, tw=2.0, L=12, seed=700, shadow=0.0)
    rim = c.mask(lambda d: d.rrect((16, 4, 48, 11), 3))
    c.stitch(rim, ['#c47548', '#b86a3f'], angle=0, tw=1.6, L=8, seed=701)
    band = c.mask(lambda d: d.rect((6, 30, 58, 36)))
    c.stitch(band * body, CREAM, angle=0, tw=1.4, L=6, seed=702)
    for i, x in enumerate(range(12, 56, 8)):
        dt = c.mask(lambda d, x=x: d.ellipse((x - 1.8, 39.5, x + 1.8, 43)))
        c.paint(dt * body, hexc(CREAM[0]))
    sh = c.mask(lambda d: d.ellipse((30, 18, 64, 64)))
    c.rgb = c.rgb * (1 - 0.2 * (sh * body)[..., None])
    allm = np.clip(body + rim, 0, 1)
    c.outline(allm, 1.3, OUTLINE, inside=True, seed=710)
    c.a = allm
    return c.image()


def lamp_post():
    """Decor. 48x192. Colonial wrought-iron lantern post."""
    c = Canvas(48, 192)
    allm = np.zeros((c.H, c.W), np.float32)
    post = c.mask(lambda d: (d.rect((21, 50, 27, 182)), d.rect((15, 178, 33, 192)), d.rect((18, 60, 30, 66))))
    c.stitch(post, CHARCOAL, angle=90, tw=1.6, L=12, seed=800)
    scroll = c.mask(lambda d: (d.line([(24, 70), (12, 66), (8, 58), (12, 52)], width=2),
                               d.line([(24, 70), (36, 66), (40, 58), (36, 52)], width=2)))
    c.stitch(scroll, CHARCOAL, angle=0, tw=1.2, L=4, seed=801)
    glass = c.mask(lambda d: d.poly([(12, 18), (36, 18), (33, 44), (15, 44)]))
    c.stitch(glass, ['#f6c766', '#f2b24a', '#f8dc98'], angle=90, tw=1.6, L=7, seed=802,
             t=lambda x, y: 1 - (y - 18) / 26.0)
    frame = c.mask(lambda d: (d.poly([(8, 18), (24, 2), (40, 18)]), d.rect((10, 44, 38, 50)),
                              d.rect((23, 18, 25, 44))))
    c.stitch(frame, CHARCOAL, angle=0, tw=1.4, L=6, seed=803)
    allm = np.clip(post + scroll + glass + frame, 0, 1)
    c.outline(allm, 1.0, OUTLINE, seed=804)
    c.a = np.where(allm > 0.01, np.maximum(c.a, allm), 0)
    return c.image()


def arena_gate():
    """Decor. 256x416. Archway marking the entrance to the arena (walk-through)."""
    W, H = 256, 416
    c = Canvas(W, H)
    allm = np.zeros((c.H, c.W), np.float32)
    # bell gable (espadaña) on top
    gable = c.mask(lambda d: d.poly([(78, 72), (78, 40), (100, 40), (128, 6), (156, 40), (178, 40), (178, 72)]))
    c.stitch(gable, STUCCO, angle=90, tw=2.2, L=14, seed=900, shadow=0.0)
    niche = c.mask(lambda d: d.poly(ogive(112, 144, 68, 30)))
    c.stitch(niche, WINDOW, angle=90, tw=1.8, L=8, seed=901)
    bell = c.mask(lambda d: (d.poly([(119, 62), (121, 48), (128, 43), (135, 48), (137, 62)]),
                             d.ellipse((125, 61, 131, 67))))
    c.stitch(bell, GOLD, angle=90, tw=1.4, L=6, seed=902)
    c.outline(bell, 0.8, '#6b4a12', seed=903)
    allm = np.maximum(allm, gable)
    # arch block
    arch_outer = c.mask(lambda d: d.rect((0, 70, W, 150)))
    opening = c.mask(lambda d: d.poly(ogive(44, 212, 150, 92, spring=150)))
    arch = np.clip(arch_outer - opening, 0, 1)
    c.stitch(arch, ADOBE, angle=0, tw=2.6, L=14, seed=910, shadow=0.0)
    # talavera frieze across the top of the arch
    fr = c.mask(lambda d: d.rect((0, 72, W, 88)))
    tmp = Canvas(W, H)
    _talavera_strip(tmp, 72, 16, 1)
    c.rgb = c.rgb * (1 - fr[..., None]) + tmp.rgb * fr[..., None]
    c.a = np.maximum(c.a, fr)
    # voussoir trim around the opening
    ring = np.clip(c.mask(lambda d: d.poly(ogive(36, 220, 150, 84, spring=150))) - opening, 0, 1) * \
        (1 - c.mask(lambda d: d.rect((0, 0, W, 88))))
    c.stitch(ring, STUCCO, angle=0, tw=1.8, L=8, seed=920)
    c.outline(ring, 0.9, OUTLINE, seed=921)
    allm = np.maximum(allm, arch)
    # pillars
    for i, x0 in enumerate((0, W - 44)):
        p = c.mask(lambda d, x0=x0: d.rect((x0, 150, x0 + 44, H)))
        c.stitch(p, ADOBE, angle=90, tw=2.6, L=16, seed=930 + i)
        cap = c.mask(lambda d, x0=x0: d.rect((x0 - 0, 146, x0 + 44, 158)))
        c.stitch(cap, STUCCO, angle=0, tw=1.8, L=9, seed=940 + i)
        panel = c.mask(lambda d, x0=x0: d.rect((x0 + 10, 180, x0 + 34, 380)))
        c.stitch(panel, RED, angle=90, tw=1.8, L=14, seed=950 + i)
        c.outline(panel, 1.0, GOLD[2], seed=955 + i, inside=True)
        for k, y in enumerate(range(200, 380, 36)):
            dm = c.mask(lambda d, x0=x0, y=y: d.poly([(x0 + 22, y - 8), (x0 + 29, y), (x0 + 22, y + 8), (x0 + 15, y)]))
            c.stitch(dm, GOLD, angle=45, tw=1.3, L=4, seed=960 + k)
        base = c.mask(lambda d, x0=x0: d.rect((x0, H - 18, x0 + 44, H)))
        c.stitch(base, STONE, angle=0, tw=2, L=10, seed=970 + i)
        sh = c.mask(lambda d, x0=x0: d.rect((x0 + 30, 158, x0 + 44, H)))
        c.rgb = c.rgb * (1 - 0.2 * (sh * p)[..., None])
        allm = np.maximum(allm, p)
    allm = np.maximum(allm, fr)
    c.outline(allm, 1.6, OUTLINE, inside=True, seed=990)
    c.a = np.where(allm > 0.01, np.maximum(c.a * (allm > 0.01), allm), 0)
    return c.image()
