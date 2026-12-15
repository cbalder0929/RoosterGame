# Review Rubric: El Camino al Palenque (Vertical Slice)

This review is based on running the game and reading all of the source in `Source/`. The game was built from
source (.NET 8, MonoGame 3.8.5.1; it builds with 0 warnings and 0 errors). It was then played under a virtual
display with simulated keyboard input, going through main menu → level → tutorial → training vase → battle →
defeat → rematch → pause → restart. Winning by hand with scripted keypresses did not work (the rival AI won every
time, see below), so the victory path was checked with a headless test harness that drives `BattleScene`
directly.

| Main menu | Tutorial | Training vase |
|---|---|---|
| ![Main menu](images/main-menu.jpg) | ![Tutorial](images/tutorial.jpg) | ![Training vase](images/training-vase.jpg) |
| **Battle** | **Defeat / result menu** | **Pause** |
| ![Battle](images/battle.jpg) | ![Defeat](images/defeat.jpg) | ![Pause](images/pause.jpg) |

---

## Win / Lose / Restart

**Does the game have all the required states? Can it restart?** Yes.

| State | Where it is in the code | Checked |
|---|---|---|
| Title / main menu | `ExampleGame.Screen.MainMenu`, `_mainMenu` | Played |
| Controls screen | `_controlsMenu` | Code |
| Playing (level) | `Screen.Level`, `UpdateLevel` | Played |
| Paused (level and battle) | `_levelPause`, `_battlePause` overlays | Played |
| Playing (battle) | `Screen.Battle`, `BattleScene.Phase` Intro → Fight → KO → Over | Played |
| **Win** | `OnBattleFinished(true)` → "VICTORY!" result menu | Harness: 50/50 wins with a good strategy |
| **Lose** | `OnBattleFinished(false)` → "DEFEAT" result menu | Played: 4 defeats; an idle player loses in about 19 s |
| Restart | Rematch, Restart Fight, Restart Level, Back to Level, Main Menu | Played: Rematch and Restart Level |
| Quit | Quit on the main menu and both pause menus | Code |

Notes:

- Every state change goes through `FadeTo(...)`, so changes are smooth and input is ignored mid-fade.
- Restarting resets everything that matters: `Respawn()` resets the arena lock, both vases, the player and the
  camera, and `BattleScene.Start()` resets both fighters, the AI, particles and text.
- The level itself has no lose state. A hazard or pit sends you back to the spawn point with no lives or
  timer, so the only real loss is in the battle. That is a reasonable choice for a short game, but it means the
  platforming has no stakes.
- Minor issue: **S** is both "block" in the fight and "down" in menus. A key that is already held is ignored when
  the menu opens, but if you keep tapping S after the result menu appears, the cursor moves away from REMATCH
  (seen in play: it ended up on MAIN MENU).

## Replay

**What is the replay value? What makes you want to play again?**

- **The fight is hard enough to bring you back.** Mashing peck or a fixed kick-and-block pattern lost every time,
  though one attempt got the rival down to 16/100. That "so close" feeling is what makes you press Rematch.
- **There is a skill to learn.** The kick has a visible golden wind-up. Blocking when you see it and punishing
  with your own kick is the intended skill. The harness shows that a player who does this perfectly wins every
  time (50/50). The skill is there to learn and it pays off.
- **The win/loss counter** ("WINS 0 LOSSES 4") gives a small personal goal for the session.
- **Two ways in**: a quick route (training vase) and the full road (end vase), plus **Fight Now** from the menu.

What limits replay:

- One level, one rival and one difficulty. Once you learn "block the glint, then kick", the AI has no answer: it
  never feints, grabs or punishes a block.
- There is nothing to unlock and no saved record (the counter resets when you close the game), no timer or score
  on the platforming road, and no sound.
- Ideas that would add replay cheaply: a best time for the road, rival tiers (faster wind-ups, feints), a best-of-3
  rounds format (the `Round` counter already exists), and a saved win record.

## Separation of Concerns

**How well is the code separated?** Good at the folder and namespace level, weaker inside the main class.

```text
Code/
  World/   (RoosterGame.World)   level data, loading, collision, physics, camera, parallax, vase
  Battle/  (RoosterGame.Battle)  battle scene, fighter, attack data, rival AI
  UI/      (RoosterGame.UI)      input, menus, bitmap font, tutorial HUD
  ExampleGame.cs                 the Game subclass that wires it all together
```

What works well:

- **Data is separate from code.** The level layout is `Content/Levels/level1.json`, read into plain
  `LevelData` classes. Moving a platform means editing JSON, not C#.
- **The asset catalog is generated.** `EnvironmentCatalog.cs` is generated from `asset_manifest.json` by
  `Tools/gen_code.py`, so sizes and hitboxes come from one source of truth.
- **Collision and physics don't depend on rendering.** The `Level(LevelData)` constructor builds collision with no
  textures ("handy for unit tests"), and `PlatformerPhysics` is a pure static function.
- **The battle is one self-contained scene.** `BattleScene` owns its fighters, AI, particles and HUD, and reports
  the result through an event (`Finished`), so it knows nothing about menus.
- **Input is abstracted for fighters.** `Fighter.Update` takes a `FighterInput` struct, so the player (keyboard)
  and the rival (`RivalAI.Think`) drive the same class. This is the best design decision in the codebase.

What is weaker:

- **`ExampleGame` (665 lines) does too much.** It is the screen state machine, the menu wiring, the *level
  player controller* (movement, attacks, animation, drawing), the vase logic (placement, prompts) and the
  letterbox renderer. The level player is not its own class, unlike the battle `Fighter`.
- **Update and draw are mixed in every class** (normal for MonoGame, but it means no class can be tested without
  thinking about drawing).
- **Screen size is hard-coded in several places**: `1280`, `720` and `640` appear in `Menu`, `BattleScene` and
  `ExampleGame` instead of one shared constant.

## Single Responsibility Principle

**Within the code modules, how well is it broken up and documented?**

| Class | Responsibility | SRP rating |
|---|---|---|
| `Camera2D` | Follow, clamp, transform | ✅ One job |
| `ParallaxLayer` | Draw one repeating strip | ✅ |
| `PlatformerPhysics` | Move and collide a box | ✅ |
| `LevelData` | JSON shape | ✅ |
| `InputState` | Keyboard/mouse snapshot, pressed-this-frame | ✅ |
| `PixelFont` | 5×7 bitmap text | ✅ |
| `AttackSpec` / `HitResult` / `FighterInput` | Data | ✅ |
| `RivalAI` | Decide inputs | ✅ (but in `BattleScene.cs`, not its own file) |
| `Menu` | Menu input, layout and drawing, plus the shared panel style | ⚠️ The static `DrawPanel`/`DrawFrame` "theme" lives here and is used by the tutorial, battle HUD and vase prompt |
| `TutorialHud` | Tutorial steps and their drawing | ⚠️ OK |
| `Level` | Loading, collision building, arena trigger, tile choice, drawing | ⚠️ Several jobs, but they belong together |
| `BreakableVase` | State, shards, embers, glow, drawing | ⚠️ OK for a game object |
| `Fighter` | State machine, physics, animation, hit response, drawing | ⚠️ Big but focused on one thing |
| `BattleScene` | Round flow, hit resolution, particles, floating text, HUD, health bars | ⚠️ Particles and HUD could be split out |
| `ExampleGame` | Everything above, plus the level player | ❌ God class |

**Documentation:** classes have a short header comment that says what they do and how to call them (for example
`Level`'s draw order, `Camera2D`, `PlatformerPhysics`). Non-obvious public methods have `/// <summary>` comments.
Every tuning constant has an explanation (`JumpVelocity = -780f; // apex ~169 px`). The repo has a player README,
a technical `Source/README.md` and a README for each build. What's missing: no XML docs on most public members of
`Fighter`/`BattleScene`, and no architecture overview (now added in `Postmortem.md`).

**Duplication:** the level player and `Fighter` repeat the same attack timing, hitbox maths, poses, walk
animation and block-guard drawing. If you change how a peck looks in one, you must remember to change the other.

## GameComponents: Reducing and Managing Dependencies

**What are the game's dependencies, and how are they managed?**

External dependencies (all restored from NuGet, nothing to install by hand except the .NET SDK):

| Dependency | How it's managed |
|---|---|
| MonoGame.Framework.DesktopGL 3.8.5.1 | NuGet `PackageReference`, pinned version |
| MonoGame.Content.Builder.Task 3.8.5.1 | NuGet, and `Source/.config/dotnet-tools.json` pins the `mgcb` tool |
| .NET 8 runtime | `RollForward=Major` for development; *bundled* in the build (`--self-contained`) |
| SDL2 / OpenAL | Come with MonoGame DesktopGL, copied into the build |
| Python 3 + Pillow, NumPy, SciPy | Only for regenerating art; not needed to build or play |

Internal dependencies: **MonoGame `GameComponent`/`DrawableGameComponent` and `Game.Services` are not used.**
Instead:

- **Constructor/method injection.** Shared resources are created once in `ExampleGame.LoadContent` and passed
  in: `_battle.Load(Content, _rooster, _pixel, _soft, _font)`, `menu.Draw(sb, pixel, font)`,
  `PlatformerPhysics.Move(level, ...)`. Nothing reaches for globals, so dependencies are visible in each signature.
- **Events for upward communication.** `Level.ArenaEntered` and `BattleScene.Finished` (`Action<bool>`) let a child
  report back without knowing about `ExampleGame`. `Menu` items take `Action` callbacks.
- **Interfaces through data.** `FighterInput` decouples a fighter from *who* is controlling it.
- **Graceful fallback.** A missing rooster sprite draws a red box instead of crashing (only for that one asset).

How GameComponents *could* be used: `BattleScene`, the level screen and the menu screen are each a natural
`DrawableGameComponent` (or a small `IScreen` with `Update`/`Draw`), switched by enabling/disabling them. That
would replace the `switch (_screen)` in `Update`/`Draw`. `InputState`, the pixel texture and `PixelFont` could be
registered in `Game.Services` instead of being passed through every `Draw` call. This is the biggest structural
change I'd make next (see the Developer Log).

**Tests:** there are no unit test projects in the repository. Testing so far has been:

- `Tools/verify_level.py`: a brute-force reachability simulation that proves every jump in `level1.json` can
  be made with the game's physics constants.
- `Tools/qa.py`: an asset seam check for tiling textures.
- This review added a throwaway headless harness: `BattleScene` can be updated with no graphics device, because
  `Update` only needs an `InputState` whose `Keyboard` field can be set directly. Results: a block-on-wind-up,
  kick-in-range player won **50 of 50** fights; an idle player **always loses (in about 19 s)**. Collision
  (`new Level(LevelData)`), `PlatformerPhysics`, `RivalAI` and `Fighter` are all similarly testable without a
  window. Adding an xUnit project with these tests would be cheap.

## Summary scorecard

| Criterion | Rating | One-line reason |
|---|---|---|
| Win / Lose / Restart | **Strong** | Every state exists, is reachable, and restarts cleanly with fades |
| Replay | **Fair** | Hard rival plus a learnable telegraph, but one level, one rival and no saved progress |
| Separation of Concerns | **Good** | Clear World/Battle/UI split and data-driven level; `ExampleGame` is the weak spot |
| Single Responsibility | **Fair–Good** | Small classes are clean; `ExampleGame` is a god class; player/fighter code is duplicated |
| Dependencies / GameComponents | **Fair** | Clean injection and events; GameComponents/Services not used; no test project |
| Documentation | **Good** | READMEs and comments throughout; now a developer log and postmortem too |
