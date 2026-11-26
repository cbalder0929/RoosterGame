using System;
using Microsoft.Xna.Framework;

namespace RoosterGame.World
{
    // Side-scrolling camera: follows the player horizontally, clamps to the level,
    // and glides onto the arena (then stays put) once the level locks the arena.
    public sealed class Camera2D
    {
        public Vector2 Position;
        public int ViewWidth { get; }
        public int ViewHeight { get; }

        public float LeadFraction = 0.40f;  // player sits 40% from the left edge
        public float Smoothing = 10f;       // higher = snappier

        public Camera2D(int viewWidth = 1280, int viewHeight = 720)
        {
            ViewWidth = viewWidth;
            ViewHeight = viewHeight;
        }

        public void Follow(Vector2 playerCenter, Level level, float dt)
        {
            float desired = level.ArenaLocked
                ? level.ArenaBounds.X
                : playerCenter.X - ViewWidth * LeadFraction;
            desired = MathHelper.Clamp(desired, 0, level.Width - ViewWidth);
            float t = 1f - MathF.Exp(-Smoothing * dt);
            Position.X = MathHelper.Lerp(Position.X, desired, t);
            Position.Y = 0;   // the level is exactly one screen tall
        }

        public void SnapTo(Vector2 playerCenter, Level level)
        {
            Position.X = MathHelper.Clamp(playerCenter.X - ViewWidth * LeadFraction, 0, level.Width - ViewWidth);
            Position.Y = 0;
        }

        // Rounded so tiles land on whole pixels (no shimmering seams).
        public Matrix Transform => Matrix.CreateTranslation(-MathF.Round(Position.X), -MathF.Round(Position.Y), 0f);

        public Rectangle VisibleArea =>
            new Rectangle((int)MathF.Round(Position.X), (int)MathF.Round(Position.Y), ViewWidth, ViewHeight);
    }
}
