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
