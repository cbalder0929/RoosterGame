using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework.Graphics;

namespace RoosterGame.World
{
    // Loads a level JSON (Content/Levels/levelN.json), builds rectangle collision, and draws the environment.
    //
    //   level.DrawBackground(sb, cam);   // parallax sky / hills / near scenery
    //   level.DrawWorld(sb, cam);        // decor, ground, platforms, obstacles
    //   ... draw the rooster with cam.Transform ...
    //   level.DrawForeground(sb, cam);   // front decor + foreground plants (over the player)
    public sealed class Level
    {
        public LevelData Data { get; }
        public int Width => Data.Width;
        public int Height => Data.Height;
        public int TileSize => Data.TileSize;

        /// <summary>Spawn point as (left x, feet y).</summary>
        public Vector2 Spawn => new Vector2(Data.Spawn.X, Data.Spawn.Y);

        public Rectangle ArenaBounds { get; }
        public bool ArenaLocked { get; private set; }
        public event Action ArenaEntered;

        // Collision. Solids block from every side; one-way platforms only from above.
        public List<Rectangle> Solids { get; } = new List<Rectangle>();
        public List<Rectangle> OneWayPlatforms { get; } = new List<Rectangle>();
        public List<Rectangle> Hazards { get; } = new List<Rectangle>();
        public List<MovingPlatform> MovingPlatforms { get; } = new List<MovingPlatform>();   // one-way, see PlatformerPhysics

        private readonly int[] _columnTop;     // -1 = gap (pit)
        private readonly bool[] _columnArena;
        private readonly Rectangle _arenaLeftWall;

        private readonly Dictionary<string, Texture2D> _textures = new Dictionary<string, Texture2D>();
        private readonly List<ParallaxLayer> _parallax = new List<ParallaxLayer>();
        private ParallaxLayer _foreground;

        private static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        };

        // ------------------------------------------------------------------ loading

        public static Level Load(ContentManager content, string levelPath = "Content/Levels/level1.json")
        {
            LevelData data;
            using (Stream stream = TitleContainer.OpenStream(levelPath))
                data = ReadData(stream);
            var level = new Level(data);
            level.LoadContent(content);
            return level;
        }

        public static LevelData ReadData(Stream stream) => JsonSerializer.Deserialize<LevelData>(stream, JsonOptions);

        /// <summary>Builds collision only (no textures) - handy for unit tests and servers.</summary>
        public Level(LevelData data)
        {
            Data = data;
            int columns = data.Width / data.TileSize;
            _columnTop = new int[columns];
            _columnArena = new bool[columns];
            for (int i = 0; i < columns; i++) _columnTop[i] = -1;

            foreach (var g in data.Ground)
            {
                for (int c = g.X / data.TileSize; c < (g.X + g.Width) / data.TileSize; c++)
                {
                    _columnTop[c] = g.Top;
                    _columnArena[c] = g.Style == "arena";
                }
            }

            ArenaBounds = new Rectangle(data.Arena.X, 0, data.Arena.Width, data.Height);
            _arenaLeftWall = new Rectangle(data.Arena.X - 64, -1000, 64, data.Height + 2000);
            BuildCollision();
        }

        private void BuildCollision()
        {
            int ts = Data.TileSize;
            // Ground: merge neighbouring columns that share a top into one rectangle.
            for (int c = 0; c < _columnTop.Length;)
            {
                if (_columnTop[c] < 0) { c++; continue; }
                int start = c;
                while (c + 1 < _columnTop.Length && _columnTop[c + 1] == _columnTop[start]) c++;
                int top = _columnTop[start];
                Solids.Add(new Rectangle(start * ts, top, (c - start + 1) * ts, Data.Height - top));
                c++;
            }

            foreach (var p in Data.Platforms) AddCollider(p);
            foreach (var o in Data.Obstacles) AddCollider(o);
            foreach (var m in Data.MovingPlatforms) MovingPlatforms.Add(new MovingPlatform(m));

            // Invisible walls at both ends of the level.
            Solids.Add(new Rectangle(-64, -1000, 64, Data.Height + 2000));
            Solids.Add(new Rectangle(Data.Width, -1000, 64, Data.Height + 2000));
        }

        private void AddCollider(PlacedData placed)
        {
            AssetInfo info = EnvironmentCatalog.Get(placed.Type);
            Rectangle r = info.Hitbox;
            r.Offset(placed.X, placed.Y);
            switch (info.Collision)
            {
                case CollisionKind.Solid: Solids.Add(r); break;
                case CollisionKind.OneWay: OneWayPlatforms.Add(r); break;
                case CollisionKind.Hazard: Hazards.Add(r); break;
            }
        }

        public void LoadContent(ContentManager content)
        {
            var names = new HashSet<string>();
            foreach (var l in Data.Parallax) names.UnionWith(l.Textures);
            names.UnionWith(Data.Foreground.Textures);
            foreach (var p in Data.Platforms) names.Add(p.Type);
            foreach (var o in Data.Obstacles) names.Add(o.Type);
            foreach (var d in Data.Decor) names.Add(d.Type);
            foreach (var m in Data.MovingPlatforms) names.Add(m.Type);
            foreach (var t in EnvironmentCatalog.GroundTiles) names.Add(t);

            foreach (var n in names)
                _textures[n] = content.Load<Texture2D>(EnvironmentCatalog.Get(n).ContentPath);

            foreach (var l in Data.Parallax)
                _parallax.Add(new ParallaxLayer(l.Textures.ConvertAll(t => _textures[t]).ToArray(), l.Factor, l.Y, l.LeadingGap));
            _foreground = new ParallaxLayer(Data.Foreground.Textures.ConvertAll(t => _textures[t]).ToArray(),
                                            Data.Foreground.Factor, Data.Foreground.Y, Data.Foreground.LeadingGap);
        }

        // ------------------------------------------------------------------ gameplay

        /// <summary>Call once per frame with the player's hitbox.</summary>
        public void Update(Rectangle playerBox)
        {
            if (!ArenaLocked && playerBox.Left >= Data.Arena.TriggerX)
            {
                ArenaLocked = true;
                Solids.Add(_arenaLeftWall);   // no running back out of the fight
                ArenaEntered?.Invoke();
            }
        }

        /// <summary>Moves the moving platforms. Call before moving the player so their Delta is this frame's.</summary>
        public void UpdatePlatforms(float dt)
        {
            foreach (var m in MovingPlatforms) m.Update(dt);
        }

        /// <summary>Puts every moving platform back at its starting point.</summary>
        public void ResetPlatforms()
        {
            foreach (var m in MovingPlatforms) m.Reset();
        }

        /// <summary>Re-opens the arena (e.g. after a game over / restart).</summary>
        public void ResetArena()
        {
            if (!ArenaLocked) return;
            ArenaLocked = false;
            Solids.Remove(_arenaLeftWall);
        }

        public bool IsArenaFloor(int column) => column >= 0 && column < _columnArena.Length && _columnArena[column];

        /// <summary>Which ground texture goes at this column / row (edges, variants, arena).</summary>
        public string GroundTileAt(int column, int y)
        {
            int top = _columnTop[column];
            int left = column > 0 ? _columnTop[column - 1] : top;
            int right = column + 1 < _columnTop.Length ? _columnTop[column + 1] : top;
            bool isTop = y == top;
            int variant = (column * 7 + (y / TileSize) * 13) % 3;

            if (_columnArena[column])
                return isTop ? "arena_top" : "arena_fill_" + variant;

            bool leftExposed = left < 0 || y < left;
            bool rightExposed = right < 0 || y < right;
            if (isTop)
                return leftExposed ? "ground_top_left" : rightExposed ? "ground_top_right" : "ground_top_" + variant;
            return leftExposed ? "ground_fill_left" : rightExposed ? "ground_fill_right" : "ground_fill_" + variant;
        }

        // ------------------------------------------------------------------ drawing

        public void DrawBackground(SpriteBatch sb, Camera2D cam)
        {
            sb.Begin(samplerState: SamplerState.LinearClamp);
            foreach (var layer in _parallax)
                layer.Draw(sb, cam.Position.X, cam.ViewWidth);
            sb.End();
        }

        public void DrawWorld(SpriteBatch sb, Camera2D cam)
        {
            Rectangle view = cam.VisibleArea;
            view.Inflate(TileSize * 2, 0);

            sb.Begin(transformMatrix: cam.Transform, samplerState: SamplerState.LinearClamp);

            foreach (var d in Data.Decor)
                if (d.Layer != "front") DrawPlaced(sb, d, view);

            int ts = TileSize;
            int first = Math.Max(0, view.Left / ts);
            int last = Math.Min(_columnTop.Length - 1, view.Right / ts);
            for (int c = first; c <= last; c++)
            {
                int top = _columnTop[c];
                if (top < 0) continue;
                for (int y = top; y < Data.Height; y += ts)
                    sb.Draw(_textures[GroundTileAt(c, y)], new Vector2(c * ts, y), Color.White);
            }

            foreach (var p in Data.Platforms) DrawPlaced(sb, p, view);
            foreach (var o in Data.Obstacles) DrawPlaced(sb, o, view);
            foreach (var m in MovingPlatforms)
            {
                Texture2D tex = _textures[m.Data.Type];
                if (m.Position.X > view.Right || m.Position.X + tex.Width < view.Left) continue;
                sb.Draw(tex, new Vector2(MathF.Round(m.Position.X), MathF.Round(m.Position.Y)), Color.White);
            }
            sb.End();
        }

        public void DrawForeground(SpriteBatch sb, Camera2D cam)
        {
            Rectangle view = cam.VisibleArea;
            sb.Begin(transformMatrix: cam.Transform, samplerState: SamplerState.LinearClamp);
            foreach (var d in Data.Decor)
                if (d.Layer == "front") DrawPlaced(sb, d, view);
            sb.End();

            sb.Begin(samplerState: SamplerState.LinearClamp);
            _foreground.Draw(sb, cam.Position.X, cam.ViewWidth);
            sb.End();
        }

        /// <summary>Green = solid, blue = one-way, red = hazard, yellow = arena. Call between your own Begin/End
        /// with cam.Transform.</summary>
        public void DrawDebug(SpriteBatch sb, Texture2D pixel)
        {
            foreach (var r in Solids) DrawOutline(sb, pixel, r, Color.LimeGreen);
            foreach (var r in OneWayPlatforms) DrawOutline(sb, pixel, r, Color.DeepSkyBlue);
            foreach (var r in Hazards) DrawOutline(sb, pixel, r, Color.Red);
            foreach (var m in MovingPlatforms) DrawOutline(sb, pixel, m.Box, Color.Cyan);
            DrawOutline(sb, pixel, ArenaBounds, Color.Gold);
        }

        private void DrawPlaced(SpriteBatch sb, PlacedData p, Rectangle view)
        {
            Texture2D tex = _textures[p.Type];
            if (p.X > view.Right || p.X + tex.Width < view.Left) return;
            sb.Draw(tex, new Vector2(p.X, p.Y), Color.White);
        }

        private static void DrawOutline(SpriteBatch sb, Texture2D px, Rectangle r, Color c)
        {
            const int t = 2;
            sb.Draw(px, new Rectangle(r.X, r.Y, r.Width, t), c);
            sb.Draw(px, new Rectangle(r.X, r.Bottom - t, r.Width, t), c);
            sb.Draw(px, new Rectangle(r.X, r.Y, t, r.Height), c);
            sb.Draw(px, new Rectangle(r.Right - t, r.Y, t, r.Height), c);
        }
    }
}
