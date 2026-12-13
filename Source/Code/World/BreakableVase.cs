using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace RoosterGame.World
{
    // A glowing clay vase (one in the training area, one at the end of the road). Hit it once to shatter it
    // (its own texture is cut into flying shards); the game then fades into the battle.
    public sealed class BreakableVase
    {
        private const int Scale = 2;          // olla.png is 64x64, drawn at 128x128
        private const int ShardGrid = 4;      // 4x4 pieces of the texture

        private static readonly Color GlowColor = new Color(255, 186, 70);

        /// <summary>Premultiplied additive: the soft-circle texture already carries its falloff in RGB.</summary>
        public static readonly BlendState GlowBlend = new BlendState
        {
            ColorSourceBlend = Blend.One, ColorDestinationBlend = Blend.One,
            AlphaSourceBlend = Blend.One, AlphaDestinationBlend = Blend.One
        };
        private static readonly Color[] DustColors =
        {
            new Color(176, 92, 52), new Color(140, 66, 38), new Color(226, 150, 92), new Color(255, 214, 120)
        };

        private readonly Texture2D _tex;
        private Vector2 _position;            // top-left, world pixels
        private readonly List<Rectangle> _shardSources = new List<Rectangle>();
        private readonly List<Piece> _shards = new List<Piece>();
        private readonly List<Piece> _sparks = new List<Piece>();
        private readonly Random _rng = new Random(7);
        private float _sparkTimer, _wobble, _flash, _appear = 1f;   // _appear: 0 -> 1 while dropping in

        public bool Broken { get; private set; }
        public float BrokenTime { get; private set; }

        public BreakableVase(Texture2D texture, float centerX, float floorY)
        {
            _tex = texture;
            _position = new Vector2(MathF.Round(centerX - texture.Width * Scale / 2f), floorY - texture.Height * Scale);

            // Only keep texture pieces that actually contain clay.
            var data = new Color[texture.Width * texture.Height];
            texture.GetData(data);
            int sw = texture.Width / ShardGrid, sh = texture.Height / ShardGrid;
            for (int gy = 0; gy < ShardGrid; gy++)
                for (int gx = 0; gx < ShardGrid; gx++)
                {
                    int solid = 0;
                    for (int y = gy * sh; y < (gy + 1) * sh; y++)
                        for (int x = gx * sw; x < (gx + 1) * sw; x++)
                            if (data[y * texture.Width + x].A > 128) solid++;
                    if (solid > sw * sh / 5) _shardSources.Add(new Rectangle(gx * sw, gy * sh, sw, sh));
                }
        }

        public Rectangle Box => new Rectangle((int)_position.X, (int)_position.Y, _tex.Width * Scale, _tex.Height * Scale);
        public Vector2 Center => _position + new Vector2(_tex.Width, _tex.Height) * Scale / 2f;

        public void Reset()
        {
            Broken = false;
            BrokenTime = 0f;
            _wobble = _flash = 0f;
            _appear = 1f;
            _shards.Clear();
            _sparks.Clear();
        }

        /// <summary>Puts an intact vase on <paramref name="floorY"/>, centred on <paramref name="centerX"/>.</summary>
        public void PlaceAt(float centerX, float floorY)
        {
            Reset();
            _position = new Vector2(MathF.Round(centerX - _tex.Width * Scale / 2f), floorY - _tex.Height * Scale);
        }

        /// <summary>Pops the vase in: it drops from above with a burst of light.</summary>
        public void Appear()
        {
            _appear = 0f;
            _flash = 1f;
        }

        /// <summary>Breaks the vase if the attack hitbox touches it. Direction +1 = hit from the left.</summary>
        public bool TryHit(Rectangle hitbox, int direction)
        {
            if (Broken || _appear < 1f || !hitbox.Intersects(Box)) return false;
            Broken = true;
            BrokenTime = 0f;
            _flash = 1f;

            Rectangle box = Box;
            foreach (Rectangle src in _shardSources)
            {
                var at = new Vector2(box.X + (src.X + src.Width / 2f) * Scale, box.Y + (src.Y + src.Height / 2f) * Scale);
                Vector2 away = at - Center;
                if (away != Vector2.Zero) away.Normalize();
                float speed = 220f + (float)_rng.NextDouble() * 260f;
                _shards.Add(new Piece
                {
                    Position = at,
                    Velocity = away * speed + new Vector2(direction * 160f, -320f - (float)_rng.NextDouble() * 240f),
                    Spin = ((float)_rng.NextDouble() - 0.5f) * 16f,
                    Life = 1.6f,
                    Source = src,
                    Color = Color.White
                });
            }
            for (int i = 0; i < 28; i++)
            {
                float angle = (float)(_rng.NextDouble() * MathHelper.TwoPi);
                float s = 120f + (float)_rng.NextDouble() * 320f;
                _shards.Add(new Piece
                {
                    Position = Center,
                    Velocity = new Vector2(MathF.Cos(angle) * s, MathF.Sin(angle) * s - 200f),
                    Spin = ((float)_rng.NextDouble() - 0.5f) * 12f,
                    Life = 0.6f + (float)_rng.NextDouble() * 0.6f,
                    Size = 4 + _rng.Next(6),
                    Color = DustColors[_rng.Next(DustColors.Length)]
                });
            }
            return true;
        }

        /// <summary>Little wobble when the player is close (it "wants" to be hit).</summary>
        public void Nudge() { if (!Broken) _wobble = MathF.Max(_wobble, 0.25f); }

        public void Update(float dt, float floorY)
        {
            _appear = MathF.Min(1f, _appear + dt / 0.45f);
            _flash = MathF.Max(0f, _flash - dt * 3f);
            _wobble = MathF.Max(0f, _wobble - dt);
            if (Broken) BrokenTime += dt;

            // Rising glowing embers while intact (and landed).
            if (!Broken && _appear >= 1f)
            {
                _sparkTimer -= dt;
                while (_sparkTimer <= 0f)
                {
                    _sparkTimer += 0.07f;
                    Rectangle b = Box;
                    _sparks.Add(new Piece
                    {
                        Position = new Vector2(b.X + 20 + (float)_rng.NextDouble() * (b.Width - 40), b.Y + 30 + (float)_rng.NextDouble() * 30f),
                        Velocity = new Vector2(((float)_rng.NextDouble() - 0.5f) * 30f, -50f - (float)_rng.NextDouble() * 60f),
                        Life = 1.2f + (float)_rng.NextDouble() * 1.2f,
                        Size = 3 + _rng.Next(3),
                        Spin = (float)_rng.NextDouble() * MathHelper.TwoPi,   // phase for the sway
                        Color = Color.Lerp(GlowColor, Color.White, (float)_rng.NextDouble() * 0.6f)
                    });
                }
            }

            for (int i = _sparks.Count - 1; i >= 0; i--)
            {
                Piece p = _sparks[i];
                p.Age += dt;
                p.Position += p.Velocity * dt + new Vector2(MathF.Sin(p.Age * 4f + p.Spin) * 12f * dt, 0f);
                if (p.Age >= p.Life) _sparks.RemoveAt(i); else _sparks[i] = p;
            }

            for (int i = _shards.Count - 1; i >= 0; i--)
            {
                Piece p = _shards[i];
                p.Age += dt;
                p.Velocity.Y += 1400f * dt;
                p.Position += p.Velocity * dt;
                p.Rotation += p.Spin * dt;
                if (p.Position.Y > floorY - 6 && p.Velocity.Y > 0)
                {
                    // Bounce and skid along the arena floor.
                    p.Position.Y = floorY - 6;
                    p.Velocity.Y *= -0.3f;
                    p.Velocity.X *= 0.6f;
                    p.Spin *= 0.5f;
                }
                if (p.Age >= p.Life) _shards.RemoveAt(i); else _shards[i] = p;
            }
        }

        /// <summary>Additive halo + light column. Draw before the vase with BlendState.Additive and the camera transform.</summary>
        public void DrawGlow(SpriteBatch sb, Texture2D soft, float time)
        {
            Vector2 c = Center;
            float pulse = 0.75f + 0.25f * MathF.Sin(time * 3f);
            float fade = Broken ? MathHelper.Clamp(1f - BrokenTime * 2f, 0f, 1f) : 1f;
            float a = pulse * fade;

            if (fade > 0f)
            {
                sb.Draw(soft, CenteredRect(c + new Vector2(0, 10), 440, 360), GlowColor * (0.55f * a));
                sb.Draw(soft, CenteredRect(c + new Vector2(0, 10), 240, 210), GlowColor * (0.75f * a));
                // Soft beam rising out of the vase's mouth.
                sb.Draw(soft, CenteredRect(new Vector2(c.X, Box.Top - 140), 130, 480), GlowColor * (0.55f * a));
                sb.Draw(soft, CenteredRect(new Vector2(c.X, Box.Top - 70), 56, 300), new Color(255, 240, 200) * (0.45f * a));
            }
            if (_flash > 0f)
                sb.Draw(soft, CenteredRect(c, (int)(500 * (1.4f - _flash * 0.4f)), (int)(400 * (1.4f - _flash * 0.4f))),
                        new Color(255, 230, 170) * _flash);

            foreach (Piece s in _sparks)
            {
                float life = 1f - s.Age / s.Life;
                int glow = s.Size * 5;
                sb.Draw(soft, CenteredRect(s.Position, glow, glow), GlowColor * (0.6f * life));
            }
        }

        /// <summary>Vase body, embers and shards. Draw with PointClamp and the camera transform.</summary>
        public void Draw(SpriteBatch sb, Texture2D pixel, float time)
        {
            foreach (Piece s in _sparks)
            {
                float life = 1f - s.Age / s.Life;
                sb.Draw(pixel, CenteredRect(s.Position, s.Size, s.Size), s.Color * life);
            }

            if (!Broken)
            {
                float tilt = _wobble > 0 ? MathF.Sin(time * 40f) * 0.06f * (_wobble / 0.25f) : 0f;
                var origin = new Vector2(_tex.Width / 2f, _tex.Height);
                // While appearing: fall in from above, then a quick squash on landing.
                float fall = 1f - MathF.Min(1f, _appear / 0.7f);
                var bottom = new Vector2(Center.X, Box.Bottom - fall * fall * 320f);
                var size = new Vector2(Scale);
                if (_appear > 0.7f && _appear < 1f)
                {
                    float squash = MathF.Sin((_appear - 0.7f) / 0.3f * MathF.PI) * 0.2f;
                    size.X *= 1f + squash;
                    size.Y *= 1f - squash;
                }
                // Warm inner light tint that breathes with the glow.
                float pulse = 0.5f + 0.5f * MathF.Sin(time * 3f);
                Color tint = Color.Lerp(Color.White, new Color(255, 225, 170), pulse * 0.5f);
                sb.Draw(_tex, bottom, null, tint, tilt, origin, size, SpriteEffects.None, 0f);
            }

            foreach (Piece p in _shards)
            {
                float alpha = MathHelper.Clamp((p.Life - p.Age) / 0.3f, 0f, 1f);
                if (p.Source != Rectangle.Empty)
                    sb.Draw(_tex, p.Position, p.Source, Color.White * alpha, p.Rotation,
                            new Vector2(p.Source.Width / 2f, p.Source.Height / 2f), Scale, SpriteEffects.None, 0f);
                else
                    sb.Draw(pixel, p.Position, null, p.Color * alpha, p.Rotation, new Vector2(0.5f), p.Size, SpriteEffects.None, 0f);
            }
        }

        private static Rectangle CenteredRect(Vector2 c, int w, int h) => new Rectangle((int)(c.X - w / 2f), (int)(c.Y - h / 2f), w, h);

        private struct Piece
        {
            public Vector2 Position, Velocity;
            public float Rotation, Spin, Age, Life;
            public int Size;
            public Rectangle Source;   // empty = dust particle
            public Color Color;
        }
    }
}
