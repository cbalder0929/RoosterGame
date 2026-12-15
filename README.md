# El Camino al Palenque — Proof of Concept (v0.1)

A 2D side-scrolling platformer and fighting game built with **MonoGame (C#, .NET 8)**. The art is styled after
embroidered patches and vintage Mexican folk art. You play a rooster crossing a 10,496 px village road full of
platforms, pits and cactus hazards. At the end of the road you reach the *palenque* (cockfighting arena) and
fight a rival rooster, **El Gallo Negro**.

This branch (`POC`, tag `v0.1`) is the **Proof of Concept** milestone.

## Play the Final build (no Visual Studio needed)

1. On GitHub switch to the **`Final`** branch, choose **Code → Download ZIP**, then extract the ZIP.
2. Open `Builds/Final/` and double-click **`RoosterLevel.exe`** (the MonoGame icon).

To run it from the code instead, open **`RoosterGame.sln`** in Visual Studio and press the play button (F5).

## Play the POC (no Visual Studio needed)

1. Download or clone this repository on the `POC` branch (or the `v0.1` tag).
2. Open `Builds/POC/`.
3. Double-click **`Play POC.cmd`**, or open `Builds/POC/RoosterGame/` and run **`RoosterLevel.exe`**.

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
| Level | R | Respawn at the start |
| Level | F1 | Toggle collision debug view |
| Battle | A / D | Move |
| Battle | W | Jump |
| Battle | J | Peck (fast, short reach) |
| Battle | K | Spur kick (slow, strong, long reach) |
| Battle | S (hold) | Block (only works when facing the attacker) |
| Anywhere | Esc / P | Pause menu |

## Implemented features (POC)

- **Main menu**: Start, Fight Now, Controls and Quit, over a slowly panning view of the level.
- **Platforming level**: 9,216 px of road with layered parallax backgrounds and a foreground plant overlay.
  It has solid and one-way platforms, pits, and maguey-spike and nopal-cactus hazards. Touching a hazard or
  falling into a pit respawns you.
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
- Only keyboard and mouse are supported (no gamepad).
- There is one level and one rival rooster, and progress is not saved between sessions.
- In the level the player cannot attack. Attacks exist only in the battle.
- The playable build targets Windows x64 only. Other platforms must build from source.
- There is no in-level tutorial. Controls are listed on the main menu's **Controls** screen.

## Repository structure

```text
RoosterGame/
├── assets/                     original source art (rooster sprite sheet, reference scene)
├── Source/                     MonoGame project (open RoosterLevel.csproj in Visual Studio)
│   ├── RoosterLevel.csproj     project file
│   ├── Program.cs              entry point
│   ├── Code/                   game code: World/ (level, camera, physics), Battle/, UI/
│   ├── Content/                art, level JSON and Content.mgcb (MonoGame content pipeline)
│   ├── Tools/                  Python asset/level generators
│   ├── Preview/                level overview and screenshots
│   ├── .config/                pinned MonoGame content builder tool
│   └── README.md               technical documentation for the environment pack
├── Builds/
│   ├── POC/                    playable POC build (Play POC.cmd, RoosterGame/RoosterLevel.exe)
│   ├── VerticalSlice/          playable Vertical Slice build (Play Vertical Slice.cmd)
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

To recreate the POC build, run this from the repository root:

```powershell
dotnet publish Source/RoosterLevel.csproj -c Release -r win-x64 --self-contained true -o Builds/POC/RoosterGame
```

The Vertical Slice build is made the same way, with `-o Builds/VerticalSlice/RoosterGame`.

The Final build packs the runtime into a single `.exe`:

```powershell
dotnet publish Source/RoosterLevel.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true -p:DebugType=none -o Builds/Final
```

You can also open `RoosterGame.sln` in Visual Studio and press F5.

## Branches and milestones

| Branch | Purpose |
|---|---|
| `master` | Primary branch. Completed milestones are merged here and tagged. |
| `POC` | Proof of Concept milestone (this version). Tagged **`v0.1`**. |
| `VerticalSlice` | Vertical Slice milestone: how-to-play training, level attacks and the breakable vase. Playable build in `Builds/VerticalSlice/`. |
| `Final` | Final milestone. Playable build in `Builds/Final/`. |

| Tag | Milestone |
|---|---|
| `v0.1` | POC version 0.1 |
