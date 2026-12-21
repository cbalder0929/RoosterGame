# El Camino al Palenque — Final

A 2D side-scrolling platformer and fighting game built with **MonoGame (C#, .NET 8)**. The art is styled after
embroidered patches and vintage Mexican folk art. You play as **American Game Fowl**, crossing a 10,496 px village road full of
platforms, pits and cactus hazards. At the end of the road you reach the *palenque* (cockfighting arena) and
fight **Malay Game Fowl**.

## Play the Final build (no Visual Studio needed)

1. On GitHub switch to the **`Final`** branch, choose **Code → Download ZIP**, then extract the ZIP.
2. Open `Builds/Final/` and double-click **`RoosterLevel.exe`** (the MonoGame icon).

To run it from the code instead, open **`RoosterGame.sln`** in Visual Studio and press the play button (F5).

The build is a self-contained Windows x64 build. It includes the .NET 8 runtime, MonoGame, SDL2, OpenAL and every
compiled asset, so nothing has to be installed or compiled. Windows 10 or 11 (64-bit) is required. The window can be
resized; the game keeps a 1280×720 frame and adds letterboxing as needed.

> If Windows SmartScreen warns about an unrecognized app, choose **More info → Run anyway**. The build is not
> code-signed.

## Controls

| Where | Key | Action |
|---|---|---|
| Menus | Up/Down or W/S, mouse | Choose |
| Menus | Enter / Space, click | Select |
| Level | A / D or Left / Right | Run |
| Level | Space / W / Up | Jump (hold for a higher jump) |
| Level | R | Respawn at the last lit lamp post (or the start) |
| Level | F1 | Toggle collision debug view |
| Battle | A / D | Move |
| Battle | W | Jump |
| Battle | J | Peck (fast, short reach) |
| Battle | K | Spur kick (slow, strong, long reach) |
| Battle | F | Finisher after four unblocked spur kicks |
| Battle | S (hold) | Block (only works when facing the attacker) |
| Anywhere | Esc / P | Pause menu |

### Xbox controller

Connect it by USB or Bluetooth, before or after starting the game. The on-screen prompts switch to whichever
device you used last.

| Where | Button | Action |
|---|---|---|
| Menus | Left stick or D-pad | Choose |
| Menus | A | Select |
| Menus | B or Menu | Back / resume |
| Level, Battle | Left stick or D-pad | Move |
| Level, Battle | A | Jump (in the level, hold for a higher jump) |
| Level, Battle | X | Peck |
| Level, Battle | Y or B | Spur kick |
| Level, Battle | LT or either bumper (hold) | Block |
| Level | RT (hold) | Block |
| Battle | RT | Use the charged finisher |
| Level, Battle | Menu | Pause menu |
| Level | View | Respawn at the last lit lamp post (or the start) |

Land four unblocked spur kicks in one fight to fill the gold meter. Press RT or F when ready
to launch El Último Canto from any distance and win the round. Rematches start with an empty meter.

## Implemented features

- **Main menu**: Start, Fight Now, Controls and Quit, over a slowly panning view of the level.
- **Level select**: Start opens it, and so does the pause menu. Winning a fight offers the next level.
- **Platforming level**: 9,216 px of road with layered parallax backgrounds and a foreground plant overlay.
  It has solid and one-way platforms, pits, and maguey-spike and nopal-cactus hazards. Touching a hazard or
  falling into a pit respawns you.
- **Level 2, El Camino Largo**: about two minutes of road (21,760 px) in seven stretches: a village, maguey
  fields, a lift up to a mesa and a pillar forest, ravines, a two-tier market and plaza, and a final run to the
  arena. It adds moving platforms (ferries and lifts), lamp-post checkpoints that light up when you pass them,
  30 cempasuchil flowers to collect, and a flower counter and stopwatch.
- **Player movement**: tuned run and jump with coyote time, jump buffering, variable jump height and a 6-frame
  walk cycle. Simulation confirms every jump in the level can be made.
- **Arena**: walking into the arena locks the camera on it. Walking off its right edge fades into the battle.
- **Battle**: one-on-one fight against an AI rooster, with health bars, a trailing damage bar, peck/kick/block,
  hit-stop, screen shake, feather particles, damage numbers and K.O.
- **Rival AI**: approaches, attacks, blocks and reacts to the player's kick wind-up.
- **Pause and result menus**: Resume, Restart Level/Fight, Rematch, Back to Level, Main Menu and Quit.
  A win/loss counter is kept for the session.
- **Screen fades** between every screen.

## Known limitations

- There is no sound or music yet.
- There are two levels and one opponent, Malay Game Fowl. Progress is not saved between sessions.
- The playable build targets Windows x64 only. Other platforms must build from source.

## Repository structure

```text
RoosterGame/
├── assets/                     original source art (rooster sprite sheet, reference scene)
├── Source/                     MonoGame project (open RoosterLevel.csproj in Visual Studio)
│   ├── RoosterLevel.csproj     project file
│   ├── Program.cs              entry point
│   ├── Code/                   game code: World/ (level, camera, physics), Battle/, UI/
│   ├── Content/                art, level JSON and Content.mgcb (MonoGame content pipeline)
│   ├── Tools/                  Python asset/level 1 generators; LevelGen/ builds and checks level 2
│   ├── Preview/                level overview and screenshots
│   ├── .config/                pinned MonoGame content builder tool
│   └── README.md               technical documentation for the environment pack
├── Builds/
│   └── Final/                  playable Final build (RoosterLevel.exe)
├── RoosterGame.sln             open this in Visual Studio and press F5
├── README.md
└── .gitignore
```

## Building from source

You need the .NET 8 SDK or newer. MonoGame and its content builder restore automatically.

```powershell
cd Source
dotnet run --project RoosterLevel.csproj            # build and run (Debug)
```

Run this from the repository root to publish the Final build with the runtime included.

```powershell
dotnet publish Source/RoosterLevel.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true -p:DebugType=none -o Builds/Final
```

You can also open `RoosterGame.sln` in Visual Studio and press F5.
