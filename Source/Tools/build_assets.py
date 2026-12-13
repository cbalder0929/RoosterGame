"""Render every environment PNG into the MonoGame Content folder + write manifest."""
import json, os, sys, time
import tiles, sprites, backgrounds

ROOT = sys.argv[1] if len(sys.argv) > 1 else '/home/claude/RoosterLevel'
CONTENT = os.path.join(ROOT, 'Content', 'Environment')

# name: (folder, builder, collision, hitbox(x,y,w,h) relative to sprite or None for full, notes)
A = {}


def add(folder, name, fn, collision='none', hitbox=None, parallax=None, notes='', split=1):
    A[name] = dict(folder=folder, fn=fn, collision=collision, hitbox=hitbox, parallax=parallax, notes=notes,
                   split=split)


add('Backgrounds', 'bg_far', backgrounds.bg_far, parallax=0.10, notes='Opaque sky + distant mountains. Tiles horizontally.')
add('Backgrounds', 'bg_mid', backgrounds.bg_mid, parallax=0.30, split=2,
    notes='Hills, villages, sanctuary. Transparent top. Draw _0 then _1, repeat.')
add('Backgrounds', 'bg_near', backgrounds.bg_near, parallax=0.55, split=2,
    notes='Aqueduct, trees, agave field. Transparent top. Draw _0 then _1, repeat.')
add('Backgrounds', 'fg_overlay', backgrounds.fg_overlay, parallax=1.20,
    notes='Draw LAST, over the player, with its top at y=592. Plants stay below y=616 so they never hide the walkable line.')
add('Backgrounds', 'arena_backdrop', backgrounds.arena_backdrop, parallax=1.0,
    notes='World-space. Draw at (arena.x, 0); bottom edge sits on the ground line.')

for v in range(3):
    add('Tiles', f'ground_top_{v}', lambda v=v: tiles.ground_top(variant=v), 'solid', notes='Walkable surface = top edge.')
    add('Tiles', f'ground_fill_{v}', lambda v=v: tiles.ground_fill(variant=v), 'solid')
add('Tiles', 'ground_top_left', lambda: tiles.ground_top('left'), 'solid')
add('Tiles', 'ground_top_right', lambda: tiles.ground_top('right'), 'solid')
add('Tiles', 'ground_fill_left', lambda: tiles.ground_fill('left'), 'solid')
add('Tiles', 'ground_fill_right', lambda: tiles.ground_fill('right'), 'solid')
add('Tiles', 'arena_top', tiles.arena_top, 'solid')
for v in range(3):
    add('Tiles', f'arena_fill_{v}', lambda v=v: tiles.arena_fill(v), 'solid')

for k in (2, 3, 5):
    add('Platforms', f'platform_stone_{k}', lambda k=k: tiles.platform_stone(k), 'solid')
for k in (2, 3):
    add('Platforms', f'platform_wood_{k}', lambda k=k: tiles.platform_wood(k), 'oneway',
        notes='Jump up through from below, land on top.')
for k in (3, 4):
    add('Platforms', f'platform_talavera_{k}', lambda k=k: tiles.platform_talavera(k), 'solid')

add('Obstacles', 'spikes_maguey', sprites.spikes_maguey, 'hazard', hitbox=[4, 10, 56, 22])
add('Obstacles', 'nopal', sprites.nopal, 'hazard', hitbox=[10, 8, 44, 88])
add('Obstacles', 'crate', sprites.crate, 'solid')
add('Obstacles', 'pillar', sprites.pillar, 'solid')

for n in ('cempasuchil', 'grass_tuft', 'agave_plant', 'papel_picado', 'talavera_pot', 'olla', 'lamp_post',
          'arena_gate'):
    add('Decor', n, getattr(sprites, n), 'none')


def main():
    t0 = time.time()
    manifest = {}
    only = set(sys.argv[2:])
    for name, a in A.items():
        d = os.path.join(CONTENT, a['folder'])
        os.makedirs(d, exist_ok=True)
        if only and name not in only:
            continue
        im = a['fn']()
        parts = [(name, im)]
        if a['split'] > 1:
            pw = im.size[0] // a['split']
            parts = [(f'{name}_{i}', im.crop((i * pw, 0, (i + 1) * pw, im.size[1]))) for i in range(a['split'])]
        for pname, pim in parts:
            pim.save(os.path.join(d, pname + '.png'), optimize=True)
            w, h = pim.size
            hb = a['hitbox'] if a['hitbox'] else ([0, 0, w, h] if a['collision'] != 'none' else None)
            manifest[pname] = dict(asset=f"Environment/{a['folder']}/{pname}", width=w, height=h,
                                   collision=a['collision'], hitbox=hb)
            if a['parallax'] is not None:
                manifest[pname]['parallax'] = a['parallax']
            if a['notes']:
                manifest[pname]['notes'] = a['notes']
            print(f'{pname:22s} {w}x{h}  {a["collision"]}  {time.time() - t0:.1f}s', flush=True)
    with open(os.path.join(ROOT, 'asset_manifest.json'), 'w') as f:
        json.dump(dict(tileSize=64, groundY=592, virtualResolution=[1280, 720], assets=manifest), f, indent=2)


if __name__ == '__main__':
    main()
