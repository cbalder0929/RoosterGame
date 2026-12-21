using System;
using Microsoft.Xna.Framework;

namespace RoosterGame.World
{
    // A one-way platform that eases back and forth between two points.
    // Level.UpdatePlatforms moves it; PlatformerPhysics lands the player on it and carries them along.
    public sealed class MovingPlatform
    {
        public MovingPlatformData Data { get; }
        public Vector2 Position { get; private set; }   // top-left of the sprite (floats, so slow motion isn't lost)
        public Vector2 Delta { get; private set; }      // how far it moved during the last update

        private readonly Vector2 _from, _to;
        private readonly Rectangle _hitbox;            // relative to the sprite's top-left corner
        private float _time;

        public MovingPlatform(MovingPlatformData data)
        {
            Data = data;
            _from = new Vector2(data.X, data.Y);
            _to = new Vector2(data.ToX, data.ToY);
            _hitbox = EnvironmentCatalog.Get(data.Type).Hitbox;
            Reset();
        }

        public float Left => Position.X + _hitbox.X;
        public float Top => Position.Y + _hitbox.Y;
        public int Width => _hitbox.Width;
        public int Height => _hitbox.Height;

        public Rectangle Box => new Rectangle((int)MathF.Round(Left), (int)MathF.Round(Top), Width, Height);

        public void Reset()
        {
            _time = 0f;
            Position = PositionAt(0f);
            Delta = Vector2.Zero;
        }

        public void Update(float dt)
        {
            _time += dt;
            Vector2 next = PositionAt(_time);
            Delta = next - Position;
            Position = next;
        }

        /// <summary>Smooth ping-pong: slows down at each end so it's easy to hop on and off.</summary>
        private Vector2 PositionAt(float time)
        {
            float cycle = time / MathF.Max(0.1f, Data.Period) + Data.Phase;
            float t = 0.5f - 0.5f * MathF.Cos(cycle * MathHelper.TwoPi);
            return Vector2.Lerp(_from, _to, t);
        }
    }
}
