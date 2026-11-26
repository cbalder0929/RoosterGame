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
            }

            foreach (var h in level.Hazards)
                if (Overlaps(position, size, h)) { result.TouchedHazard = true; break; }

            result.FellOut = position.Y > level.Data.KillY;
            return result;
        }

        public static Rectangle Box(Vector2 position, Point size) =>
            new Rectangle((int)MathF.Floor(position.X), (int)MathF.Floor(position.Y), size.X, size.Y);

        // Float overlap test (touching edges do NOT count as overlapping).
        private static bool Overlaps(Vector2 p, Point size, Rectangle r) =>
            p.X < r.Right && p.X + size.X > r.Left && p.Y < r.Bottom && p.Y + size.Y > r.Top;
    }
}
