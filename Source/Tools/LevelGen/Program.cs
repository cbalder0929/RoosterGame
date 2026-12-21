using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using Microsoft.Xna.Framework;
using RoosterGame.World;

namespace LevelGen
{
    // dotnet run --project Source/Tools/LevelGen -- [--preview <folder>] [--check <levelN.json>]
    //   default: writes Content/Levels/level2.json from Level2Layout, then checks it.
    //   --check: only checks an existing level file (e.g. level1.json).
    public static class Program
    {
        public static int Main(string[] args)
        {
            string source = FindSourceDir();
            string preview = ArgAfter(args, "--preview");
            string check = ArgAfter(args, "--check");

            LevelData data;
            if (check != null)
            {
                using var stream = File.OpenRead(Path.Combine(source, "Content", "Levels", check));
                data = Level.ReadData(stream);
            }
            else
            {
                data = Level2Layout.Build();
                string path = Path.Combine(source, "Content", "Levels", "level2.json");
                File.WriteAllText(path, ToJson(data));
                Console.WriteLine($"wrote {path}");
            }

            var result = Verifier.Run(data);
            if (preview != null)
            {
                Directory.CreateDirectory(preview);
                Preview.Render(source, data, result, preview);
            }
            return result.Ok ? 0 : 1;
        }

        private static string ArgAfter(string[] args, string flag)
        {
            int i = Array.IndexOf(args, flag);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }

        private static string FindSourceDir()
        {
            for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
                if (File.Exists(Path.Combine(dir.FullName, "RoosterLevel.csproj"))) return dir.FullName;
            throw new DirectoryNotFoundException("Couldn't find Source/RoosterLevel.csproj above " + AppContext.BaseDirectory);
        }

        // ------------------------------------------------------------------ json (one object per line in lists)

        private static readonly JsonSerializerOptions Compact = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        };

        private static string ToJson(LevelData d)
        {
            var sb = new StringBuilder("{\n");
            void Field(string name, object value, bool last = false) =>
                sb.Append($"  \"{name}\": {JsonSerializer.Serialize(value, Compact)}{(last ? "" : ",")}\n");
            void List<T>(string name, IReadOnlyList<T> items, bool last = false)
            {
                sb.Append($"  \"{name}\": [");
                for (int i = 0; i < items.Count; i++)
                    sb.Append(i == 0 ? "\n" : ",\n").Append("    ").Append(JsonSerializer.Serialize(items[i], Compact));
                sb.Append(items.Count > 0 ? "\n  ]" : "]").Append(last ? "\n" : ",\n");
            }

            Field("name", d.Name);
            Field("width", d.Width); Field("height", d.Height); Field("tileSize", d.TileSize); Field("groundY", d.GroundY);
            Field("spawn", d.Spawn); Field("killY", d.KillY); Field("tutorial", d.Tutorial);
            List("parallax", d.Parallax);
            Field("foreground", d.Foreground);
            Field("arena", d.Arena);
            List("checkpoints", d.Checkpoints);
            List("ground", d.Ground);
            List("platforms", d.Platforms.Select(p => new { p.Type, p.X, p.Y }).ToList());
            List("movingPlatforms", d.MovingPlatforms);
            List("obstacles", d.Obstacles.Select(p => new { p.Type, p.X, p.Y }).ToList());
            List("collectibles", d.Collectibles);
            List("decor", d.Decor, last: true);
            return sb.Append("}\n").ToString();
        }
    }

    public sealed class VerifyResult
    {
        public bool Ok;
        public List<Vector2> Path = new List<Vector2>();   // landing spots along the fastest route (left x, feet y)
        public HashSet<int> ReachedFlowers = new HashSet<int>();
        public float FastestTime;
    }

    // Shortest-time search over "standing" states, using the game's own Level collision and PlatformerPhysics.Move.
    // Moving platforms are stood in for by one-way copies along their path (you can always wait for the ride).
    public static class Verifier
    {
        private const float Gravity = 1800f, JumpVelocity = -780f, RunSpeed = 340f, MaxFall = 1100f, Dt = 1f / 60f;
        private static readonly Point Size = new Point(64, 96);
        private const float FlowerScale = 0.55f;   // same as ExampleGame
        private const int FlowerW = (int)(96 * FlowerScale), FlowerH = (int)(48 * FlowerScale);

        private sealed class Node { public Vector2 Pos; public float Time; public Node From; }

        public static VerifyResult Run(LevelData source)
        {
            var result = new VerifyResult();
            Level level = BuildStaticLevel(source);
            var flowers = source.Collectibles.Select(f => new Rectangle(f.X - FlowerW / 2, f.Y - FlowerH / 2, FlowerW, FlowerH)).ToList();

            CheckCheckpoints(source, level);
            if (!RideTest(source)) return result;

            var start = new Vector2(source.Spawn.X, source.Spawn.Y - Size.Y);
            var best = new Dictionary<(int, int), Node>();
            var queue = new PriorityQueue<Node, float>();
            var first = new Node { Pos = start, Time = 0 };
            best[Key(start)] = first;
            queue.Enqueue(first, 0);
            Node goal = null;
            float furthest = 0;
            int expanded = 0;

            while (queue.TryDequeue(out Node node, out float time))
            {
                if (best[Key(node.Pos)] != node) continue;   // stale entry
                expanded++;
                furthest = Math.Max(furthest, node.Pos.X);
                if (goal == null && node.Pos.X >= source.Arena.TriggerX) goal = node;

                foreach (var (pos, cost) in Moves(level, node.Pos, flowers, result.ReachedFlowers))
                {
                    var key = Key(pos);
                    float t = node.Time + cost;
                    if (best.TryGetValue(key, out Node old) && old.Time <= t) continue;
                    var next = new Node { Pos = pos, Time = t, From = node };
                    best[key] = next;
                    queue.Enqueue(next, t);
                }
            }

            Console.WriteLine($"explored {expanded} standing spots");
            if (goal == null)
            {
                Console.WriteLine($"FAIL: arena not reachable - furthest x = {furthest}");
                return result;
            }
            for (Node n = goal; n != null; n = n.From) result.Path.Add(n.Pos);
            result.Path.Reverse();
            result.FastestTime = goal.Time;
            Console.WriteLine($"OK: arena reachable. Perfect run (no waiting for platforms) = {goal.Time:0.0}s over {source.Arena.TriggerX} px");

            var missed = Enumerable.Range(0, flowers.Count).Where(i => !result.ReachedFlowers.Contains(i)).ToList();
            Console.WriteLine($"flowers reachable: {result.ReachedFlowers.Count}/{flowers.Count}" +
                              (missed.Count > 0 ? "  MISSING at " + string.Join(", ", missed.Select(i => $"({source.Collectibles[i].X},{source.Collectibles[i].Y})")) : ""));
            result.Ok = missed.Count == 0;
            return result;
        }

        private static (int, int) Key(Vector2 p) => ((int)MathF.Round(p.X / 4f), (int)MathF.Round(p.Y));

        private static Level BuildStaticLevel(LevelData source)
        {
            var copy = Level.ReadData(new MemoryStream(JsonSerializer.SerializeToUtf8Bytes(source)));
            copy.MovingPlatforms.Clear();
            var level = new Level(copy);
            foreach (var m in source.MovingPlatforms)
            {
                Rectangle hb = EnvironmentCatalog.Get(m.Type).Hitbox;
                float length = Vector2.Distance(new Vector2(m.X, m.Y), new Vector2(m.ToX, m.ToY));
                int steps = Math.Max(1, (int)(length / 16f));
                for (int i = 0; i <= steps; i++)
                {
                    var at = Vector2.Lerp(new Vector2(m.X, m.Y), new Vector2(m.ToX, m.ToY), i / (float)steps);
                    level.OneWayPlatforms.Add(new Rectangle((int)at.X + hb.X, (int)at.Y + hb.Y, hb.Width, hb.Height));
                }
            }
            return level;
        }

        /// <summary>Stand on each moving platform for two round trips (same order as ExampleGame.UpdateLevel):
        /// the rider must stay on it the whole time, at slow, normal and fast frame rates.</summary>
        private static bool RideTest(LevelData d)
        {
            bool ok = true;
            foreach (float fps in new[] { 30f, 60f, 144f })
            {
                var level = new Level(d);
                float dt = 1f / fps;
                for (int i = 0; i < level.MovingPlatforms.Count; i++)
                {
                    MovingPlatform m = level.MovingPlatforms[i];
                    var pos = new Vector2(m.Left + m.Width / 2f - Size.X / 2f, m.Top - Size.Y);
                    var vel = Vector2.Zero;
                    MovingPlatform riding = m;
                    for (float t = 0; t < m.Data.Period * 2; t += dt)
                    {
                        level.UpdatePlatforms(dt);
                        if (riding != null) PlatformerPhysics.Carry(level, ref pos, Size, riding.Delta);
                        vel.X = 0;
                        vel.Y = MathF.Min(vel.Y + Gravity * dt, MaxFall);
                        MoveResult r = PlatformerPhysics.Move(level, ref pos, ref vel, Size, dt);
                        riding = r.Platform;
                        if (riding != m)
                        {
                            Console.WriteLine($"FAIL: slipped off moving platform #{i} at {t:0.00}s ({fps} fps)");
                            ok = false;
                            break;
                        }
                    }
                }
            }
            if (ok) Console.WriteLine($"ride test OK: {d.MovingPlatforms.Count} moving platforms at 30/60/144 fps");
            return ok;
        }

        private static void CheckCheckpoints(LevelData d, Level level)
        {
            foreach (var cp in d.Checkpoints)
            {
                var box = new Rectangle(cp.X - Size.X / 2, cp.Y - Size.Y, Size.X, Size.Y);
                bool onGround = level.Solids.Any(s => s.Top == cp.Y && s.Left <= box.Left && s.Right >= box.Right);
                bool clear = !level.Solids.Any(s => s.Intersects(box)) && !level.Hazards.Any(h => h.Intersects(box));
                if (!onGround || !clear) Console.WriteLine($"WARNING: checkpoint at {cp.X} is not on clear flat ground");
            }
        }

        /// <summary>Every place you can stand after one action, with how long it took.</summary>
        private static IEnumerable<(Vector2, float)> Moves(Level level, Vector2 start, List<Rectangle> flowers, HashSet<int> reached)
        {
            // Walk 8 px each way (falling off a ledge keeps running the same way).
            foreach (int dir in new[] { -1, 1 })
            {
                var r = Simulate(level, start, dir, jump: false, steerAfter: 0, steerDir: dir, maxWalk: 8f, flowers, reached);
                if (r.HasValue) yield return r.Value;
            }
            // Full jumps: straight, either way, or straight up and then steer.
            foreach (var (dir, steerAfter, steerDir) in new[] { (0, 0, 0), (1, 0, 1), (-1, 0, -1), (0, 14, 1), (0, 14, -1), (1, 22, 0), (-1, 22, 0) })
            {
                var r = Simulate(level, start, dir, jump: true, steerAfter, steerDir, maxWalk: 0f, flowers, reached);
                if (r.HasValue) yield return r.Value;
            }
        }

        private static (Vector2, float)? Simulate(Level level, Vector2 pos, int dir, bool jump, int steerAfter, int steerDir,
                                                  float maxWalk, List<Rectangle> flowers, HashSet<int> reached)
        {
            var vel = new Vector2(0, jump ? JumpVelocity : 0);
            float startX = pos.X, time = 0;
            var touched = new List<int>();
            bool airborne = jump;
            for (int frame = 0; frame < 240; frame++)
            {
                int d = frame >= steerAfter && steerAfter > 0 ? steerDir : dir;
                vel.X = d * RunSpeed;
                vel.Y = MathF.Min(vel.Y + Gravity * Dt, MaxFall);
                MoveResult r = PlatformerPhysics.Move(level, ref pos, ref vel, Size, Dt);
                time += Dt;
                if (r.TouchedHazard || r.FellOut) return null;

                var grab = PlatformerPhysics.Box(pos, Size);
                grab.Inflate(12, 12);
                for (int i = 0; i < flowers.Count; i++)
                    if (grab.Intersects(flowers[i])) touched.Add(i);

                if (!r.Grounded) { airborne = true; continue; }
                if (airborne || (maxWalk > 0 && MathF.Abs(pos.X - startX) >= maxWalk) || (maxWalk > 0 && r.HitWall))
                {
                    if (!airborne && r.HitWall && MathF.Abs(pos.X - startX) < 1f) return null;   // walked into a wall
                    foreach (int i in touched) reached.Add(i);
                    return (pos, time);
                }
            }
            return null;
        }
    }
}
