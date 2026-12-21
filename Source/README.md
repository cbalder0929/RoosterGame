# Rooster Level 1: "El Camino al Palenque" (MonoGame environment pack)

Embroidered-patch / vintage Mexican folk art environment for a 2D side-scroller.
Virtual resolution **1280×720**, tiles **64 px**, ground line **y = 592**, level **10,496 px** wide
(9,216 px of platforming + a 1,280 px fight arena).

```
Content/
  Content.mgcb                 <- all entries below, Reach profile, ready for MGCB
  Environment/Backgrounds/     <- parallax layers, foreground overlay, arena backdrop
  Environment/Tiles/           <- ground + arena floor tiles (seamless)
  Environment/Platforms/       <- floating platforms
  Environment/Obstacles/       <- hazards + solid blocks
  Environment/Decor/           <- non-colliding decoration
  Levels/level1.json           <- the level layout (copied, not compiled)
Code/
  World/*.cs                   <- Level, ParallaxLayer, Camera2D, PlatformerPhysics, catalog
  ExampleGame.cs               <- runnable demo with a controllable player
Preview/                       <- level overview (+ collision map) and in-game screens
Tools/                         <- Python generators (numpy, pillow, scipy) to re-render / edit
asset_manifest.json            <- sizes, collision type and hitbox of every PNG
```

## Run the included demo

If the demo has already been built, double-click `Run Game.cmd` in File Explorer.
This opens the game on your Windows desktop.

Install the .NET 8 SDK (or a newer SDK), then run these commands from this folder:

```powershell
dotnet restore
dotnet run --project RoosterLevel.csproj
```

The project automatically restores the pinned MonoGame content builder, compiles the PNGs,
and copies `Levels/level1.json` into the output `Content` folder. To open the project in
Visual Studio, open `RoosterLevel.csproj` and press F5.

Controls: **A/D or Left/Right** to run, **Space/W/Up** to jump (hold for higher), **J** peck,
**K** spur kick, hold **S** to block, **F1** to toggle collision view, **R** to respawn, and **Esc** to
open the pause menu. A step-by-step "How to play" box (`Code/UI/TutorialHud.cs`) teaches these at the
start of the level; each step stays up until you have done what it asks.

The game opens on a main menu (Start, Fight Now, Controls, Quit). As soon as the how-to-play training
is finished, a glowing clay vase (`Code/World/BreakableVase.cs`) drops in just ahead of the rooster;
another one waits at the far right end of the level. Attack either one, and when it shatters
you enter the battle room (`Code/Battle/`) as **American Game Fowl** to fight **Malay Game Fowl**.
**J** peck (fast), **K** spur kick (slow, strong), hold **S** to block, **W** to jump. Both roosters have
health bars; the fight ends in a K.O. and a result menu (Rematch / Back to Level / Main Menu).
**Esc** during the fight opens a pause menu with the same options plus Resume and Restart Fight.

## Use the pack in another project (about 10 minutes)

1. Copy `Content/Environment/` and `Content/Levels/` into your project's `Content/` folder.
2. Add them to the pipeline, either way works:
   - **MGCB Editor:** open your `Content.mgcb`, right-click *Content* → *Add* → *Existing Folder* → pick
     `Environment`, then `Levels`. Select `level1.json` and set **Build Action = Copy**.
   - **Text editor:** paste everything under `#---- Content ----#` from the included `Content.mgcb`
     into yours.
3. Copy `Code/World/` (and `Code/ExampleGame.cs` if you want the demo) into your project.
4. To try it: in `Program.cs` use `using var game = new RoosterGame.ExampleGame(); game.Run();`
   Controls: **A/D or ←/→** run, **Space/W/↑** jump (hold for higher), **F1** collision view, **R** respawn.
5. Optional: add your rooster PNG to the pipeline as `rooster` and the demo draws it instead of a red box.

Using it in your own `Game1`:

```csharp
_level = Level.Load(Content);                       // reads Content/Levels/level1.json
_level.ArenaEntered += () => StartFight();          // fires once when the player walks in

// Update
var r = PlatformerPhysics.Move(_level, ref _pos, ref _vel, new Point(64, 96), dt);
_level.Update(PlatformerPhysics.Box(_pos, new Point(64, 96)));
_camera.Follow(playerCenter, _level, dt);           // locks onto the arena automatically

// Draw (each call does its own Begin/End)
_level.DrawBackground(_spriteBatch, _camera);
_level.DrawWorld(_spriteBatch, _camera);
_spriteBatch.Begin(transformMatrix: _camera.Transform); /* draw rooster */ _spriteBatch.End();
_level.DrawForeground(_spriteBatch, _camera);
```

## Draw order and parallax

| Order | Layer | Space | Factor |
|---|---|---|---|
| 1 | `bg_far` (sky, sun, distant mountains, opaque) | screen | 0.10 |
| 2 | 1280 px gap, then `bg_near_1` (trees and agave field) | screen | 0.55 |
| 3 | Back decor, ground tiles, platforms, obstacles | world | 1.0 |
| 4 | **player** | world | 1.0 |
| 5 | Front decor | world | 1.0 |
| 6 | `fg_overlay` at y = 592 (plants over the player) | screen | 1.20 |

The battle scene draws `bg_far` behind the arena floor. The original `arena_backdrop` is available for future use.

Wide layers are split into two 1280 px halves (draw `_0` then `_1`, repeat) so every texture fits
MonoGame's **Reach** profile (2048 px max) and WebGL/mobile.

## Rules that keep collision simple

- **PNG bounds = collision rectangle** for every ground tile, platform and solid block.
  Hazards use a smaller, forgiving hitbox (see table).
- **Readability by design:** walkable things have a dark outline, a bright cream/grass top edge, and use
  pink *cantera* stone or wood. Everything in the backgrounds is grey stone, hazier and lower contrast,
  so it never reads as a platform. Talavera tile tops only appear on walkable surfaces.
- `fg_overlay` plants stay below y = 616, so they never hide the rooster's feet.
- Wood platforms are **one-way** (jump up through them). Stone/talavera platforms are solid.
- Solid floating platforms sit at y ≤ 464, so a 96 px-tall hitbox can walk underneath.

## Physics the level was designed and tested for

Gravity 1800 px/s², jump velocity −780 px/s (apex ≈ 169 px ≈ 2.6 tiles), run 340 px/s
(run-jump ≈ 295 px ≈ 4.6 tiles), player hitbox 64×96. A brute-force search using the shipped
`PlatformerPhysics` confirms the arena is reachable from the spawn without touching a hazard.
If you change these numbers, run `Tools/verify_level.py` (or keep gaps ≤ 4 tiles and rises ≤ 2 tiles).

## Editing the level

Edit `Content/Levels/level1.json` directly (all positions are top-left, in pixels), or edit
`Tools/level.py` and run `python3 level.py <pack folder>` to rewrite the JSON and the previews together.
`ground` entries are `{x, width, top, style}`. Raise `top` by 64 to make ledges; edge tiles are picked
automatically. Re-render or recolor art with `python3 build_assets.py <pack folder>` then
`python3 gen_code.py <pack folder>` (regenerates `EnvironmentCatalog.cs` and `Content.mgcb`).

### Level 2 (`level2.json`)

Level 2's layout is code in `Tools/LevelGen/Level2Layout.cs`. From the repo root, run:

```
dotnet run --project Source/Tools/LevelGen -c Release -- --preview <folder>
```

This rewrites `Content/Levels/level2.json`, then checks the level with the game's own `Level` and
`PlatformerPhysics` code:

- the arena can be reached;
- every cempasuchil can be reached;
- each checkpoint stands on clear ground;
- a rider stays on every moving platform at 30, 60 and 144 fps.

It prints the time of a perfect run and, with `--preview`, saves an overview map and screenshots.
`-- --check level1.json` runs only the checks on another level file. Level 2 also uses these optional
JSON lists:

- `movingPlatforms`: `{type, x, y, toX, toY, period, phase}`. They are always one-way.
- `checkpoints`: `{x, y}`, the centre x and feet y under a lamp post.
- `collectibles`: `{x, y}`, the centre of a flower.

`tutorial: true` (level 1 only) runs the how-to-play boxes and the training vase.

## Assets

**Backgrounds**

| Asset | Size | Collision | Notes |
|---|---|---|---|
| `bg_far` | 1280×720 | — | parallax 0.1 |
| `bg_mid_0` | 1280×720 | — | parallax 0.3 |
| `bg_mid_1` | 1280×720 | — | parallax 0.3 |
| `bg_near_0` | 1280×720 | — | parallax 0.55 |
| `bg_near_1` | 1280×720 | — | parallax 0.55 |
| `fg_overlay` | 1280×128 | — | parallax 1.2 |
| `arena_backdrop` | 1280×592 | — | parallax 1.0 |

**Tiles**

| Asset | Size | Collision | Notes |
|---|---|---|---|
| `ground_top_0` | 64×64 | Solid |  |
| `ground_fill_0` | 64×64 | Solid |  |
| `ground_top_1` | 64×64 | Solid |  |
| `ground_fill_1` | 64×64 | Solid |  |
| `ground_top_2` | 64×64 | Solid |  |
| `ground_fill_2` | 64×64 | Solid |  |
| `ground_top_left` | 64×64 | Solid |  |
| `ground_top_right` | 64×64 | Solid |  |
| `ground_fill_left` | 64×64 | Solid |  |
| `ground_fill_right` | 64×64 | Solid |  |
| `arena_top` | 64×64 | Solid |  |
| `arena_fill_0` | 64×64 | Solid |  |
| `arena_fill_1` | 64×64 | Solid |  |
| `arena_fill_2` | 64×64 | Solid |  |

**Platforms**

| Asset | Size | Collision | Notes |
|---|---|---|---|
| `platform_stone_2` | 128×32 | Solid |  |
| `platform_stone_3` | 192×32 | Solid |  |
| `platform_stone_5` | 320×32 | Solid |  |
| `platform_wood_2` | 128×32 | One-way |  |
| `platform_wood_3` | 192×32 | One-way |  |
| `platform_talavera_3` | 192×32 | Solid |  |
| `platform_talavera_4` | 256×32 | Solid |  |

**Obstacles**

| Asset | Size | Collision | Notes |
|---|---|---|---|
| `spikes_maguey` | 64×32 | Hazard | hitbox 4,10,56×22 |
| `nopal` | 64×96 | Hazard | hitbox 10,8,44×88 |
| `crate` | 64×64 | Solid |  |
| `pillar` | 64×128 | Solid |  |

**Decor**

| Asset | Size | Collision | Notes |
|---|---|---|---|
| `cempasuchil` | 96×48 | — |  |
| `grass_tuft` | 64×32 | — |  |
| `agave_plant` | 128×96 | — |  |
| `papel_picado` | 512×96 | — |  |
| `talavera_pot` | 64×80 | — |  |
| `olla` | 64×64 | — |  |
| `lamp_post` | 48×192 | — |  |
| `arena_gate` | 256×416 | — |  |

Art note: the cathedral reference (Las Lajas Sanctuary) is in Colombia, so its Gothic silhouette is
kept for the background sanctuary while the rest of the world uses Mexican elements: adobe villages,
colonial bell towers with talavera domes, cantera stone, aqueduct, agave, nopal, organ cactus,
jacaranda, cempasúchil, and papel picado.
