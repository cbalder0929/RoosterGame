# Developer Log: El Camino al Palenque

A record of the design decisions, the reasons for them, open design questions, and the technical debt in the code
today. Dates come from the git history.

---

## Timeline

| Date | Milestone | What landed |
|---|---|---|
| 2026-11-26 | Level | Environment pack, `level1.json`, parallax, physics, camera, rooster walk cycle |
| 2026-11-28 | Battle | Battle room, `Fighter`, `RivalAI`, health bars, menus, fades |
| 2026-12-12 | POC `v0.1` | Repo reorganized into `Source/` + `Builds/`, self-contained Windows build |
| 2026-12-12 | Vertical Slice | How-to-play tutorial, attacks in the level, breakable glowing vases |
| 2026-12-13 | Merge | Vertical Slice merged to `master` (PR #2) |

---

## Design decisions

### D1. MonoGame (DesktopGL) instead of Unity
**Decision:** MonoGame 3.8 on .NET 8, DesktopGL backend.
**Why:** The game is small, 2D and mostly rectangles. MonoGame gives full control of the update loop and draw
order with no editor overhead, and DesktopGL is cross-platform. **Trade-off:** no scene editor, prefabs or
inspector, so everything (UI layout, menus, level preview) is done in code or by tools.

### D2. A fixed 1280×720 virtual resolution with letterboxing
**Decision:** Draw everything into a 1280×720 `RenderTarget2D`, then scale it to the window with black bars.
**Why:** Pixel positions in the level JSON, art and UI only need to be right at one size. The window can be
resized and the mouse is mapped back into virtual coordinates (`InputState.MouseVirtual`).

### D3. The level is data (JSON), and the asset catalog is generated
**Decision:** The layout lives in `Content/Levels/level1.json` (copied, not compiled). `EnvironmentCatalog.cs` and
`Content.mgcb` are generated from `asset_manifest.json`.
**Why:** It makes level edits safe and quick, and keeps sprite sizes and collision boxes in one place.
**Justification:** `Tools/verify_level.py` reads the same JSON and proves every jump can be made with the real
physics constants. That was only possible because the level is data.

### D4. Procedural "embroidery" art pipeline
**Decision:** Generate the environment art with Python (`Tools/engine.py`): shapes are filled with rows of
"thread" at supersampled resolution, then scaled down. Only the rooster is hand-made art.
**Why:** A consistent stitched look across about 40 assets without drawing each one by hand. Tiles can be made
seamless by construction. **Cost:** a second language and toolchain (Python, NumPy, SciPy, Pillow) in the repo.

### D5. Simple rectangle physics, tuned for feel
**Decision:** Axis-separated AABB collision (`PlatformerPhysics.Move`), with solid, one-way and hazard rectangles.
Coyote time 0.10 s, jump buffer 0.10 s, variable jump height (extra gravity when the button is released).
**Why:** Everything in the level is axis-aligned. These three "forgiveness" features matter more to how the jump
feels than precise physics. Neighbouring ground columns are merged into one rectangle to cut down the checks.

### D6. The battle is a separate room, not a fight in the level
**Decision:** Entering the arena (or breaking a vase) fades into `BattleScene`, a one-screen room with its own
floor and walls.
**Why:** A fighting game needs a flat, bounded stage and a fixed camera. Keeping it separate meant the fighter
code didn't need level collision, and the fight can be started on its own (**Fight Now**).

### D7. `FighterInput`: one fighter class for the player and the AI
**Decision:** `Fighter.Update(FighterInput ...)`. The keyboard fills the struct for the player and
`RivalAI.Think` fills it for the rival.
**Why:** Both roosters follow exactly the same rules (speeds, attack timings, hitstun). The AI can't cheat, and
balance changes affect both equally. It also means the AI could be swapped for a second human player later.

### D8. Peck / kick / block with readable telegraphs
**Decision:** Two attacks with clear trade-offs (peck: 0.10 s wind-up, 6 dmg; kick: 0.26 s wind-up with a gold
glint, 13 dmg, more reach and knockback). Block cuts damage to 20%, but only when facing the attacker.
Hit-stop, screen shake and feathers on every hit.
**Why:** Small, readable choices. The glint is there so the defender can learn to react to it.

### D9. A rival AI that reacts with chance, not perfect play
**Decision:** The AI closes distance, attacks on a cooldown (shorter as it gets hurt), blocks a player attack
with 45% chance, and backs off when too close.
**Why:** It feels like an opponent rather than a script, and gets harder as it loses ("desperation").

### D10. A bitmap font drawn with a 1×1 pixel
**Decision:** `PixelFont` stores 5×7 glyphs as strings and draws them with the white pixel texture.
**Why:** No `SpriteFont` asset or font license to worry about, and it fits the retro stitched look.
**Cost:** uppercase only, and a limited set of characters.

### D11. A tutorial in the level that waits for you
**Decision:** The Vertical Slice added a step-by-step panel (move → jump → attack → block). Each line only
completes when you actually do it (for example, 220 px of movement, or holding block for 0.35 s).
**Why:** POC playtesters only found the controls on the menu's Controls screen. Learning by doing is quicker
than reading.

### D12. Glowing vases as the way into the battle
**Decision:** A vase drops in just ahead of the player once the tutorial is done, and another waits at the end
of the road. Hitting either one breaks it into pieces cut from its own texture, then fades into the fight.
**Why:** It gives the level attacks a purpose, and it is a short route to the fight for players who only want the
battle. **Placement logic** (`FindTrainingVaseX`) searches for flat ground near the player that is clear of crates,
pits, hazards and the arena, so the vase never lands somewhere you can't reach.

### D13. Builds are committed to the repository
**Decision:** `Builds/POC` and `Builds/VerticalSlice` contain full self-contained Windows builds.
**Why:** Graders and playtesters can play without installing anything or compiling. (This is also debt, see T11.)

---

## Open design questions

These are questions I haven't fully answered yet.

1. **What should losing on the road mean?** Right now a hazard just sends you back to the spawn point. Should
   there be lives, checkpoints, or a timer? Or is a stress-free road the point, with the fight as the only test?
2. **Should the vase shortcut skip the level?** The training vase lets you fight without crossing the road.
   That's good for quick play, but it makes the level optional. Should the end-of-road path give a reward (more
   health, a special move)?
3. **How should the AI scale?** A perfect block-then-kick player beats the current AI 100% of the time (in a
   50-fight simulation). Should the rival feint, throw, or punish blocks? Should there be several rivals with
   different personalities?
4. **One round or best of three?** `BattleScene.Round` already counts rematches. A proper match format might
   feel more like a real fighting game.
5. **How should the theme be presented?** The game is built around a traditional village palenque. The
   folk-art, cartoon framing (feathers, no blood) is deliberate. Is that the right
   tone for all audiences, and should the store text say so?
6. **Gamepad support:** fighting games feel better on a pad. Is it worth adding before the Final build?
7. **Audio:** what does an "embroidered" soundscape sound like? Marimba, guitarrón, crowd noise?

---

## Technical debt

We all do bad things sometimes. This is the list, roughly from biggest to smallest.

### Architecture

- **T1. `ExampleGame` is a god class (665 lines).** It holds the screen state machine, menu wiring, the whole
  level player (movement, jump, attacks, animation, drawing), vase placement and prompts, and the letterbox
  rendering. The name `ExampleGame` is left over from the environment pack's demo.
  *Fix:* split it into `PlayerController`, `LevelScreen`, `BattleScreen` and `MenuScreen` (or GameComponents),
  and rename the game class to something like `PalenqueGame`.
- **T2. The level player and `Fighter` duplicate code.** Attack timing, hitbox maths, attack/block poses, the
  walk animation and the guard drawing exist twice. *Fix:* a shared `RoosterBody`/`RoosterRenderer` that both use.
- **T3. MonoGame `GameComponent`s and `Game.Services` aren't used.** Screens are an `enum` plus a `switch` in
  both `Update` and `Draw`. Shared resources (`_pixel`, `_soft`, `PixelFont`) are passed into almost every
  `Draw` call by hand.
- **T4. Constants are duplicated or hard-coded.** `1280`, `720` and `640` are hard-coded in `Menu`,
  `BattleScene` and `ExampleGame`. Gravity is defined twice (`ExampleGame` and `Fighter`) and the jump velocity
  is different in each (−780 vs −700); that is intended, but not documented as such.
- **T5. `RivalAI`, `Particle` and `FloatingText` live inside `BattleScene.cs`.** One class per file would make
  them easier to find.

### Bugs and polish found in the review

- **T6. The S and W keys do two things (minor).** S blocks and W jumps in the battle, and they also mean
  "down" and "up" in menus. `OpenOverlay` calls `input.Consume()`, so a key that is already held is safe. But a
  player still tapping block in a panic when the result menu appears moves the cursor off REMATCH. *Fix:* ignore
  menu input for about 0.3 s after an overlay opens.
- **T7. The knocked-out rooster sinks into the floor.** When knocked out, the sprite rotates 90° around its
  feet and is also moved down 10 px, so it is drawn partly below the floor line.
- **T8. The battle room has a black sky.** `arena_backdrop` has a transparent sky, and the battle scene draws
  no sky layer behind it (in the level, the arena sits in front of the parallax sky).
- **T9. The AI can be beaten by one strategy.** Blocking every wind-up and kicking in range wins 100% of
  simulated fights. The AI never punishes blocking, feints, or changes its timing.
- **T10. Fragile asset loading.** Only the rooster texture has a fallback. Any other missing asset crashes at
  load. The olla texture is loaded twice (cached by the `ContentManager`, so it is harmless).

### Repository and tooling

- **T11. About 186 MB of binary builds are committed to git** (`Builds/POC`, `Builds/VerticalSlice`, 93 MB each,
  mostly identical .NET runtime DLLs). Every future build adds more to the history. *Fix:* attach builds as
  zipped GitHub Release assets or use Git LFS, and keep only a README in `Builds/`.
- **T12. The Python tools hard-code a path.** `build_assets.py`, `gen_code.py`, `qa.py` and `level.py` default
  to `/home/claude/RoosterLevel` (four places). They work only when you pass the path as an argument.
- **T13. There is no automated test project.** `verify_level.py` covers level reachability, but there are no
  C# unit tests, even though physics, collision, `Fighter`, `RivalAI` and `BattleScene.Update` can all run without
  a graphics device (shown with a throwaway harness during the review).
- **T14. The repository layout doesn't match the course template** (`assets/`, `build/1POC`/`2VS`/`3Final`,
  `docs/`, `src/`). `docs/` exists now; `Source/` and `Builds/` have not been renamed yet.

### Missing features (scope debt)

- **T15.** No sound or music.
- **T16.** ~~No gamepad support.~~ Done: Xbox controller support in `Code/UI/InputState.cs`.
- **T17.** No saved progress; the win/loss record only lasts until the game closes.
- **T18.** One level and one rival.
- **T19.** The playable build is Windows x64 only, even though DesktopGL could target Linux and macOS.
