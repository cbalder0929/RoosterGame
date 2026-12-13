"""Ground tiles, arena tiles and floating platforms (PNG bounds == collision rect)."""
import numpy as np
from engine import Canvas, SS, hexc
from scipy import ndimage
from palette import *

T = 64


def _soil(c, seed=3):
    full = np.ones((c.H, c.W), np.float32)
    c.stitch(full, SOIL, angle=0, tw=3.4, L=15, seed=seed, jitter=0.07)


def _pebbles(c, items, seed=40):
    for i, (x, y, rx, ry, kind) in enumerate(items):
        m = c.mask(lambda d, x=x, y=y, rx=rx, ry=ry: d.ellipse((x - rx, y - ry, x + rx, y + ry)))
        if kind == 'stone':
            cols, ang = ['#8d8790', '#9e98a0', '#7c7680'], 30
        elif kind == 'cream':
            cols, ang = ['#d9cba8', '#cbbb94'], -30
        else:  # terracotta shard
            cols, ang = ['#b5643a', '#a3552f'], 60
        c.stitch(m, cols, angle=ang, tw=2.2, L=6, seed=seed + i, shadow=0.35)
        c.outline(m, 1.0, OUTLINE, seed=seed + 50 + i)


def _grass_band(c, depth=13):
    w = c.w

    def gpoly(d):
        xs = np.arange(-2, w + 3, 2)
        ys = depth + 2.6 * np.sin(2 * np.pi * 3 * xs / 64.0) + 1.6 * np.sin(2 * np.pi * 5 * xs / 64.0 + 1.3)
        pts = [(-2, 0)] + list(zip(xs.tolist(), ys.tolist())) + [(w + 2, 0)]
        d.poly(pts)

    g = c.mask(gpoly)
    _stitch_grass(c, g, depth, shadow=0.45)
    # bright rim along the walkable top edge
    rim = c.mask(lambda d: d.rect((-2, 0, w + 2, 3)))
    c.stitch(rim * g, GRASS_RIM, angle=0, tw=1.6, L=7, seed=19, jitter=0.04)
    return g


def _stitch_grass(c, m, depth=13, shadow=0.0):
    c.stitch(m, GRASS[::-1], angle=92, tw=2.6, L=9, seed=17, t=lambda x, y: y / (depth + 4), dither=0.9,
             shadow=shadow, slant=0.5)


def _grass_drip(c, g, side):
    """Grass spilling over the exposed corner. Drawn without wrap-around so the
    opposite edge of the tile stays identical to the plain tiles."""
    w = c.w
    if side == 'left':
        gd = c.mask(lambda d: d.poly([(0, 0), (7, 0), (6, 30), (3, 38), (0, 34)]))
    else:
        gd = c.mask(lambda d: d.poly([(w, 0), (w - 7, 0), (w - 6, 30), (w - 3, 38), (w, 34)]))
    half = np.zeros_like(g)
    if side == 'left':
        half[:, :14 * SS] = 1
    else:
        half[:, -14 * SS:] = 1
    gd = np.clip(gd - g, 0, 1) * half
    _stitch_grass(c, gd)
    dist = ndimage.distance_transform_edt(~(np.maximum(gd, g) > 0.5))
    ring = ((dist > 0) & (dist <= 0.9 * SS)).astype(np.float32)
    ring = ndimage.gaussian_filter(ring, 0.6) * (1 - g)
    c.paint(ring * half, hexc(OUTLINE))


TOP_PEBBLES = [
    [(16, 42, 6, 4, 'stone'), (46, 54, 3, 2.2, 'cream')],
    [(40, 38, 8, 5, 'stone'), (14, 55, 3.5, 2.5, 'shard')],
    [(26, 50, 3.2, 2.3, 'cream'), (52, 34, 4, 2.8, 'stone')],
]
FILL_PEBBLES = [
    [(18, 20, 5, 3.4, 'stone'), (44, 48, 3, 2.2, 'shard')],
    [(36, 26, 9, 6, 'stone'), (12, 52, 3, 2.2, 'cream')],
    [(50, 14, 3.4, 2.4, 'cream'), (20, 40, 4.4, 3, 'stone'), (46, 54, 2.6, 2, 'stone')],
]


def _roots(c, variant, seed):
    if variant != 2:
        return
    m = c.mask(lambda d: d.line([(4, 30), (14, 34), (20, 31), (30, 38), (36, 36)], width=1.4))
    c.stitch(m, SOIL_DARK, angle=10, tw=1.2, L=4, seed=seed)


def ground_top(edge=None, variant=0):
    # edge tiles use the same periodic stitch field so their inner side joins the plain tiles
    c = Canvas(T, T, period=True, period_y=True)
    _soil(c)
    _pebbles(c, TOP_PEBBLES[variant], seed=40 + 10 * variant)
    _roots(c, variant, 77)
    g = _grass_band(c)
    c.outline(g, 0.9, OUTLINE, seed=7)  # thin line under the grass drips
    if edge:
        _grass_drip(c, g, edge)
    # crisp dark line exactly at the walkable surface (y = 0)
    top = c.mask(lambda d: d.rect((-2, 0, T + 2, 1.5)))
    c.paint(top, hexc(OUTLINE))
    if edge:
        _side_edge(c, edge, corner=True)
    return c.image()


def ground_fill(edge=None, variant=0):
    c = Canvas(T, T, period=True, period_y=True)
    _soil(c)
    _pebbles(c, FILL_PEBBLES[variant], seed=60 + 10 * variant)
    if edge:
        _side_edge(c, edge, corner=False)
    return c.image()


def _side_edge(c, edge, corner):
    """Dark side wall + optional rounded top corner; keeps texture continuous
    on the inner side so it still joins ground_top / ground_fill."""
    w, h = c.w, c.h
    r = 9
    if corner:
        # cut the outer corner (transparent)
        if edge == 'left':
            cut = c.mask(lambda d: d.rect((0, 0, r, r)))
            keep = c.mask(lambda d: d.ellipse((0, 0, 2 * r, 2 * r)))
        else:
            cut = c.mask(lambda d: d.rect((w - r, 0, w, r)))
            keep = c.mask(lambda d: d.ellipse((w - 2 * r, 0, w, 2 * r)))
        hole = np.clip(cut - keep, 0, 1)
        c.a = c.a * (1 - hole)
    # side shading band
    if edge == 'left':
        band = c.mask(lambda d: d.rect((0, 0, 7, h)))
        line = c.mask(lambda d: d.rect((0, 0, 2, h)))
    else:
        band = c.mask(lambda d: d.rect((w - 7, 0, w, h)))
        line = c.mask(lambda d: d.rect((w - 2, 0, w, h)))
    shade = band * (c.a > 0.5)
    c.rgb = c.rgb * (1 - 0.28 * shade[..., None])
    c.paint(line * (c.a > 0.5), hexc(OUTLINE))
    if corner:
        # outline the rounded corner
        if edge == 'left':
            arc = c.mask(lambda d: d.ellipse((0, 0, 2 * r, 2 * r))) - c.mask(
                lambda d: d.ellipse((2, 2, 2 * r - 2, 2 * r - 2)))
            arc = arc * c.mask(lambda d: d.rect((0, 0, r, r)))
        else:
            arc = c.mask(lambda d: d.ellipse((w - 2 * r, 0, w, 2 * r))) - c.mask(
                lambda d: d.ellipse((w - 2 * r + 2, 2, w - 2, 2 * r - 2)))
            arc = arc * c.mask(lambda d: d.rect((w - r, 0, w, r)))
        c.paint(np.clip(arc, 0, 1), hexc(OUTLINE))


# ------------------------------------------------------------------ arena
def _talavera_strip(c, y0, size=16, rows=1):
    """Row(s) of talavera tiles; blue/white with yellow centres."""
    w = c.w
    for r in range(rows):
        for i in range(-1, w // size + 1):
            x = i * size
            y = y0 + r * size
            base = c.mask(lambda d, x=x, y=y: d.rect((x + 0.5, y + 0.5, x + size - 0.5, y + size - 0.5)))
            c.stitch(base, TAL_WHITE, angle=0, tw=1.8, L=6, seed=200 + i, jitter=0.03)
            cx, cy = x + size / 2, y + size / 2
            k = size * 0.42
            dia = c.mask(lambda d, cx=cx, cy=cy, k=k: d.poly([(cx, cy - k), (cx + k, cy), (cx, cy + k), (cx - k, cy)]))
            c.stitch(dia, TAL_BLUE, angle=45, tw=1.6, L=5, seed=230 + i)
            dot = c.mask(lambda d, cx=cx, cy=cy: d.ellipse((cx - 2.6, cy - 2.6, cx + 2.6, cy + 2.6)))
            c.stitch(dot, TAL_YELLOW, angle=0, tw=1.4, L=4, seed=260 + i)
            ring = c.mask(lambda d, x=x, y=y: d.rect((x + 2, y + 2, x + size - 2, y + size - 2))) - \
                c.mask(lambda d, x=x, y=y: d.rect((x + 3.4, y + 3.4, x + size - 3.4, y + size - 3.4)))
            c.paint(np.clip(ring, 0, 1), hexc(TAL_BLUE[0]))
    grout = c.mask(lambda d: [d.rect((i * size - 0.6, y0, i * size + 0.6, y0 + rows * size))
                              for i in range(-1, w // size + 2)])
    c.paint(grout * 0.8, hexc('#8a8174'))


def arena_top():
    c = Canvas(T, T, period=True, period_y=True)
    full = np.ones((c.H, c.W), np.float32)
    c.stitch(full, SAND_DARK + SAND[:1], angle=0, tw=3.4, L=16, seed=320)
    hi = c.mask(lambda d: d.rect((-2, 20, T + 2, 40)))
    c.stitch(hi, SAND, angle=0, tw=3.4, L=16, seed=320, t=lambda x, y: 1 - (y - 20) / 20.0, dither=1.2)
    _talavera_strip(c, 0, 16, 1)
    edge = c.mask(lambda d: d.rect((-2, 16, T + 2, 19)))
    c.stitch(edge, RED, angle=0, tw=1.5, L=8, seed=310)
    top = c.mask(lambda d: d.rect((-2, 0, T + 2, 1.5)))
    c.paint(top, hexc(OUTLINE))
    line = c.mask(lambda d: d.rect((-2, 19, T + 2, 20)))
    c.paint(line, hexc(OUTLINE))
    return c.image()


ARENA_PEBBLES = [[(14, 22)], [(44, 40), (20, 54)], []]


def arena_fill(variant=0):
    c = Canvas(T, T, period=True, period_y=True)
    full = np.ones((c.H, c.W), np.float32)
    c.stitch(full, SAND_DARK + SAND[:1], angle=0, tw=3.4, L=16, seed=320)
    for i, (x, y) in enumerate(ARENA_PEBBLES[variant]):
        m = c.mask(lambda d, x=x, y=y: d.ellipse((x - 3, y - 2, x + 3, y + 2)))
        c.stitch(m, ['#8d8790', '#9e98a0'], angle=30, tw=2, L=5, seed=330 + i, shadow=0.3)
        c.outline(m, 0.8)
    return c.image()


def ogive(x0, x1, ybase, ytop, spring=None):
    """Gothic pointed arch polygon (two circular arcs meeting at a point)."""
    w = x1 - x0
    spring = ybase - (ybase - ytop) * 0.45 if spring is None else spring
    h = spring - ytop
    # radius so that arcs centred on opposite springing points meet at apex
    r = (w * w / 4 + h * h) / w
    pts = [(x0, ybase), (x0, spring)]
    for t in np.linspace(0, 1, 12):
        ang = np.arctan2(h, r - w / 2) * t
        pts.append((x0 + r - r * np.cos(ang), spring - r * np.sin(ang)))
    for t in np.linspace(1, 0, 12):
        ang = np.arctan2(h, r - w / 2) * t
        pts.append((x1 - r + r * np.cos(ang), spring - r * np.sin(ang)))
    pts += [(x1, spring), (x1, ybase)]
    return pts


# -------------------------------------------------------------- platforms
def _frame(c, r=3):
    w, h = c.w, c.h
    body = c.mask(lambda d: d.rrect((0, 0, w, h), r))
    return body


def _finish(c, body, width=2.6):
    c.outline(body, width, OUTLINE, inside=True, seed=901)
    c.a = body.copy()


def platform_stone(tiles):
    w, h = tiles * T, 32
    c = Canvas(w, h)
    body = _frame(c)
    c.stitch(body, CANTERA, angle=0, tw=3.2, L=14, seed=410 + tiles)
    # gothic arcade carved into the front face (like the sanctuary's galleries)
    n = tiles * 2
    span = w / n
    for i in range(n):
        x0 = i * span + 5
        x1 = (i + 1) * span - 5
        cx = (x0 + x1) / 2
        arch = c.mask(lambda d, x0=x0, x1=x1: d.poly(ogive(x0, x1, 27, 11)))
        c.stitch(arch, WINDOW, angle=90, tw=1.8, L=5, seed=430 + i)
        c.outline(arch, 1.1, CANTERA_TRIM[1], seed=450 + i, tw=1.3, L=3)
    # block seams
    seams = c.mask(lambda d: [d.rect((k * 32 - 0.7, 8, k * 32 + 0.7, h)) for k in range(1, w // 32)])
    c.paint(seams * 0.7, hexc(CANTERA_DARK[0]))
    # cream trim on the walkable top
    trim = c.mask(lambda d: d.rect((0, 0, w, 7)))
    c.stitch(trim * body, CANTERA_TRIM, angle=0, tw=1.7, L=9, seed=470, jitter=0.04)
    under = c.mask(lambda d: d.rect((0, 7, w, 8.4)))
    c.paint(under * body, hexc(CANTERA_DARK[1]))
    # bottom shadow band
    bot = c.mask(lambda d: d.rect((0, h - 4, w, h)))
    c.rgb = c.rgb * (1 - 0.3 * (bot * body)[..., None])
    _finish(c, body)
    return c.image()


def platform_wood(tiles):
    w, h = tiles * T, 32
    c = Canvas(w, h)
    body = _frame(c, r=4)
    # two stacked planks
    for k, (y0, y1) in enumerate(((0, 16), (16, 32))):
        pl = c.mask(lambda d, y0=y0, y1=y1: d.rect((0, y0, w, y1))) * body
        c.stitch(pl, WOOD, angle=0, tw=2.4, L=22, seed=500 + k, lvar=0.6, slant=0.3)
        ln = c.mask(lambda d, y1=y1: d.rect((0, y1 - 1.6, w, y1)))
        c.paint(ln * body, hexc(WOOD_DARK[1]))
    # grain knots
    for i, x in enumerate(np.linspace(20, w - 20, tiles + 1)):
        kn = c.mask(lambda d, x=x, i=i: d.ellipse((x - 4, 6 + (i % 2) * 15, x + 4, 10 + (i % 2) * 15)))
        c.stitch(kn, WOOD_DARK, angle=0, tw=1.4, L=4, seed=520 + i)
    # rope lashings near the ends
    for x in (10, w - 22):
        rope = c.mask(lambda d, x=x: d.rect((x, 0, x + 12, h)))
        c.stitch(rope * body, ROPE, angle=70, tw=2.2, L=8, seed=540 + x, slant=1.4, gap=0.1)
        c.outline(rope * body, 0.8, '#6b5a3a', seed=560)
    # walkable top highlight
    top = c.mask(lambda d: d.rect((0, 0, w, 3)))
    c.stitch(top * body, ['#b07a48', '#c08a55'], angle=0, tw=1.4, L=10, seed=580)
    _finish(c, body)
    return c.image()


def platform_talavera(tiles):
    w, h = tiles * T, 32
    c = Canvas(w, h)
    body = _frame(c)
    c.stitch(body, ADOBE, angle=0, tw=3.0, L=13, seed=600 + tiles)
    _talavera_strip(c, 9, 16, 1)
    cap = c.mask(lambda d: d.rect((0, 0, w, 8)))
    c.stitch(cap * body, ['#a8452e', '#b85236', '#983c28'], angle=0, tw=2.0, L=10, seed=620)
    ln = c.mask(lambda d: d.rect((0, 8, w, 9.4)))
    c.paint(ln * body, hexc(OUTLINE))
    ln2 = c.mask(lambda d: d.rect((0, 25, w, 26.2)))
    c.paint(ln2 * body, hexc(OUTLINE))
    bot = c.mask(lambda d: d.rect((0, 26, w, h)))
    c.stitch(bot * body, ADOBE_SHADE, angle=0, tw=2.0, L=10, seed=640)
    _finish(c, body)
    return c.image()
