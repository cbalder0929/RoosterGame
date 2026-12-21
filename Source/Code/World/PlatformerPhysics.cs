using System;
using Microsoft.Xna.Framework;

namespace RoosterGame.World
{
    public struct MoveResult
    {
        public bool Grounded;
        public bool HitWall;
        public bool HitCeiling;
        public bool TouchedHazard;
        public bool FellOut;
        public MovingPlatform Platform;   // the moving platform we're standing on (null if none)
    }

    // Axis-separated rectangle collision against Level.Solids / OneWayPlatforms / Hazards.
    // position = top-left of the player's hitbox (floats, so slow movement isn't lost).
    public static class PlatformerPhysics
    {
        public static MoveResult Move(Level level, ref Vector2 position, ref Vector2 velocity, Point size, float dt)
        {
            var result = new MoveResult();

            // ---- horizontal
            position.X += velocity.X * dt;
            foreach (var s in level.Solids)
            {
                if (!Overlaps(position, size, s)) continue;
                if (velocity.X > 0) position.X = s.Left - size.X;
                else if (velocity.X < 0) position.X = s.Right;
                else continue;
                result.HitWall = true;
            }
            if (result.HitWall) velocity.X = 0;

            // ---- vertical
            float previousBottom = position.Y + size.Y;
            bool falling = velocity.Y > 0;
            position.Y += velocity.Y * dt;
            foreach (var s in level.Solids)
            {
                if (!Overlaps(position, size, s)) continue;
                if (velocity.Y > 0) { position.Y = s.Top - size.Y; result.Grounded = true; }
                else if (velocity.Y < 0) { position.Y = s.Bottom; result.HitCeiling = true; }
                velocity.Y = 0;
            }
            if (falling)
            {
                foreach (var p in level.OneWayPlatforms)
                {
                    // Only land if our feet were at or above the platform top last frame.
                    if (Overlaps(position, size, p) && previousBottom <= p.Top + 0.5f)
                    {
                        position.Y = p.Top - size.Y;
                        velocity.Y = 0;
                        result.Grounded = true;
                    }
                }
                foreach (var m in level.MovingPlatforms)
                {
                    // Same one-way rule, but against wherever the top was before or after this frame's move,
                    // so a platform rising into our feet (or sinking under them) still catches us.
                    float top = m.Top, previousTop = m.Top - m.Delta.Y;
                    if (Overlaps(position, size, m.Left, top, m.Width, m.Height) &&
                        previousBottom <= MathF.Max(top, previousTop) + 0.5f)
                    {
                        position.Y = top - size.Y;
                        velocity.Y = 0;
                        result.Grounded = true;
                        result.Platform = m;
                    }
                }
            }

            foreach (var h in level.Hazards)
                if (Overlaps(position, size, h)) { result.TouchedHazard = true; break; }

            result.FellOut = position.Y > level.Data.KillY;
            return result;
        }

        /// <summary>Moves a rider along with the platform under it, without pushing it into solid walls.</summary>
        public static void Carry(Level level, ref Vector2 position, Point size, Vector2 delta)
        {
            position.X += delta.X;
            foreach (var s in level.Solids)
            {
                if (!Overlaps(position, size, s)) continue;
                if (delta.X > 0) position.X = s.Left - size.X;
                else if (delta.X < 0) position.X = s.Right;
            }
            position.Y += delta.Y;
            foreach (var s in level.Solids)
            {
                if (!Overlaps(position, size, s)) continue;
                if (delta.Y < 0) position.Y = s.Bottom;   // ceiling: the platform rises on without us
                else if (delta.Y > 0) position.Y = s.Top - size.Y;
            }
        }

        public static Rectangle Box(Vector2 position, Point size) =>
            new Rectangle((int)MathF.Floor(position.X), (int)MathF.Floor(position.Y), size.X, size.Y);

        // Float overlap test (touching edges do NOT count as overlapping).
        private static bool Overlaps(Vector2 p, Point size, Rectangle r) =>
            Overlaps(p, size, r.Left, r.Top, r.Width, r.Height);

        private static bool Overlaps(Vector2 p, Point size, float left, float top, float width, float height) =>
            p.X < left + width && p.X + size.X > left && p.Y < top + height && p.Y + size.Y > top;
    }
}
