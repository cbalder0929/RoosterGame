using System.Collections.Generic;

namespace RoosterGame.World
{
    // Plain data classes that mirror Content/Levels/level1.json.
    // All coordinates are world pixels; (X, Y) is always the TOP-LEFT corner,
    // except Spawn, which is (left x, feet y).
    public sealed class LevelData
    {
        public string Name { get; set; } = "";
        public int Width { get; set; }
        public int Height { get; set; }
        public int TileSize { get; set; }
        public int GroundY { get; set; }
        public PointData Spawn { get; set; } = new PointData();
        public int KillY { get; set; }
        public List<LayerData> Parallax { get; set; } = new List<LayerData>();
        public LayerData Foreground { get; set; } = new LayerData();
        public ArenaData Arena { get; set; } = new ArenaData();
        public List<GroundData> Ground { get; set; } = new List<GroundData>();
        public List<PlacedData> Platforms { get; set; } = new List<PlacedData>();
        public List<PlacedData> Obstacles { get; set; } = new List<PlacedData>();
        public List<PlacedData> Decor { get; set; } = new List<PlacedData>();

        // Optional extras (level 2 uses them; level 1 leaves them empty).
        public bool Tutorial { get; set; }                                          // run the how-to-play boxes + training vase
        public List<PointData> Checkpoints { get; set; } = new List<PointData>();   // (center x, feet y) under a lamp post
        public List<PointData> Collectibles { get; set; } = new List<PointData>();  // center of a cempasuchil pickup
        public List<MovingPlatformData> MovingPlatforms { get; set; } = new List<MovingPlatformData>();
    }

    /// <summary>A platform that glides between (X, Y) and (ToX, ToY) and back. Always one-way (land from above).</summary>
    public sealed class MovingPlatformData
    {
        public string Type { get; set; } = "";
        public int X { get; set; }
        public int Y { get; set; }
        public int ToX { get; set; }
        public int ToY { get; set; }
        public float Period { get; set; } = 4f;   // seconds for a full round trip
        public float Phase { get; set; }          // 0..1 - where in the round trip it starts (0.5 = at the far end)
    }

    public sealed class PointData
    {
        public int X { get; set; }
        public int Y { get; set; }
    }

    public sealed class LayerData
    {
        // Textures are drawn left-to-right as one strip, then the strip repeats.
        public List<string> Textures { get; set; } = new List<string>();
        public int LeadingGap { get; set; } // Empty pixels before each repeat.
        public float Factor { get; set; }   // 0 = fixed to screen, 1 = moves with the world
        public int Y { get; set; }
    }

    public sealed class ArenaData
    {
        public int X { get; set; }
        public int Width { get; set; }
        public int TriggerX { get; set; }   // player's left edge past this = arena locks
    }

    public sealed class GroundData
    {
        public int X { get; set; }
        public int Width { get; set; }
        public int Top { get; set; }
        public string Style { get; set; } = "grass";   // "grass" or "arena"
    }

    public sealed class PlacedData
    {
        public string Type { get; set; } = "";
        public int X { get; set; }
        public int Y { get; set; }
        public string Layer { get; set; } = "back";    // decor only: "back" or "front"
    }
}
