# Postmortem: El Camino al Palenque

Covers the project up to the Vertical Slice (merged to `master` 2026-12-13), looking ahead to the Final build.

---

## Class UML diagram

GitHub draws this Mermaid diagram as a picture (a static copy is in [images/class-uml.png](images/class-uml.png)). Fields and methods are trimmed to the important ones.

```mermaid
classDiagram
    direction LR

    class Game {
        <<MonoGame>>
        +LoadContent()
        +Update(GameTime)
        +Draw(GameTime)
    }

    class ExampleGame {
        -Screen _screen
        -Level _level
        -Camera2D _camera
        -BattleScene _battle
        -BreakableVase _vase
        -BreakableVase _trainingVase
        -TutorialHud _tutorial
        -Menu _overlay
        -InputState _input
        -Vector2 _pos, _vel
        -int _wins, _losses
        -FadeTo(Action)
        -StartBattle()
        -ReturnToLevel()
        -Respawn()
        -UpdateLevel(float)
        -OnBattleFinished(bool)
    }
    Game <|-- ExampleGame

    namespace World {
        class Level {
            +LevelData Data
            +List~Rectangle~ Solids
            +List~Rectangle~ OneWayPlatforms
            +List~Rectangle~ Hazards
            +bool ArenaLocked
            +event ArenaEntered
            +Load(ContentManager, string)$ Level
            +Update(Rectangle)
            +ResetArena()
            +DrawBackground()
            +DrawWorld()
            +DrawForeground()
        }
        class LevelData {
            +int Width, Height, GroundY, KillY
            +PointData Spawn
            +List~LayerData~ Parallax
            +ArenaData Arena
            +List~GroundData~ Ground
            +List~PlacedData~ Platforms, Obstacles, Decor
        }
        class PlatformerPhysics {
            <<static>>
            +Move(Level, ref pos, ref vel, size, dt)$ MoveResult
            +Box(pos, size)$ Rectangle
        }
        class MoveResult {
            <<struct>>
            +bool Grounded, HitWall, TouchedHazard, FellOut
        }
        class Camera2D {
            +Vector2 Position
            +Follow(Vector2, Level, float)
            +SnapTo(Vector2, Level)
            +Matrix Transform
        }
        class ParallaxLayer {
            +float Factor
            +Draw(SpriteBatch, float, int)
        }
        class EnvironmentCatalog {
            <<static, generated>>
            +Dictionary~string, AssetInfo~ Assets$
            +Get(string)$ AssetInfo
        }
        class BreakableVase {
            +bool Broken
            +float BrokenTime
            +TryHit(Rectangle, int) bool
            +PlaceAt(float, float)
            +Appear()
            +Update(float, float)
            +DrawGlow()
            +Draw()
        }
    }

    namespace Battle {
        class BattleScene {
            +Fighter Player
            +Fighter Rival
            +int Round
            +event Finished~bool~
            +Load(...)
            +Start()
            +Update(float, InputState)
            +Draw(SpriteBatch, float)
            -ResolveHit(Fighter, Fighter)
        }
        class Fighter {
            +float Health, MaxHealth
            +Vector2 Position, Velocity
            +AttackKind Attack
            +bool Blocking, IsKO, CanAct
            +Reset(...)
            +Update(FighterInput, ...)
            +TryGetHitbox(out Rectangle, out AttackSpec) bool
            +TakeHit(AttackSpec, int) HitResult
            +Draw(...)
        }
        class RivalAI {
            +Reset()
            +Think(Fighter me, Fighter foe, float, Random) FighterInput
        }
        class FighterInput {
            <<struct>>
            +float Move
            +bool Jump, Peck, Kick, Block
        }
        class AttackSpec {
            +float Windup, Active, Recover, Damage, Range, Knockback
            +AttackSpec Peck$
            +AttackSpec Kick$
        }
        class HitResult {
            <<struct>>
            +float Damage
            +bool Blocked, KnockedOut
        }
    }

    namespace UI {
        class InputState {
            +KeyboardState Keyboard
            +Point MouseVirtual
            +Update(Rectangle, int, int)
            +Down(params Keys[]) bool
            +Pressed(params Keys[]) bool
            +Consume()
        }
        class Menu {
            +string Title
            +List~string~ Body
            +Action OnBack
            +Add(string, Action) Menu
            +Update(InputState, float)
            +Draw(SpriteBatch, Texture2D, PixelFont)
            +DrawPanel(...)$
        }
        class TutorialHud {
            +bool Finished
            +Start()
            +Report(TutorialAction)
            +ReportMove(float)
            +ReportBlock(bool, float)
            +Draw(...)
        }
        class PixelFont {
            +Draw(...)
            +DrawCentered(...)
            +Measure(string, int) Vector2
        }
    }

    ExampleGame *-- Level
    ExampleGame *-- Camera2D
    ExampleGame *-- BattleScene
    ExampleGame *-- "2" BreakableVase
    ExampleGame *-- TutorialHud
    ExampleGame *-- "5" Menu
    ExampleGame *-- InputState
    ExampleGame *-- PixelFont
    ExampleGame ..> PlatformerPhysics : uses
    ExampleGame ..> AttackSpec : level attacks

    Level *-- LevelData
    Level *-- "many" ParallaxLayer
    Level ..> EnvironmentCatalog : looks up assets
    PlatformerPhysics ..> Level : reads collision
    PlatformerPhysics ..> MoveResult : returns
    Camera2D ..> Level : clamps to

    BattleScene *-- "2" Fighter
    BattleScene *-- RivalAI
    BattleScene ..> InputState : reads player
    RivalAI ..> FighterInput : produces
    Fighter ..> FighterInput : consumes
    Fighter ..> AttackSpec
    Fighter ..> HitResult : returns

    Menu ..> InputState
    Menu ..> PixelFont
    TutorialHud ..> PixelFont
    BattleScene ..> PixelFont
```

**Screen flow (state diagram).** Touching a hazard or falling into a pit sends you back to the spawn point and keeps you in `Level`. Static copy: [images/screen-flow.png](images/screen-flow.png).

```mermaid
stateDiagram-v2
    [*] --> MainMenu
    MainMenu --> Controls
    Controls --> MainMenu
    MainMenu --> Level : START
    MainMenu --> Battle : FIGHT NOW
    Level --> LevelPaused : Esc / P
    LevelPaused --> Level : Resume / Restart Level
    LevelPaused --> MainMenu
    Level --> Battle : break a glowing vase
    Battle --> BattlePaused : Esc / P
    BattlePaused --> Battle : Resume / Restart Fight
    BattlePaused --> Level : Back to Level
    BattlePaused --> MainMenu
    Battle --> Result : K.O.
    state Result {
        Victory
        Defeat
    }
    Result --> Battle : Rematch
    Result --> Level : Back to Level
    Result --> MainMenu
    MainMenu --> [*] : Quit
```

---

## What dependencies does the game have, and how did you handle them?

| Dependency | Kind | How it was handled |
|---|---|---|
| **MonoGame.Framework.DesktopGL 3.8.5.1** | Engine | NuGet package with a pinned version. DesktopGL (SDL2 + OpenGL) was chosen over WindowsDX so the same code runs on Windows, Linux and macOS. The game was built and played on Linux during this review with no changes. |
| **MonoGame.Content.Builder.Task** + `mgcb` tool | Build | NuGet, plus `Source/.config/dotnet-tools.json` pins the content builder, so `dotnet build` compiles the PNGs with no manual step. |
| **.NET 8** | Runtime | Development uses the SDK (`RollForward=Major` allows newer runtimes). Release builds are `--self-contained`, so players install nothing. |
| **SDL2, OpenAL Soft** | Native | Come with MonoGame and are copied into the build folder. |
| **System.Text.Json** | Library | Part of .NET; used to read `level1.json` into `LevelData`. |
| **Python 3, Pillow, NumPy, SciPy** | Tooling | Only needed to *regenerate* art and code (`Source/Tools/`). Their output (PNGs, `EnvironmentCatalog.cs`, `Content.mgcb`, `level1.json`) is committed, so building and playing don't need Python. |
| **Rooster sprite sheet** | Art | The one hand-made asset. `rooster_sheet.py` cuts it into a strip; the game falls back to a red box if it is missing. |

**Inside the code**, dependencies are kept visible. Shared objects are created once in `LoadContent` and passed
through constructors or method parameters, and children talk back through events (`Level.ArenaEntered`,
`BattleScene.Finished`) and `Action` callbacks (`Menu.Add`). No singletons and no static mutable state (apart from
read-only data like `AttackSpec.Peck`). MonoGame's `GameComponent` and `Services` were *not* used (see below).

---

## How did the class/component design work out? What would you change if you started over?

**What worked:**

- **`FighterInput` was the best decision.** Because the player and the AI fill the same struct, the AI follows
  the same rules as the player, and balance changes apply to both. It also makes `BattleScene` testable with
  no window. The review harness ran 50 fights in under a second.
- **The data-driven level** (`LevelData` + JSON + generated `EnvironmentCatalog`) meant level edits needed no
  code changes, and the reachability solver could check the real level.
- **Small, single-purpose world classes** (`Camera2D`, `ParallaxLayer`, `PlatformerPhysics`) needed no changes
  after the first milestone.
- **Events kept the battle separate.** `BattleScene` knows nothing about menus or the level.

**What didn't work as well:**

- **`ExampleGame` kept growing.** It started as the environment pack's demo class, and each milestone added to
  it: menus, then the battle wiring, then level attacks, the tutorial and vases. The level player never became its
  own class, so its code now duplicates `Fighter`.
- **Screens as an `enum` and `switch`.** That is fine with three screens, but every new screen touches
  `Update`, `Draw` and the menu wiring in the same file.

**If I started over:**

1. Make a **`Rooster` (or `RoosterBody`) class first**, used by both the level player and the battle fighters,
   with a `FighterInput`-style controller for each (keyboard, AI, or "level mode").
2. Make a **screen system** from day one: an `IScreen` interface (or `DrawableGameComponent`s) for `MenuScreen`,
   `LevelScreen` and `BattleScreen`, plus a `ScreenManager` that handles fades and overlays.
3. Put shared resources (pixel texture, soft circle, `PixelFont`, `InputState`) in **`Game.Services`**, or a small
   `GameContext`, instead of passing them through every `Draw` call.
4. Add a **`GameConstants`** class (virtual resolution, gravity, colours) and an **xUnit test project** from the
   start.
5. Keep **builds out of git history** (GitHub Releases) from the first milestone.

---

## How reusable is the codebase? What percentage is game-specific, and what percentage is platform-specific?

Measured from the non-blank lines of C# (about 2,420 lines in 15 files):

| Group | Files | Lines | Share |
|---|---|---|---|
| **Reusable in any 2D MonoGame game** | `Camera2D`, `ParallaxLayer`, `PlatformerPhysics`, `Level`, `LevelData`, `InputState`, `Menu`, `PixelFont` | ~700 | **~29%** |
| **Specific to this game** | `ExampleGame`, `BattleScene` (+`RivalAI`), `Fighter`, `BreakableVase`, `TutorialHud`, `EnvironmentCatalog` (generated) | ~1,720 | **~71%** |

**Platform (MonoGame) dependence:** 13 of the 15 files reference `Microsoft.Xna.Framework`. Only `LevelData` and
`Program` are free of MonoGame. Much of that is just `Vector2`/`Rectangle`/`Color`, but about a third of all
lines are drawing (`SpriteBatch` calls and `Draw*` methods). A rough split:

- **~35% platform-specific** (rendering, content loading, `Game` lifecycle, keyboard and mouse reading). This
  would have to be rewritten to move to another engine.
- **~65% portable logic** (physics, collision, camera maths, AI, combat rules, tutorial steps, menu navigation,
  level data). It uses MonoGame's maths types but would port with small changes.

**Reuse rating: 6/10.** The world/physics/camera/parallax layer and the menu/font/input layer could be copied into
another MonoGame platformer as they are (the level format is generic apart from the `Arena` block). The combat
system is reusable in principle (`Fighter` + `AttackSpec` + `FighterInput`), but it is mixed with
rooster-specific drawing.

---

## How maintainable is the code? Is it easy to add more enemies, pickups, weapons, levels, etc.?

| To add… | Difficulty | Why |
|---|---|---|
| **A new attack** | 🟢 Easy | Add an `AttackSpec` (timings, damage, reach, knockback), a value to `AttackKind`, a key in `ReadPlayer`, and a pose in `Fighter.Draw`. Hit detection, blocking and knockback already work for any spec. Note the level player copies this logic (T2). |
| **A new rival** | 🟢–🟡 Easy-ish | `new Fighter("NAME", tint)` and an `RivalAI` with different numbers. For a really different behaviour, `RivalAI` should become an interface (`IFighterBrain`). Different art needs a sprite parameter, because all fighters share one sheet. |
| **New level obstacles or decor** | 🟢 Easy | Draw it with the Python tools (or drop in a PNG), add it to `asset_manifest.json`, run `gen_code.py`, and place it in the JSON. Collision type and hitbox come from the manifest. |
| **A new level** | 🟡 Medium | The format supports it (`Level.Load(content, path)`), but `ExampleGame` holds a single `_level`, the spawn and return positions are constants (`ReturnX = 9000`), and there is no level-select or "next level" flow. |
| **Enemies in the level** | 🟠 Harder | There are no in-level enemies or entity list. You would have to add an entity system, or reuse `Fighter` with `PlatformerPhysics`. |
| **Pickups** | 🟡 Medium | `BreakableVase` is close to a pickup (hit test, effects, "used" state), so a `Pickup` class could follow its pattern. But again there is no entity list, and each object is a field in `ExampleGame`. |
| **A new screen or menu** | 🟡 Medium | Menus are quick to build (`new Menu("TITLE").Add("ITEM", action)`). A new screen means editing the `Screen` enum and both `switch` statements in `ExampleGame`. |
| **Sound** | 🟡 Medium | There is no audio layer yet, but the hit events (`ResolveHit`, `TryHit`, `Respawn`) are obvious places to call it. |

**Overall maintainability: 6.5/10.** The code is small, readable, commented and free of compiler warnings, and
the tuning constants are named and explained. The main risk is `ExampleGame`: most new features end up there.

---

## Did you finish the game?

**Mostly. The Vertical Slice is complete and playable from start to end.** You can go from the main menu, through
the level and tutorial, into the fight, and win or lose. Every state restarts cleanly. The **Final** milestone is
not built yet (`Builds/Final/` is a placeholder).

### How did the scope match the proposal and the time available?

| Planned (core loop) | Status |
|---|---|
| Side-scrolling platforming level in a folk-art style | ✅ Done: 10,496 px, parallax, hazards, and every jump proven possible |
| Rooster character with animation | ✅ Done: 6-frame walk, jump, attack and block poses |
| Arena and a one-on-one fight against a rival | ✅ Done: peck/kick/block, AI, health bars, K.O. |
| Menus, pause, win/lose, restart | ✅ Done |
| Tutorial or onboarding | ✅ Done (Vertical Slice) |
| Sound and music | ❌ Not started |
| More levels and rivals | ❌ Not started |
| Gamepad | ❌ Not started |
| Saved progress | ❌ Not started |

The core loop came in on time and has more polish than planned (hit-stop, feathers, slow-motion K.O., shattering
vases). The visual style took a large share of the time: the procedural embroidery renderer is a project of its
own. That is why audio and extra content slipped. The scope was right for the core and too big for the extras.

### What's left to do (for the Final build)

1. **Audio:** hit, block, jump, vase-break and K.O. sounds, plus a menu and battle music loop.
2. **Fix the review bugs:** T6 (S/W in menus), T7 (K.O. sprite sinks into the floor), T8 (black sky in the
   battle room).
3. **A smarter rival:** feints, punishing blocks, and varied timing (T9), or a second rival tier.
4. **Split up `ExampleGame`:** at least pull out the level player (T1/T2).
5. **Release packaging:** `dotnet publish -c Release -r win-x64 --self-contained`, zip it, and attach the zip to a
   GitHub Release (see the checklist below).
6. Optional: gamepad support, a saved win record, a best-of-3 match.

### If I could redo the proposal, what would I change?

- **Budget time for the art pipeline openly.** It was the biggest cost and it wasn't a line in the plan.
- **Plan audio early.** Leaving it until last meant it never happened. Even placeholder sounds would help feel.
- **Make the battle the core and the level the lead-up**, with one more rival instead of a longer road. Replay
  value comes from the fight.
- **Put architecture tasks in the plan:** a screen manager, a shared rooster class and a test project in week
  one, not "when there's time".
- **Ship builds as release zips**, not as committed folders.

---

## Final build checklist (due next week)

- [ ] Do the Final fixes on the `Final` branch and merge them to `master`.
- [ ] Publish:
  ```powershell
  dotnet publish Source/RoosterLevel.csproj -c Release -r win-x64 --self-contained true -o Builds/Final/RoosterGame
  ```
- [ ] Zip `Builds/Final/RoosterGame` (it contains `RoosterLevel.exe` and the `Content` data folder) as
      **Final Build Zip**.
- [ ] Tag the commit (`v1.0`) and record the **source path** (`Source/`, or `src/` after the template rename) and
      the **commit hash** (`git rev-parse HEAD`) for grading.
