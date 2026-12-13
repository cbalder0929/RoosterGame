"""Level 1 layout -> Content/Levels/level1.json + preview renders.

Coordinates are world pixels. Screen/virtual resolution is 1280x720, the
level is exactly one screen tall, ground line is y=592, tiles are 64px.
Every object's (x, y) is its TOP-LEFT corner.
"""
import json, os, sys
import numpy as np
from PIL import Image, ImageDraw

ROOT = sys.argv[1] if len(sys.argv) > 1 else '/home/claude/RoosterLevel'
T, GY, VW, VH = 64, 592, 1280, 720
ARENA_X, ARENA_W = 9216, 1280
LEVEL_W = ARENA_X + ARENA_W

MAN = json.load(open(os.path.join(ROOT, 'asset_manifest.json')))['assets']


def size(n):
    return MAN[n]['width'], MAN[n]['height']


ground = []  # {x, width, top, style}
platforms = []  # {type, x, y}
obstacles = []  # {type, x, y}
decor = []  # {type, x, y, layer}


def G(x0, x1, top=GY, style='grass'):
    ground.append(dict(x=x0, width=x1 - x0, top=top, style=style))


def P(kind, x, y):
    platforms.append(dict(type=kind, x=x, y=y))


def O(kind, x, top=GY):
    """Obstacle standing on a surface whose top is `top`."""
    w, h = size(kind)
    obstacles.append(dict(type=kind, x=x, y=top - h))


def O_at(kind, x, y):
    obstacles.append(dict(type=kind, x=x, y=y))


def D(kind, x, top=GY, layer='back', y=None):
    w, h = size(kind)
    decor.append(dict(type=kind, x=x, y=(top - h) if y is None else y, layer=layer))


# ---------------------------------------------------------------- A. start (safe, teaches jumping)
G(0, 1792)
D('lamp_post', 136); D('lamp_post', 664)
D('papel_picado', 160, y=402)
D('talavera_pot', 232); D('cempasuchil', 330); D('olla', 470); D('grass_tuft', 560)
D('agave_plant', 760); D('grass_tuft', 1010); D('cempasuchil', 1250); D('grass_tuft', 1500)
P('platform_stone_3', 896, 464)          # optional first hop (rise 128)
O('crate', 1152)                          # first obstacle: hop on / over

# ---------------------------------------------------------------- B. intro (small gaps, first hazards)
# gap 1792-1920 (2 tiles)
G(1920, 2304)
O('spikes_maguey', 2112)
D('cempasuchil', 1960); D('grass_tuft', 2200)
G(2304, 2560, top=GY - 64)                # one-step ledge
P('platform_wood_2', 2368, 384)           # one-way bonus perch
G(2560, 2752)
O('nopal', 2624)
D('agave_plant', 2400, top=GY - 64)
# gap 2752-2944 (3 tiles) with an optional stepping stone
P('platform_stone_2', 2784, 480)

# ---------------------------------------------------------------- C. middle (stacking, timing, mixes)
G(2944, 3840)
O('crate', 3072)
O('pillar', 3136)                         # crate (top 528) -> pillar (top 464)
O('spikes_maguey', 3328); O('spikes_maguey', 3392)
P('platform_talavera_3', 3488, 448)      # bottom at 480: walkable underneath
O('nopal', 3712)
D('lamp_post', 3000); D('cempasuchil', 3540); D('grass_tuft', 3620)
# gap 3840-4032 (3 tiles), one-way plank helps
P('platform_wood_2', 3872, 464)
G(4032, 4224)
G(4224, 4416, top=GY - 64)
G(4416, 4544, top=GY - 128)               # staircase up
G(4544, 4672)
D('talavera_pot', 4090); D('grass_tuft', 4600)
# gap 4672-4928 (4 tiles) -> need the floating stone
P('platform_stone_2', 4736, 496)
G(4928, 5504)
O('spikes_maguey', 5120); O('spikes_maguey', 5184); O('spikes_maguey', 5248)
P('platform_wood_3', 5088, 464)           # one-way plank over the spike bed (no head bonks)
D('agave_plant', 4960); D('cempasuchil', 5330)
# gap 5504-5696 (3 tiles)
G(5696, 6400)
O('pillar', 5888)
O('crate', 6080); O_at('crate', 6080, GY - 128)   # stacked crates (top 464)
P('platform_talavera_4', 6240, 368)       # high route: shortcut into the pit chain
D('olla', 5760); D('grass_tuft', 6000); D('lamp_post', 6300)

# ---------------------------------------------------------------- D. hard (long pit, platform chain)
# pit 6400-7552
P('platform_stone_2', 6528, 496)
P('platform_wood_2', 6784, 416)
P('platform_stone_3', 7040, 464)
O_at('spikes_maguey', 7168, 464 - 32)     # spikes on the right third: land left, jump fast
P('platform_wood_2', 7360, 384)
G(7552, 8384)
O('spikes_maguey', 7680); O('spikes_maguey', 7744)
O('nopal', 7968)                          # 160px run-up after the spikes
O('spikes_maguey', 8128); O('spikes_maguey', 8192); O('spikes_maguey', 8256)
P('platform_stone_5', 8064, 480)          # bridge over the last spike bed (hop up, cross, drop)
D('cempasuchil', 7580); D('grass_tuft', 8010)
# gap 8384-8640 (4 tiles)
P('platform_wood_2', 8448, 448)

# ---------------------------------------------------------------- E. approach + arena
G(8640, ARENA_X)
O('pillar', 8768)
D('cempasuchil', 8660); D('talavera_pot', 8840); D('lamp_post', 8904)
D('arena_gate', ARENA_X - 256)            # walk-through archway right before the arena
G(ARENA_X, LEVEL_W, style='arena')

level = dict(
    name='Level 1 - El Camino al Palenque',
    width=LEVEL_W, height=VH, tileSize=T, groundY=GY,
    spawn=dict(x=96, y=GY),
    killY=VH + 160,
    parallax=[dict(textures=['bg_far'], factor=0.10, y=0),
              dict(textures=['bg_mid_0', 'bg_mid_1'], factor=0.30, y=0),
              dict(textures=['bg_near_0', 'bg_near_1'], factor=0.55, y=0)],
    foreground=dict(textures=['fg_overlay'], factor=1.20, y=GY),
    arena=dict(x=ARENA_X, width=ARENA_W, backdrop='arena_backdrop', triggerX=ARENA_X + 96),
    ground=ground, platforms=platforms, obstacles=obstacles, decor=decor,
)


# ---------------------------------------------------------------- column model (mirrors Level.cs)
def column_tops():
    cols = [None] * (LEVEL_W // T)
    style = [None] * (LEVEL_W // T)
    for g in ground:
        for cx in range(g['x'] // T, (g['x'] + g['width']) // T):
            cols[cx] = g['top']
            style[cx] = g['style']
    return cols, style


def tile_for(cols, style, ci, y):
    top = cols[ci]
    lt = cols[ci - 1] if ci > 0 else top
    rt = cols[ci + 1] if ci + 1 < len(cols) else top
    is_top = (y == top)
    v = (ci * 7 + (y // T) * 13) % 3
    if style[ci] == 'arena':
        return 'arena_top' if is_top else f'arena_fill_{v}'
    left_exp = (lt is None) or (y < lt)
    right_exp = (rt is None) or (y < rt)
    if is_top:
        return 'ground_top_left' if left_exp else 'ground_top_right' if right_exp else f'ground_top_{v}'
    return 'ground_fill_left' if left_exp else 'ground_fill_right' if right_exp else f'ground_fill_{v}'


def load(n):
    if n not in _cache:
        _cache[n] = Image.open(os.path.join(ROOT, 'Content', MAN[n]['asset'] + '.png')).convert('RGBA')
    return _cache[n]


def render_world(img, camx, with_bg=True, parallax=True, rooster=None):
    """Draw the scene as the game would with camera at camx (img = view)."""
    W = img.size[0]
    if with_bg:
        for layer in level['parallax']:
            draw_strip(img, [load(t) for t in layer['textures']], camx * (layer['factor'] if parallax else 1.0),
                       layer['y'])
    ab = load('arena_backdrop')
    paste(img, ab, ARENA_X - camx, GY - ab.size[1])
    for d in decor:
        if d['layer'] == 'back':
            paste(img, load(d['type']), d['x'] - camx, d['y'])
    cols, style = column_tops()
    for ci, top in enumerate(cols):
        if top is None:
            continue
        x = ci * T - camx
        if x < -T or x > W:
            continue
        for y in range(top, VH, T):
            paste(img, load(tile_for(cols, style, ci, y)), x, y)
    for p in platforms:
        paste(img, load(p['type']), p['x'] - camx, p['y'])
    for o in obstacles:
        paste(img, load(o['type']), o['x'] - camx, o['y'])
    if rooster is not None:
        r, rx = rooster
        paste(img, r, rx - camx, GY - r.size[1] + 4)
    for d in decor:
        if d['layer'] == 'front':
            paste(img, load(d['type']), d['x'] - camx, d['y'])
    fgl = level['foreground']
    draw_strip(img, [load(t) for t in fgl['textures']], camx * (fgl['factor'] if parallax else 1.0), fgl['y'])


def draw_strip(img, texs, scroll, y):
    """Same algorithm as ParallaxLayer.Draw in C#."""
    strip_w = sum(t.size[0] for t in texs)
    start = int(np.floor(scroll)) % strip_w
    sx = -start
    while sx < img.size[0]:
        for t in texs:
            if sx + t.size[0] > 0 and sx < img.size[0]:
                paste(img, t, sx, y)
            sx += t.size[0]


_cache = {}


def paste(img, tex, x, y):
    x, y = int(x), int(y)
    W, H = img.size
    w, h = tex.size
    if x >= W or y >= H or x + w <= 0 or y + h <= 0:
        return
    cx0, cy0 = max(0, -x), max(0, -y)
    cx1, cy1 = min(w, W - x), min(h, H - y)
    img.alpha_composite(tex.crop((cx0, cy0, cx1, cy1)), (x + cx0, y + cy0))


def collision_rects():
    """Same merge rules as Level.cs: contiguous ground columns with equal top -> one rect."""
    cols, _ = column_tops()
    solids, ones, haz = [], [], []
    ci = 0
    while ci < len(cols):
        if cols[ci] is None:
            ci += 1
            continue
        start = ci
        while ci + 1 < len(cols) and cols[ci + 1] == cols[start]:
            ci += 1
        solids.append((start * T, cols[start], (ci - start + 1) * T, VH - cols[start]))
        ci += 1
    for p in platforms:
        w, h = size(p['type'])
        (ones if MAN[p['type']]['collision'] == 'oneway' else solids).append((p['x'], p['y'], w, h))
    for o in obstacles:
        hb = MAN[o['type']]['hitbox']
        r = (o['x'] + hb[0], o['y'] + hb[1], hb[2], hb[3])
        (haz if MAN[o['type']]['collision'] == 'hazard' else solids).append(r)
    return solids, ones, haz


def main():
    os.makedirs(os.path.join(ROOT, 'Content', 'Levels'), exist_ok=True)
    with open(os.path.join(ROOT, 'Content', 'Levels', 'level1.json'), 'w') as f:
        json.dump(level, f, indent=2)
    prev = os.path.join(ROOT, 'Preview')
    os.makedirs(prev, exist_ok=True)

    # 1. overview strip (no parallax, so it reads as a map)
    full = Image.new('RGBA', (LEVEL_W, VH), (0, 0, 0, 255))
    render_world(full, 0, parallax=False)
    full.save('/tmp/level_full.png')
    ov = full.resize((LEVEL_W // 4, VH // 4), Image.LANCZOS)
    # 2. collision debug overlay
    dbg = full.copy()
    dr = ImageDraw.Draw(dbg, 'RGBA')
    solids, ones, haz = collision_rects()
    for (x, y, w, h) in solids:
        dr.rectangle([x, y, x + w - 1, y + h - 1], outline=(40, 255, 90, 255), width=4, fill=(40, 255, 90, 50))
    for (x, y, w, h) in ones:
        dr.rectangle([x, y, x + w - 1, y + h - 1], outline=(60, 170, 255, 255), width=4, fill=(60, 170, 255, 60))
    for (x, y, w, h) in haz:
        dr.rectangle([x, y, x + w - 1, y + h - 1], outline=(255, 50, 50, 255), width=4, fill=(255, 50, 50, 80))
    dr.rectangle([ARENA_X, 0, LEVEL_W - 1, VH - 1], outline=(255, 220, 0, 255), width=6)
    dr.line([(ARENA_X + 96, 0), (ARENA_X + 96, VH)], fill=(255, 220, 0, 255), width=4)
    dbgs = dbg.resize((LEVEL_W // 4, VH // 4), Image.LANCZOS)
    # stack both into one image, split into two rows for readability
    half = (LEVEL_W // 4) // 2 + 8
    sheet = Image.new('RGBA', (half, (VH // 4) * 4 + 30), (20, 16, 24, 255))
    sheet.paste(ov.crop((0, 0, half, VH // 4)), (0, 0))
    sheet.paste(ov.crop((half - 16, 0, half * 2 - 16, VH // 4)), (0, VH // 4 + 6))
    sheet.paste(dbgs.crop((0, 0, half, VH // 4)), (0, 2 * (VH // 4) + 18))
    sheet.paste(dbgs.crop((half - 16, 0, half * 2 - 16, VH // 4)), (0, 3 * (VH // 4) + 24))
    sheet.convert('RGB').save(os.path.join(prev, 'level_overview.png'))

    # 3. in-game screens with parallax + rooster for scale
    rooster = None
    rp = '/mnt/user-data/uploads/0ac1b1ba-image.png'
    if os.path.exists(rp):
        r = Image.open(rp).convert('RGBA')
        h = 104
        rooster = r.resize((int(r.size[0] * h / r.size[1]), h), Image.LANCZOS)
    for name, camx, rx in (('screen_start', 0, 300), ('screen_middle', 4580, 4950), ('screen_hard', 6380, 7590),
                           ('screen_arena', ARENA_X, ARENA_X + 220)):
        img = Image.new('RGBA', (VW, VH), (0, 0, 0, 255))
        render_world(img, camx, rooster=(rooster, rx) if rooster else None)
        img.convert('RGB').save(os.path.join(prev, f'{name}.png'))
    print('platforms', len(platforms), 'obstacles', len(obstacles), 'decor', len(decor),
          'solids', len(solids), 'oneway', len(ones), 'hazards', len(haz))


if __name__ == '__main__':
    main()
