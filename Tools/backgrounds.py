"""Parallax background layers, foreground overlay and arena backdrop."""
import numpy as np
from PIL import Image
from scipy import ndimage
from engine import Canvas, SS, hexc, smoothstep
from palette import *
from tiles import ogive, _talavera_strip
from sprites import lens, rot_ellipse
import sprites


# ---------------------------------------------------------------- helpers
def periodic_ridge(cps, P, seed=0, noise=((9, 6), (23, 3), (51, 1.5)), smooth=18):
    """Smooth periodic ridge through control points; returns y(x) for x in 0..P-1."""
    cps = sorted(cps)
    xp = np.array([x for x, _ in cps], np.float64)
    yp = np.array([y for _, y in cps], np.float64)
    xe = np.concatenate([xp - P, xp, xp + P])
    ye = np.concatenate([yp, yp, yp])
    xs = np.arange(P, dtype=np.float64)
    y = np.interp(xs, xe, ye)
    y = ndimage.gaussian_filter1d(y, smooth, mode='wrap')
    rng = np.random.default_rng(seed)
    for k, a in noise:
        y += a * np.sin(2 * np.pi * k * xs / P + rng.uniform(0, 6.28))
    return y


def ridge_poly(r, bottom, P, step=2):
    xs = list(range(-8, P + 9, step))
    pts = [(x, float(r[x % P])) for x in xs]
    return pts + [(P + 8, bottom), (-8, bottom)]


def facet_masks(c, m, r, lean=0.35):
    """Split mask m into sun-lit / shadow facets using the ridge slope."""
    P = len(r)
    slope = np.gradient(ndimage.gaussian_filter1d(r, 28, mode='wrap'))
    X = c.xx / SS
    Y = c.yy / SS
    dy = Y - r[np.clip(X.astype(int), 0, P - 1)]
    xs = np.mod(X - lean * dy, P).astype(int)
    lit = (slope[xs] > 0).astype(np.float32)
    return m * lit, m * (1 - lit)


def haze(c, color, amount):
    hc = hexc(color)
    c.rgb = c.rgb * (1 - amount) + hc[None, None, :] * amount


def cloud_poly_draw(d, cx, cy, w, h, rng):
    n = max(3, int(w / (h * 1.1)))
    xs = np.linspace(cx - w / 2 + h * 0.7, cx + w / 2 - h * 0.7, n)
    for i, x in enumerate(xs):
        edge = min(i, n - 1 - i)
        rr = h * rng.uniform(0.65, 1.0) * (0.65 + 0.2 * min(edge, 2))
        d.ellipse((x - rr * 1.15, cy - rr * 1.5, x + rr * 1.15, cy + rr * 0.5))
    d.rrect((cx - w / 2, cy - h * 0.2, cx + w / 2, cy + h * 0.5), h * 0.35)


# ------------------------------------------------------------- far layer
def bg_far():
    W, H = 1280, 720
    c = Canvas(W, H, period=True)
    SUNX, SUNY = 820, 428

    def sky_t(x, y):
        dx = np.abs(x - SUNX)
        dx = np.minimum(dx, W - dx)
        glow = np.exp(-(dx / 330.0) ** 2 - ((y - 470) / 210.0) ** 2)
        return y / 520.0 * 0.85 + 0.34 * glow

    full = np.ones((c.H, c.W), np.float32)
    c.stitch(full, SKY, angle=0, tw=3.4, L=24, seed=1, t=sky_t, dither=0.75, lvar=0.5)

    # folk-art sun with stitched rays
    for i in range(16):
        a = np.deg2rad(i * 22.5)
        p0 = (SUNX + 62 * np.cos(a), SUNY + 62 * np.sin(a))
        p1 = (SUNX + (92 if i % 2 else 80) * np.cos(a), SUNY + (92 if i % 2 else 80) * np.sin(a))
        m = c.mask(lambda d, p0=p0, p1=p1: d.poly(lens(p0, p1, 14)))
        c.stitch(m, ['#f6c96a', '#f2b24a'] if i % 2 else ['#f8dc98', '#f6c96a'], angle=i * 22.5, tw=1.8,
                 L=10, seed=10 + i)
        c.outline(m, 0.7, '#c0602a', seed=50 + i)
    sun = c.mask(lambda d: d.ellipse((SUNX - 58, SUNY - 58, SUNX + 58, SUNY + 58)))
    c.stitch(sun, ['#fbecc0', '#f8dc98', '#f6c96a'], angle=0, tw=2.4, L=14, seed=30,
             t=lambda x, y: np.hypot(x - SUNX, y - SUNY) / 58.0, dither=0.5)
    ring = c.mask(lambda d: d.ellipse((SUNX - 40, SUNY - 40, SUNX + 40, SUNY + 40))) - \
        c.mask(lambda d: d.ellipse((SUNX - 36, SUNY - 36, SUNX + 36, SUNY + 36)))
    c.paint(np.clip(ring, 0, 1) * 0.7, hexc('#eb983c'))
    c.outline(sun, 1.4, '#b8502a', seed=31)

    # clouds: dark violet bodies, lit undersides
    rng = np.random.default_rng(7)
    clouds = [(140, 96, 300, 30), (520, 66, 360, 26), (1000, 120, 330, 34), (330, 220, 260, 28),
              (760, 250, 300, 30), (1180, 300, 240, 24), (90, 350, 220, 20), (600, 360, 380, 18),
              (980, 392, 260, 14), (300, 405, 200, 12)]
    for i, (cx, cy, w, h) in enumerate(clouds):
        r2 = np.random.default_rng(100 + i)
        m = c.mask(lambda d, a=(cx, cy, w, h), r2=r2: cloud_poly_draw(d, *a, r2))
        warm = cy / 420.0
        body = CLOUD_DARK if warm < 0.55 else ['#5a3a62', '#6a4468', '#7a4a6a']
        c.stitch(m, body, angle=0, tw=3.0, L=20, seed=200 + i, shadow=0.15, lvar=0.5)
        up = np.pad(m, ((0, 8 * SS), (0, 0)))[8 * SS:]
        under = np.clip(m - up, 0, 1)
        # mid-tone upper puffs (two-tone, like layered appliqué)
        top = np.clip(m - (np.pad(m, ((h * SS // 2, 0), (0, 0)))[:m.shape[0]]), 0, 1)
        c.stitch(top * 0.95, ['#6a4a72', '#7a5276'] if cy > 200 else ['#4e3a62', '#5a446c'], angle=0, tw=2.6, L=18,
                 seed=260 + i)
        lit = CLOUD_LIT if warm > 0.4 else ['#a8506a', '#c0605a', '#d8703f']
        c.stitch(under, lit, angle=0, tw=2.2, L=16, seed=220 + i, t=lambda x, y, cy=cy: (y - cy + 4) / 26.0)
        c.outline(m, 0.7, '#22192e', seed=240 + i)

    # distant mountain ranges
    rA = periodic_ridge([(0, 420), (180, 380), (380, 410), (560, 350), (700, 420), (820, 470), (940, 420),
                         (1080, 372), (1180, 405)], W, seed=3)
    mA = c.mask(lambda d: d.poly(ridge_poly(rA, H, W)))
    lit, shd = facet_masks(c, mA, rA)
    c.stitch(lit, MTN_FAR, angle=62, tw=3.0, L=18, seed=300, t=lambda x, y: (y - 360) / 200.0)
    c.stitch(shd, MTN_FAR_SHADE, angle=118, tw=3.0, L=18, seed=301)
    rimA = np.clip(mA - np.roll(mA, 4 * SS, axis=0), 0, 1)
    c.stitch(rimA, ['#b0707a', '#c0806f', '#9a6a7a'], angle=0, tw=1.6, L=10, seed=302)

    rB = periodic_ridge([(0, 500), (150, 470), (300, 520), (470, 455), (640, 505), (780, 540), (900, 520),
                         (1040, 470), (1200, 505)], W, seed=4)
    mB = c.mask(lambda d: d.poly(ridge_poly(rB, H, W)))
    lit, shd = facet_masks(c, mB, rB)
    c.stitch(lit, MTN_NEAR, angle=60, tw=3.0, L=18, seed=310, shadow=0.3)
    c.stitch(shd, MTN_NEAR_SHADE, angle=120, tw=3.0, L=18, seed=311)
    rimB = np.clip(mB - np.roll(mB, 3 * SS, axis=0), 0, 1)
    c.stitch(rimB, ['#8a5a70', '#9a6270'], angle=0, tw=1.4, L=10, seed=312)
    c.outline(mB, 0.8, '#231a30', seed=313)
    return c.image()


# ------------------------------------------------------------- mid layer
def house(c, x, by, w, h, seed, roof='shed', wall=None):
    rng = np.random.default_rng(seed)
    wall = wall or (STUCCO if rng.random() < 0.45 else ADOBE)
    body = c.mask(lambda d: d.rect((x, by - h, x + w, by)))
    c.stitch(body, wall, angle=90, tw=2.0, L=10, seed=seed, shadow=0.4)
    side = c.mask(lambda d: d.rect((x + w * 0.68, by - h, x + w, by)))
    c.rgb = c.rgb * (1 - 0.22 * side[..., None])
    if roof == 'shed':
        rf = c.mask(lambda d: d.poly([(x - 3, by - h + 3), (x - 3, by - h - 4), (x + w + 3, by - h - 9),
                                      (x + w + 3, by - h + 3)]))
    elif roof == 'gable':
        rf = c.mask(lambda d: d.poly([(x - 4, by - h + 2), (x + w / 2, by - h - h * 0.5), (x + w + 4, by - h + 2)]))
    else:
        rf = c.mask(lambda d: d.rect((x - 1, by - h - 4, x + w + 1, by - h + 1)))
    c.stitch(rf, ROOF if roof != 'flat' else wall, angle=0, tw=1.6, L=6, seed=seed + 1, shadow=0.3, gap=0.15)
    door = c.mask(lambda d: d.rect((x + w * 0.3, by - 11, x + w * 0.3 + 6, by)))
    c.paint(door, hexc('#4a2e22'))
    if w > 28:
        win = c.mask(lambda d: d.rect((x + w * 0.62, by - h + 6, x + w * 0.62 + 6, by - h + 12)))
        c.paint(win, hexc(TAL_BLUE[1]))
    allm = np.clip(body + rf, 0, 1)
    c.outline(allm, 0.8, '#2a1e1a', seed=seed + 2)


def chapel(c, x, by, seed=900):
    nave = c.mask(lambda d: d.rect((x + 18, by - 40, x + 74, by)))
    c.stitch(nave, STUCCO, angle=90, tw=2.0, L=10, seed=seed, shadow=0.4)
    rf = c.mask(lambda d: d.poly([(x + 15, by - 38), (x + 46, by - 56), (x + 77, by - 38)]))
    c.stitch(rf, ROOF, angle=0, tw=1.6, L=6, seed=seed + 1)
    tower = c.mask(lambda d: d.rect((x, by - 86, x + 22, by)))
    c.stitch(tower, ['#e2c98f', '#d8bc80'], angle=90, tw=1.8, L=10, seed=seed + 2, shadow=0.4)
    belfry = c.mask(lambda d: d.poly(ogive(x + 5, x + 17, by - 58, by - 76)))
    c.paint(belfry, hexc(WINDOW[0]))
    dome = c.mask(lambda d: d.chord((x - 1, by - 100, x + 23, by - 74), 180, 360))
    c.stitch(dome, TAL_YELLOW + TAL_BLUE[:1], angle=90, tw=1.4, L=5, seed=seed + 3)
    cross = c.mask(lambda d: (d.rect((x + 10, by - 110, x + 12, by - 98)), d.rect((x + 7, by - 107, x + 15, by - 105))))
    c.paint(cross, hexc('#2a2222'))
    door = c.mask(lambda d: d.poly(ogive(x + 40, x + 52, by, by - 20)))
    c.paint(door, hexc('#4a2e22'))
    c.outline(np.clip(nave + rf + tower + dome, 0, 1), 0.8, '#2a1e1a', seed=seed + 4)


def sanctuary(c, cx, by, seed=1000):
    """Neo-Gothic sanctuary inspired by the reference photo (grey stone, cream trim,
    rose windows, pointed arches, central spire)."""
    parts = []

    def st(m, cols, ang=90, tw=2.0, L=10, s=0, sh=0.0):
        c.stitch(m, cols, angle=ang, tw=tw, L=L, seed=seed + s, shadow=sh)
        parts.append(m)

    # main body + corner towers
    body = c.mask(lambda d: d.rect((cx - 112, by - 212, cx + 112, by)))
    st(body, STONE, s=1, sh=0.5)
    for k, x0 in enumerate((cx - 124, cx + 104)):
        t = c.mask(lambda d, x0=x0: d.rect((x0, by - 246, x0 + 20, by)))
        st(t, STONE_DARK + STONE[:1], s=2 + k)
        p = c.mask(lambda d, x0=x0: d.poly([(x0 - 1, by - 246), (x0 + 10, by - 282), (x0 + 21, by - 246)]))
        st(p, STONE_TRIM, ang=0, tw=1.4, L=6, s=4 + k)
    # central tower + spire + flanking pinnacles
    tower = c.mask(lambda d: d.rect((cx - 34, by - 296, cx + 34, by - 200)))
    st(tower, STONE, s=6, sh=0.4)
    spire = c.mask(lambda d: d.poly([(cx - 30, by - 296), (cx, by - 404), (cx + 30, by - 296)]))
    st(spire, STONE_DARK, s=7, sh=0.3)
    spire_trim = c.mask(lambda d: (d.line([(cx - 30, by - 296), (cx, by - 404)], 1.6),
                                   d.line([(cx + 30, by - 296), (cx, by - 404)], 1.6),
                                   d.line([(cx, by - 404), (cx, by - 296)], 1.2)))
    c.paint(spire_trim, hexc(STONE_TRIM[0]))
    crs = c.mask(lambda d: (d.rect((cx - 1, by - 418, cx + 1, by - 402)), d.rect((cx - 5, by - 413, cx + 5, by - 411))))
    c.paint(crs, hexc(STONE_TRIM[2]))
    for k, x0 in enumerate((cx - 42, cx + 30)):
        p = c.mask(lambda d, x0=x0: d.poly([(x0, by - 290), (x0 + 6, by - 330), (x0 + 12, by - 290)]))
        st(p, STONE_TRIM, ang=0, tw=1.3, L=6, s=8 + k)
    # roofline pinnacles
    for i, x in enumerate(range(cx - 100, cx + 104, 18)):
        if abs(x - cx) < 40:
            continue
        p = c.mask(lambda d, x=x: d.poly([(x - 4, by - 210), (x, by - 230), (x + 4, by - 210)]))
        c.paint(p, hexc(STONE_TRIM[1]))
    # cream trim bands and pilasters
    trims = c.mask(lambda d: (d.rect((cx - 112, by - 214, cx + 112, by - 207)),
                              d.rect((cx - 112, by - 144, cx + 112, by - 139)),
                              d.rect((cx - 112, by - 74, cx + 112, by - 69)),
                              d.rect((cx - 36, by - 296, cx + 36, by - 291)),
                              [d.rect((x - 2, by - 212, x + 2, by)) for x in (cx - 38, cx + 38)]))
    c.stitch(trims, STONE_TRIM, angle=0, tw=1.4, L=7, seed=seed + 12)
    # clock on the tower
    ck = c.mask(lambda d: d.ellipse((cx - 14, by - 266, cx + 14, by - 238)))
    c.stitch(ck, STONE_TRIM, angle=0, tw=1.3, L=5, seed=seed + 13)
    ckc = c.mask(lambda d: d.ellipse((cx - 9, by - 261, cx + 9, by - 243)))
    c.paint(ckc, hexc('#3a3540'))
    hands = c.mask(lambda d: (d.line([(cx, by - 252), (cx, by - 259)], 1.2), d.line([(cx, by - 252), (cx + 5, by - 250)], 1.2)))
    c.paint(hands, hexc(STONE_TRIM[0]))
    # rose windows
    for k, x in enumerate((cx - 74, cx + 74)):
        y = by - 178
        disk = c.mask(lambda d, x=x, y=y: d.ellipse((x - 24, y - 24, x + 24, y + 24)))
        c.stitch(disk, WINDOW, angle=0, tw=1.4, L=5, seed=seed + 20 + k)
        ringm = disk - c.mask(lambda d, x=x, y=y: d.ellipse((x - 20, y - 20, x + 20, y + 20)))
        c.paint(np.clip(ringm, 0, 1), hexc(STONE_TRIM[0]))
        spokes = c.mask(lambda d, x=x, y=y: [d.line([(x, y), (x + 20 * np.cos(a), y + 20 * np.sin(a))], 1.4)
                                            for a in np.linspace(0, 2 * np.pi, 12, endpoint=False)])
        c.paint(spokes, hexc(STONE_TRIM[1]))
        petals = c.mask(lambda d, x=x, y=y: [d.ellipse((x + 13 * np.cos(a) - 3, y + 13 * np.sin(a) - 3,
                                                         x + 13 * np.cos(a) + 3, y + 13 * np.sin(a) + 3))
                                            for a in np.linspace(0, 2 * np.pi, 12, endpoint=False) + 0.26])
        c.paint(petals * 0.9, hexc('#6a4a8a' if k == 0 else '#8a3a3a'))
        hub = c.mask(lambda d, x=x, y=y: d.ellipse((x - 5, y - 5, x + 5, y + 5)))
        c.paint(hub, hexc(STONE_TRIM[0]))
    # central tall window
    cw = c.mask(lambda d: d.poly(ogive(cx - 18, cx + 18, by - 80, by - 196)))
    c.stitch(cw, WINDOW, angle=90, tw=1.4, L=6, seed=seed + 30)
    c.outline(cw, 1.4, STONE_TRIM[0], seed=seed + 31, tw=1.2, L=3)
    mul = c.mask(lambda d: (d.rect((cx - 1, by - 180, cx + 1, by - 80)), d.rect((cx - 18, by - 140, cx + 18, by - 138))))
    c.paint(mul, hexc(STONE_TRIM[1]))
    # gallery of small pointed windows
    for i, x in enumerate(list(range(cx - 104, cx - 42, 15)) + list(range(cx + 46, cx + 108, 15))):
        w = c.mask(lambda d, x=x: d.poly(ogive(x, x + 10, by - 84, by - 128)))
        c.paint(w, hexc(WINDOW[1]))
        c.outline(w, 1.0, STONE_TRIM[0], seed=seed + 40 + i, tw=1.0, L=3)
    # portals
    for i, (x0, x1, top) in enumerate(((cx - 26, cx + 26, by - 66), (cx - 92, cx - 56, by - 52), (cx + 56, cx + 92, by - 52))):
        surround = c.mask(lambda d, x0=x0, x1=x1, top=top: d.poly(ogive(x0 - 5, x1 + 5, by, top - 8)))
        c.stitch(surround, STONE_TRIM, angle=0, tw=1.3, L=6, seed=seed + 60 + i)
        door = c.mask(lambda d, x0=x0, x1=x1, top=top: d.poly(ogive(x0, x1, by, top)))
        c.stitch(door, ['#6a3a24', '#7a4428'], angle=90, tw=1.4, L=8, seed=seed + 70 + i)
        c.outline(door, 0.8, OUTLINE, seed=seed + 80 + i)
    allm = np.clip(sum(parts), 0, 1)
    c.outline(allm, 1.0, '#1e1a24', seed=seed + 90)


def cypress(c, x, by, h, seed):
    m = c.mask(lambda d: d.poly(lens((x, by), (x, by - h), h * 0.24)))
    c.stitch(m, GREEN_DARK, angle=90, tw=1.8, L=9, seed=seed, shadow=0.35)
    hl = c.mask(lambda d: d.poly(lens((x - 2, by - 4), (x - 1, by - h + 8), h * 0.09)))
    c.stitch(hl, GREEN_MID, angle=90, tw=1.4, L=8, seed=seed + 1)
    c.outline(m, 0.7, '#18221a', seed=seed + 2)


def bg_mid():
    W, H = 2560, 720
    c = Canvas(W, H, period=True)
    r = periodic_ridge([(0, 430), (200, 372), (400, 330), (590, 380), (780, 300), (960, 250), (1130, 330),
                        (1290, 410), (1430, 440), (1600, 430), (1780, 350), (1960, 285), (2160, 345),
                        (2360, 395)], W, seed=8)
    hill = c.mask(lambda d: d.poly(ridge_poly(r, H, W)))
    lit, shd = facet_masks(c, hill, r, lean=0.5)
    c.stitch(lit, GREEN_LIT, angle=58, tw=3.0, L=18, seed=1, shadow=0.25, t=lambda x, y: (y - 250) / 300.0)
    c.stitch(shd, GREEN_MID, angle=122, tw=3.0, L=18, seed=2)
    rim = np.clip(hill - np.roll(hill, 3 * SS, axis=0), 0, 1)
    c.stitch(rim, ['#b5a85a', '#c4b46a'], angle=0, tw=1.4, L=9, seed=3)

    # patchwork fields following the contour (classic embroidered-landscape look)
    rng = np.random.default_rng(21)
    field_cols = [['#a39a4a', '#b0a552'], ['#8a9a42', '#7d8f3e'], ['#b8954a', '#a8873f'], ['#6f8538', '#7a8e3c'],
                  ['#c2a85a', '#b39a4a']]
    x = 0
    i = 0
    while x < W:
        w = rng.uniform(110, 230)
        if 1300 < x < 1650:  # keep the gorge around the sanctuary darker / unfarmed
            x += w
            continue
        o1 = rng.uniform(40, 70)
        o2 = o1 + rng.uniform(26, 44)
        xs = np.arange(x, x + w, 4)
        top = [(xx, r[int(xx) % W] + o1) for xx in xs]
        bot = [(xx, r[int(xx) % W] + o2) for xx in xs[::-1]]
        m = c.mask(lambda d, pts=top + bot: d.poly(pts))
        cols = field_cols[i % len(field_cols)]
        c.stitch(m, cols, angle=float(rng.choice([0, 30, -30, 80, 100])), tw=2.6, L=14, seed=40 + i)
        c.outline(m, 0.7, '#3a4a26', seed=60 + i)
        # tree row along the lower field edge
        for k, xx in enumerate(np.arange(x + 8, x + w - 6, 14)):
            yy = r[int(xx) % W] + o2 + 2
            t = c.mask(lambda d, xx=xx, yy=yy: d.ellipse((xx - 5, yy - 6, xx + 5, yy + 3)))
            c.stitch(t, GREEN_DARK, angle=90, tw=1.4, L=5, seed=80 + i * 7 + k)
        x += w + rng.uniform(30, 90)
        i += 1

    # darker gorge / cliff behind the sanctuary
    cliff = c.mask(lambda d: d.poly([(1300, 720), (1310, 470), (1350, 430), (1400, 420), (1500, 425),
                                     (1560, 415), (1620, 440), (1660, 520), (1680, 720)]))
    c.stitch(cliff, ['#5a5a4a', '#66634f', '#4f4f42'], angle=100, tw=2.6, L=12, seed=90, shadow=0.3)
    c.outline(cliff, 0.8, '#2a2a22', seed=91)

    # village (left) and second village (right)
    rng = np.random.default_rng(5)
    for j, (vx, vy) in enumerate([(250, 520), (420, 505), (640, 520), (1960, 500), (2200, 512), (2420, 525)]):
        for k in range(3):
            hx = vx + k * 48 + rng.uniform(-6, 6)
            hy = vy + rng.uniform(-14, 18)
            house(c, hx, hy, rng.uniform(28, 44), rng.uniform(20, 30), seed=300 + j * 10 + k,
                  roof=['shed', 'gable', 'flat'][(j + k) % 3])
    chapel(c, 540, 505)
    for k, (x, y, h) in enumerate([(230, 528, 60), (395, 512, 70), (612, 520, 54), (720, 530, 64), (1930, 505, 66),
                                   (2160, 515, 58), (2400, 528, 70), (1250, 540, 76), (1700, 535, 72)]):
        cypress(c, x, y, h, seed=600 + k * 3)

    sanctuary(c, 1470, 590)

    # foreground band of the mid layer (rounded canopy line)
    band_r = periodic_ridge([(0, 560), (300, 548), (700, 566), (1100, 552), (1470, 585), (1800, 552), (2200, 566)],
                            W, seed=12, noise=((37, 5), (83, 3)), smooth=10)
    band = c.mask(lambda d: d.poly(ridge_poly(band_r, H, W)))
    c.stitch(band, GREEN_DARK, angle=80, tw=3.0, L=16, seed=700, shadow=0.35)
    c.outline(band, 0.8, '#18221a', seed=701)
    haze(c, '#5a4068', 0.30)
    return c.image()


# ------------------------------------------------------------ near layer
BUSH_SETS = [(GREEN_DARK, GREEN_MID), (['#3a4a2a', '#42532e', '#36452a'], ['#5f6f3a', '#6a7a40']),
             (['#2a3d32', '#30463a', '#283a30'], ['#4a6a4e', '#527456'])]


def tree_canopy(c, blobs, seed, cols=None, hl=None):
    allm = np.zeros((c.H, c.W), np.float32)
    for i, (x, y, rr) in enumerate(blobs):
        cc, hh = (cols, hl) if cols is not None else BUSH_SETS[(i * 7 + seed) % 3]
        m = c.mask(lambda d, x=x, y=y, rr=rr: d.ellipse((x - rr, y - rr * 0.9, x + rr, y + rr)))
        c.stitch(m, cc, angle=60 + 30 * (i % 3), tw=2.4, L=12, seed=seed + i, shadow=0.35)
        h = c.mask(lambda d, x=x, y=y, rr=rr: d.ellipse((x - rr * 0.8, y - rr * 0.85, x + rr * 0.35, y + rr * 0.2)))
        c.stitch(h * m, hh, angle=60 + 30 * (i % 3), tw=2.0, L=10, seed=seed + 50 + i)
        allm = np.maximum(allm, m)
    c.outline(allm, 0.8, '#141c14', seed=seed + 99)
    return allm


def organ_cactus(c, x, by, h, seed):
    cols = [(x, h), (x - 12, h * 0.72), (x + 12, h * 0.8), (x + 23, h * 0.5)]
    allm = np.zeros((c.H, c.W), np.float32)
    for i, (cx, ch) in enumerate(cols):
        m = c.mask(lambda d, cx=cx, ch=ch: d.rrect((cx - 6, by - ch, cx + 6, by), 6))
        c.stitch(m, NOPAL, angle=90, tw=1.8, L=12, seed=seed + i, shadow=0.35)
        rib = c.mask(lambda d, cx=cx, ch=ch: (d.rect((cx - 2.6, by - ch + 5, cx - 1.6, by)), d.rect((cx + 1.6, by - ch + 5, cx + 2.6, by))))
        c.paint(rib * 0.8, hexc('#3f5f2a'))
        allm = np.maximum(allm, m)
    c.outline(allm, 0.9, '#1a2a16', seed=seed + 9)


def small_agave(c, x, by, s, seed):
    allm = np.zeros((c.H, c.W), np.float32)
    for i, ang in enumerate((-165, -135, -112, -90, -68, -45, -15)):
        a = np.deg2rad(ang)
        ln = s * (0.7 if i in (0, 6) else 1.0)
        tip = (x + ln * np.cos(a), by + ln * np.sin(a))
        m = c.mask(lambda d, tip=tip: d.poly(lens((x, by), tip, s * 0.28)))
        c.stitch(m, AGAVE, angle=ang, tw=1.5, L=8, seed=seed + i)
        allm = np.maximum(allm, m)
    c.outline(allm, 0.7, '#1e3432', seed=seed + 9)


def jacaranda(c, x, by, seed):
    trunk = c.mask(lambda d: (d.poly([(x - 7, by), (x - 3, by - 70), (x + 3, by - 70), (x + 7, by)]),
                              d.line([(x, by - 60), (x - 30, by - 104)], 4), d.line([(x, by - 66), (x + 34, by - 108)], 4),
                              d.line([(x, by - 70), (x + 4, by - 126)], 3.5)))
    c.stitch(trunk, ['#4a3426', '#5a4030'], angle=90, tw=1.6, L=8, seed=seed)
    c.outline(trunk, 0.7, OUTLINE, seed=seed + 1)
    rng = np.random.default_rng(seed)
    blobs = [(x + rng.uniform(-62, 62), by - 118 + rng.uniform(-30, 22), rng.uniform(16, 26)) for _ in range(11)]
    tree_canopy(c, blobs, seed + 10, cols=['#7a5aa5', '#8a6ab5', '#6a4a95'], hl=['#a58ad0', '#b49ad8'])


def aqueduct(c, x0, x1, top=430):
    allm = np.zeros((c.H, c.W), np.float32)
    deck = c.mask(lambda d: d.rect((x0, top, x1, 720)))
    span, pier = 84, 26
    n = int((x1 - x0 - pier) // (span + pier))
    openings = np.zeros_like(deck)
    for i in range(n):
        ax = x0 + pier + i * (span + pier)
        o = c.mask(lambda d, ax=ax: (d.rect((ax, top + 82, ax + span, 721)),
                                     d.ellipse((ax, top + 40, ax + span, top + 124))))
        openings = np.maximum(openings, o)
    body = np.clip(deck - openings, 0, 1)
    c.stitch(body, ['#7d736c', '#8a7f77', '#6e655f'], angle=0, tw=2.6, L=14, seed=1500, shadow=0.0)
    # brick course lines
    for k, y in enumerate(range(top + 14, 720, 14)):
        ln = c.mask(lambda d, y=y: d.rect((x0, y, x1, y + 1)))
        c.paint(ln * body * 0.5, hexc('#4f4742'))
    # voussoir rings
    for i in range(n):
        ax = x0 + pier + i * (span + pier)
        ring = c.mask(lambda d, ax=ax: d.ellipse((ax - 6, top + 34, ax + span + 6, top + 130))) - \
            c.mask(lambda d, ax=ax: d.ellipse((ax, top + 40, ax + span, top + 124)))
        ring = np.clip(ring, 0, 1) * c.mask(lambda d: d.rect((x0, 0, x1, top + 82)))
        c.stitch(ring, STONE_TRIM, angle=90, tw=1.6, L=5, seed=1510 + i)
    # parapet and finials (like the bridge in the reference photo)
    par = c.mask(lambda d: d.rect((x0 - 4, top - 10, x1 + 4, top + 4)))
    c.stitch(par, STONE_TRIM, angle=0, tw=1.8, L=10, seed=1550, shadow=0.4)
    for i, x in enumerate(np.linspace(x0 + 10, x1 - 10, n + 1)):
        f = c.mask(lambda d, x=x: (d.rect((x - 4, top - 22, x + 4, top - 10)), d.ellipse((x - 5, top - 32, x + 5, top - 20))))
        c.stitch(f, STUCCO, angle=90, tw=1.4, L=5, seed=1560 + i)
        c.outline(f, 0.7, '#3a3236', seed=1580 + i)
    allm = np.clip(body + par, 0, 1)
    c.outline(allm, 1.0, '#2a2226', seed=1599)
    # alpha: openings are see-through
    return allm


def bg_near():
    W, H = 2560, 720
    c = Canvas(W, H, period=True)
    aqueduct(c, 160, 960, top=430)
    jacaranda(c, 1440, 600, seed=1700)
    jacaranda(c, 2330, 604, seed=1750)
    # agave field patch
    fieldm = c.mask(lambda d: d.poly([(1560, 600), (1600, 548), (2220, 544), (2280, 600)]))
    c.stitch(fieldm, ['#9a7a4a', '#8a6e42', '#a8864f'], angle=0, tw=2.4, L=14, seed=1800)
    c.outline(fieldm, 0.8, '#3a2a1a', seed=1801)
    for row, (y, s, step) in enumerate(((556, 11, 30), (572, 14, 34), (590, 18, 40))):
        for k, x in enumerate(np.arange(1610 + row * 8, 2230, step)):
            small_agave(c, x, y, s, seed=1900 + row * 100 + k * 3)
    for k, (x, h) in enumerate([(1350, 120), (1520, 96), (2470, 130), (90, 104)]):
        organ_cactus(c, x, 606, h, seed=2100 + k * 10)
    # foliage band (always fills below the ground line so pits show greenery)
    rng = np.random.default_rng(31)
    blobs = []
    x = -40
    while x < W + 40:
        rr = rng.uniform(18, 38)
        in_field = 1540 < x < 2300
        y = (612 if in_field else 586) + rng.uniform(-10, 12)
        blobs.append((x, y, rr))
        x += rr * rng.uniform(0.8, 1.25)
    base = c.mask(lambda d: d.rect((-10, 612, W + 10, H)))
    c.stitch(base, GREEN_DEEP, angle=0, tw=2.6, L=14, seed=2200)
    tree_canopy(c, blobs, 2300)
    haze(c, '#3a2c4a', 0.40)
    return c.image()


# ---------------------------------------------------------- fg overlay
def fg_overlay():
    """Front-most layer (drawn over the player). Plants live in the lower 100px
    only, so they never hide the walkable ground line."""
    W, H = 1280, 128
    c = Canvas(W, H, period=True)
    rng = np.random.default_rng(77)
    allm = np.zeros((c.H, c.W), np.float32)
    clumps = [80, 330, 520, 760, 1010, 1180]
    for j, cx in enumerate(clumps):
        kind = j % 3
        for i in range(9 if kind != 2 else 14):
            if kind == 0:  # agave silhouette
                ang = -170 + i * 20
                ln = rng.uniform(55, 85) * (0.7 if i in (0, 8) else 1)
                w = 18
            elif kind == 1:  # broad leaves
                ang = rng.uniform(-150, -30)
                ln = rng.uniform(50, 80)
                w = 26
            else:  # grass
                ang = rng.uniform(-120, -60)
                ln = rng.uniform(50, 95)
                w = 8
            base = (cx + rng.uniform(-24, 24), H + 4)
            tip = (base[0] + ln * np.cos(np.deg2rad(ang)), base[1] + ln * np.sin(np.deg2rad(ang)))
            tip = (tip[0], max(tip[1], 28))
            m = c.mask(lambda d, base=base, tip=tip, w=w, i=i: d.poly(lens(base, tip, w, bend=0.06 * (1 if i % 2 else -1))))
            c.stitch(m, ['#1d2a22', '#22322a', '#2a3a2e'], angle=ang, tw=2.2, L=12, seed=3000 + j * 20 + i)
            edge = np.clip(m - np.roll(m, 3 * SS, axis=1), 0, 1)
            c.paint(edge * 0.6, hexc('#3d5440'))
            allm = np.maximum(allm, m)
        if False:
            for k in range(3):
                fx, fy = cx + rng.uniform(-30, 30), rng.uniform(52, 78)
                sprites.flower(c, fx, fy, 8, 3500 + j * 10 + k, cols=(['#c9761a', '#b8691a'], ['#d89a2a'], ['#8a4a12']))
                allm = np.maximum(allm, c.mask(lambda d, fx=fx, fy=fy: d.ellipse((fx - 9, fy - 9, fx + 9, fy + 9))))
    c.outline(allm, 1.0, '#0e1410', seed=3999)
    c.a = np.where(allm > 0.01, np.maximum(c.a, allm), 0)
    return c.image()


# ------------------------------------------------------- arena backdrop
def arena_backdrop():
    """1280x592, sits directly on the arena floor (bottom edge = ground line)."""
    W, H = 1280, 592
    c = Canvas(W, H)
    allm = np.zeros((c.H, c.W), np.float32)
    # bell towers (Mexican baroque) at both sides
    for k, x0 in enumerate((40, W - 150)):
        tw_ = 110
        base = c.mask(lambda d, x0=x0: d.rect((x0, 210, x0 + tw_, H)))
        c.stitch(base, ['#e2c98f', '#d8bc80', '#ccae72'], angle=90, tw=2.4, L=14, seed=4000 + k, shadow=0.0)
        bel = c.mask(lambda d, x0=x0: d.rect((x0 + 14, 120, x0 + tw_ - 14, 214)))
        c.stitch(bel, ['#e9d29a', '#dcc184'], angle=90, tw=2.2, L=12, seed=4010 + k)
        op = c.mask(lambda d, x0=x0: d.poly(ogive(x0 + 32, x0 + tw_ - 32, 204, 136, spring=170)))
        c.paint(op, hexc('#2a2232'))
        bell = c.mask(lambda d, x0=x0: d.poly([(x0 + 44, 196), (x0 + 47, 172), (x0 + 55, 164), (x0 + 63, 172),
                                               (x0 + 66, 196)]))
        c.stitch(bell, GOLD, angle=90, tw=1.6, L=8, seed=4020 + k)
        cor = c.mask(lambda d, x0=x0: (d.rect((x0 - 6, 204, x0 + tw_ + 6, 216)), d.rect((x0 + 8, 114, x0 + tw_ - 8, 124))))
        c.stitch(cor, STUCCO, angle=0, tw=1.6, L=9, seed=4030 + k)
        dome = c.mask(lambda d, x0=x0: d.chord((x0 + 16, 64, x0 + tw_ - 16, 176), 180, 360))
        c.stitch(dome, TAL_YELLOW, angle=90, tw=1.6, L=6, seed=4040 + k)
        for j, a in enumerate(np.linspace(0.15, 0.85, 5)):
            xr = x0 + 16 + a * (tw_ - 32)
            rib = c.mask(lambda d, xr=xr, x0=x0: d.line([(x0 + tw_ / 2, 64), (xr, 120)], 2.4))
            c.paint(rib * dome, hexc(TAL_BLUE[0]))
        lant = c.mask(lambda d, x0=x0: (d.rect((x0 + 49, 50, x0 + 61, 70)), d.ellipse((x0 + 47, 40, x0 + 63, 56))))
        c.stitch(lant, STUCCO, angle=90, tw=1.2, L=5, seed=4050 + k)
        crs = c.mask(lambda d, x0=x0: (d.rect((x0 + 54, 18, x0 + 56, 42)), d.rect((x0 + 49, 25, x0 + 61, 28))))
        c.paint(crs, hexc('#2a2222'))
        for j, y in enumerate((260, 340)):
            w_ = c.mask(lambda d, x0=x0, y=y: d.poly(ogive(x0 + 42, x0 + 68, y + 40, y)))
            c.paint(w_, hexc('#2a2232'))
        allm = np.maximum(allm, np.clip(base + bel + dome + lant + cor, 0, 1))
    c.outline(allm, 1.0, OUTLINE, seed=4090)

    # central church dome behind the wall
    dm = c.mask(lambda d: d.chord((500, 228, 780, 470), 180, 360))
    drum = c.mask(lambda d: d.rect((516, 330, 764, 420)))
    c.stitch(drum, ['#e2c98f', '#d8bc80'], angle=90, tw=2.4, L=14, seed=4100)
    for i, x in enumerate(range(536, 760, 40)):
        w_ = c.mask(lambda d, x=x: d.poly(ogive(x, x + 18, 400, 352)))
        c.paint(w_, hexc('#2a2232'))
    dome_m = dm * (1 - c.mask(lambda d: d.rect((0, 349, W, H))))
    c.stitch(dome_m, TAL_YELLOW, angle=90, tw=1.8, L=6, seed=4110)
    for i, a in enumerate(np.linspace(0.12, 0.88, 8)):
        x = 500 + a * 280
        rib = c.mask(lambda d, x=x: d.line([(640, 230), (x, 349)], 3))
        c.paint(rib * dome_m, hexc(TAL_BLUE[0]))
    lan = c.mask(lambda d: (d.rect((624, 196, 656, 232)), d.chord((620, 176, 660, 212), 180, 360)))
    c.stitch(lan, STUCCO, angle=90, tw=1.4, L=6, seed=4120)
    crs = c.mask(lambda d: (d.rect((639, 150, 641, 178)), d.rect((633, 158, 647, 161))))
    c.paint(crs, hexc('#2a2222'))
    c.outline(np.clip(dome_m + drum + lan, 0, 1), 1.0, OUTLINE, seed=4130)

    # plaza wall with portales (arcade) and almenas (merlons)
    wall = c.mask(lambda d: d.rect((0, 404, W, H)))
    arches = c.mask(lambda d: [d.poly(ogive(x, x + 64, 520, 440, spring=470)) for x in range(18, W, 92)])
    c.stitch(np.clip(wall - arches, 0, 1), ADOBE, angle=0, tw=2.6, L=14, seed=4200, shadow=0.0)
    c.stitch(arches, ['#3a2420', '#43291f'], angle=90, tw=2.0, L=10, seed=4201)
    glow = c.mask(lambda d: d.rect((0, 492, W, 520)))
    c.stitch(glow * arches, ['#5a3424', '#62392a'], angle=0, tw=1.6, L=8, seed=4202)
    trim = np.clip(c.mask(lambda d: [d.poly(ogive(x - 5, x + 69, 520, 434, spring=470)) for x in range(18, W, 92)]) - arches, 0, 1) \
        * (1 - c.mask(lambda d: d.rect((0, 520, W, H))))
    c.stitch(trim, STUCCO, angle=0, tw=1.6, L=8, seed=4203)
    fr = c.mask(lambda d: d.rect((0, 404, W, 420)))
    c.stitch(fr, ['#a8452e', '#983c28'], angle=0, tw=1.8, L=10, seed=4204)
    dia = c.mask(lambda d: [d.poly([(x, 406), (x + 6, 412), (x, 418), (x - 6, 412)]) for x in range(12, W, 24)])
    c.stitch(dia, ['#d9b25a', '#cfa64e'], angle=45, tw=1.2, L=4, seed=4205)
    merl = c.mask(lambda d: [d.poly([(x, 404), (x, 392), (x + 10, 380), (x + 20, 392), (x + 20, 404)]) for x in range(6, W, 46)])
    c.stitch(merl, STUCCO, angle=90, tw=1.6, L=8, seed=4210)
    wall_all = np.clip(wall + merl, 0, 1)
    c.outline(wall_all, 1.0, OUTLINE, seed=4220)

    # ring barrier (barrera) - darker and without a highlight rail so it reads as
    # background, not as a ledge you can jump on
    bar = c.mask(lambda d: d.rect((0, 528, W, H)))
    c.stitch(bar, ['#7a2018', '#6e1c15', '#86261c'], angle=90, tw=2.4, L=12, seed=4300, shadow=0.0)
    for i, x in enumerate(range(0, W + 1, 80)):
        post = c.mask(lambda d, x=x: d.rect((x - 5, 528, x + 5, H)))
        c.stitch(post, ['#5a4632', '#4e3c2a'], angle=90, tw=1.6, L=10, seed=4310 + i)
    band = c.mask(lambda d: d.rect((0, 552, W, 558)))
    c.stitch(band, ['#a8862a', '#9a7a24'], angle=0, tw=1.4, L=8, seed=4350)
    c.outline(bar, 1.0, OUTLINE, seed=4360)
    allm = np.clip(allm + dome_m + drum + lan + wall_all + bar, 0, 1)
    c.a = np.where(allm > 0.01, np.maximum(c.a * (allm > 0.01), allm), 0)
    haze(c, '#6a4a6a', 0.08)
    img = c.image()
    # papel picado strings between the towers + lanterns
    pp = sprites.papel_picado()
    for x, y in ((128, 150), (640, 150)):
        img.alpha_composite(pp, (x, y))
    lp = sprites.lamp_post()
    for x in (196, 1036):
        img.alpha_composite(lp, (x, H - 192 - 64 + 64 - 0))
    return img
