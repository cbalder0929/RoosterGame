# Vertical Slice build

Playable Windows x64 build of the Vertical Slice milestone. No install or Visual Studio needed.

Double-click **`Play Vertical Slice.cmd`**, or open `RoosterGame/` and run **`RoosterLevel.exe`**.

New since the POC:

- **How-to-play training**: a step-by-step box at the start of the level teaches move, jump,
  peck (J), spur kick (K) and block (hold S). Each step stays up until you do it.
- **Attacks in the level**: the rooster can peck, kick and block outside the battle too.
- **Breakable glowing vase**: as soon as the training is finished a glowing clay vase drops in
  just ahead of the rooster. Break it to go straight to the fight. A second vase waits at the
  far right end of the road and also leads to the fight.

Rebuild from the repository root with:

```powershell
dotnet publish Source/RoosterLevel.csproj -c Release -r win-x64 --self-contained true -o Builds/VerticalSlice/RoosterGame
```
