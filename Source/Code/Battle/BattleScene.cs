using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using RoosterGame.UI;

namespace RoosterGame.Battle
{
    // The palenque hosts American Game Fowl versus Malay Game Fowl.
    //   Controls: A/D move, W/Space jump, J peck, K spur kick, S (hold) block.
    public sealed partial class BattleScene
    {
        private enum Phase { Intro, Fight, Finisher, KO, Over }

        private const int ScreenW = 1280, ScreenH = 720;
        private const float FloorY = 592f;
        private const float WallLeft = 40f, WallRight = ScreenW - 40f;

        public Fighter Player { get; } = new Fighter("AMERICAN GAME FOWL", Color.White);
        public Fighter Rival { get; } = new Fighter("MALAY GAME FOWL", Color.White, malay: true);

        /// <summary>Raised once when the fight is decided and the KO animation has played.</summary>
        public event Action<bool> Finished;
        public bool PlayerWon { get; private set; }
        public int Round { get; private set; }

        private Phase _phase;
        private float _phaseTime, _hitStop, _shake;
        private readonly RivalAI _ai = new RivalAI();
        private readonly Random _rng = new Random();
        private readonly List<Particle> _particles = new List<Particle>();
        private readonly List<FloatingText> _texts = new List<FloatingText>();

        private Texture2D _sky, _floorTop, _pixel, _soft, _rooster, _roosterBlock, _roosterKick;
        private Texture2D _malayWalk, _malayKick, _malayGuard, _malayPeck;
        private readonly Texture2D[] _floorFill = new Texture2D[3];
        private PixelFont _font;

        public void Load(ContentManager content, Texture2D rooster, Texture2D roosterBlock, Texture2D roosterKick, Texture2D pixel, Texture2D soft, PixelFont font)
        {
            _sky = content.Load<Texture2D>("Environment/Backgrounds/bg_far");
            _floorTop = content.Load<Texture2D>("Environment/Tiles/arena_top");
            for (int i = 0; i < 3; i++) _floorFill[i] = content.Load<Texture2D>("Environment/Tiles/arena_fill_" + i);
            _rooster = rooster;
            _finisherSheet = content.Load<Texture2D>("Characters/rooster_finisher");
            _malayWalk = content.Load<Texture2D>("Characters/malay_walk");
            _malayKick = content.Load<Texture2D>("Characters/malay_kick");
            _malayGuard = content.Load<Texture2D>("Characters/malay_guard");
            _malayPeck = content.Load<Texture2D>("Characters/malay_peck");
            RemoveMalayBackdrop(_malayPeck);
            RemoveMalayBackdrop(_malayKick);
            RemoveMalayBackdrop(_malayGuard);
            _roosterBlock = roosterBlock;
            _roosterKick = roosterKick;
            _pixel = pixel;
            _soft = soft;
            _font = font;
        }

        // The RGB export has near-black noise outside the silhouette. Keep black
        // feather detail wherever a nearby stitch is bright enough to see.
        private static void RemoveMalayBackdrop(Texture2D sheet)
        {
            int w = sheet.Width, h = sheet.Height;
            var pixels = new Color[w * h];
            sheet.GetData(pixels);
            var visible = new bool[pixels.Length];
            for (int i = 0; i < pixels.Length; i++)
            {
                Color c = pixels[i];
                if (Math.Max(c.R, Math.Max(c.G, c.B)) < 12) continue;
                int x = i % w, y = i / w;
                int left = Math.Max(0, x - 2), right = Math.Min(w - 1, x + 2);
                for (int row = Math.Max(0, y - 2); row <= Math.Min(h - 1, y + 2); row++)
                    Array.Fill(visible, true, row * w + left, right - left + 1);
            }
            for (int i = 0; i < pixels.Length; i++)
                if (!visible[i]) pixels[i] = Color.Transparent;
            sheet.SetData(pixels);
        }

        public void Start()
        {
            Round++;
            Player.Reset(300, FloorY, facingLeft: false);
            Rival.Reset(ScreenW - 300 - Fighter.Width, FloorY, facingLeft: true);
            _ai.Reset();
            _particles.Clear();
            _texts.Clear();
            _phase = Phase.Intro;
            _cleanKicks = 0;
            _finisherLanded = false;
            _phaseTime = 0f;
            _hitStop = _shake = 0f;
        }

        // ------------------------------------------------------------------ update

        public void Update(float dt, InputState input)
        {
            UpdateEffects(dt);
            if (_phase == Phase.Over) return;

            // Accept RT even during the fourth kick's hit stop and recovery.
            if (_phase == Phase.Fight && _cleanKicks == KicksRequired &&
                (input.Pressed(Pad.Finisher) || input.Pressed(Keys.F)))
                StartFinisher();

            _phaseTime += dt;
            if (_phase == Phase.Finisher)
            {
                UpdateFinisher();
                return;
            }
            if (_hitStop > 0) { _hitStop -= dt; return; }

            // Slow motion right after the knockout.
            float simDt = _phase == Phase.KO && _phaseTime < 1.2f ? dt * 0.35f : dt;

            FighterInput playerInput = default, rivalInput = default;
            if (_phase == Phase.Fight)
            {
                playerInput = ReadPlayer(input);
                rivalInput = _ai.Think(Rival, Player, simDt, _rng);
            }
            else if (_phase == Phase.Intro && _phaseTime > 1.9f)
            {
                _phase = Phase.Fight;
                _phaseTime = 0f;
            }

            FaceEachOther();
            Player.Update(playerInput, simDt, FloorY, WallLeft, WallRight);
            Rival.Update(rivalInput, simDt, FloorY, WallLeft, WallRight);
            SeparateBodies();

            if (_phase == Phase.Fight)
            {
                ResolveHit(Player, Rival);
                ResolveHit(Rival, Player);
                if (Player.IsKO || Rival.IsKO)
                {
                    PlayerWon = Rival.IsKO && !Player.IsKO;
                    _phase = Phase.KO;
                    _phaseTime = 0f;
                    _shake = 14f;
                }
            }
            else if (_phase == Phase.KO && _phaseTime > 2.2f)
            {
                _phase = Phase.Over;
                Finished?.Invoke(PlayerWon);
            }
        }

        private static FighterInput ReadPlayer(InputState input) => new FighterInput
        {
            Move = (input.Down(Keys.D, Keys.Right) || input.Down(Pad.Right) ? 1 : 0)
                 - (input.Down(Keys.A, Keys.Left) || input.Down(Pad.Left) ? 1 : 0),
            Jump = input.Pressed(Keys.W, Keys.Up, Keys.Space) || input.Pressed(Pad.Jump),
            Peck = input.Pressed(Keys.J, Keys.Z) || input.Pressed(Pad.Peck),
            Kick = input.Pressed(Keys.K, Keys.X) || input.Pressed(Pad.Kick),
            Block = input.Down(Keys.S, Keys.Down, Keys.L) || input.Down(Pad.BattleBlock)
        };

        private void FaceEachOther()
        {
            if (Player.CanAct) Player.FacingLeft = Rival.Center.X < Player.Center.X;
            if (Rival.CanAct) Rival.FacingLeft = Player.Center.X < Rival.Center.X;
        }

        private void SeparateBodies()
        {
            if (Player.IsKO || Rival.IsKO) return;
            const float minGap = 56f;
            float dx = Rival.Center.X - Player.Center.X;
            bool vertical = Math.Abs(Rival.Center.Y - Player.Center.Y) < Fighter.Height * 0.8f;
            if (!vertical || Math.Abs(dx) >= minGap) return;
            float push = (minGap - Math.Abs(dx)) / 2f * (dx >= 0 ? 1 : -1);
            Player.Position.X = MathHelper.Clamp(Player.Position.X - push, WallLeft, WallRight - Fighter.Width);
            Rival.Position.X = MathHelper.Clamp(Rival.Position.X + push, WallLeft, WallRight - Fighter.Width);
        }

        private void ResolveHit(Fighter attacker, Fighter defender)
        {
            if (defender.IsKO || !attacker.TryGetHitbox(out Rectangle hitbox, out AttackSpec spec)) return;
            if (!hitbox.Intersects(defender.Box)) return;

            attacker.MarkConnected();
            int direction = defender.Center.X >= attacker.Center.X ? 1 : -1;
            HitResult hit = defender.TakeHit(spec, direction);

            bool heavy = spec == AttackSpec.Kick;
            Vector2 at = new Vector2(direction > 0 ? defender.Box.Left : defender.Box.Right, hitbox.Center.Y);
            if (hit.Blocked)
            {
                _hitStop = 0.04f;
                Burst(at, 6, new[] { Color.White, new Color(150, 220, 255) }, 220f);
                _texts.Add(new FloatingText("BLOCK", at + new Vector2(0, -40), new Color(150, 220, 255), 3));
            }
            else
            {
                if (attacker == Player && heavy && _cleanKicks < KicksRequired) _cleanKicks++;
                _hitStop = heavy ? 0.09f : 0.05f;
                _shake = Math.Max(_shake, heavy ? 10f : 4f);
                Burst(at, heavy ? 16 : 9, FeatherColors, heavy ? 420f : 280f);
                _texts.Add(new FloatingText("-" + (int)hit.Damage, at + new Vector2(0, -40),
                                            heavy ? new Color(255, 120, 60) : new Color(255, 230, 120), heavy ? 5 : 4));
            }
            if (hit.KnockedOut) Burst(defender.Center, 30, FeatherColors, 520f);
        }

        private static readonly Color[] FeatherColors =
        {
            new Color(240, 214, 150), new Color(196, 52, 38), new Color(40, 34, 48), new Color(230, 150, 60)
        };

        private void Burst(Vector2 at, int count, Color[] colors, float speed)
        {
            for (int i = 0; i < count; i++)
            {
                float angle = (float)(_rng.NextDouble() * MathHelper.TwoPi);
                float s = speed * (0.4f + (float)_rng.NextDouble() * 0.6f);
                _particles.Add(new Particle
                {
                    Position = at,
                    Velocity = new Vector2(MathF.Cos(angle) * s, MathF.Sin(angle) * s - 150f),
                    Rotation = (float)_rng.NextDouble() * MathHelper.TwoPi,
                    Spin = ((float)_rng.NextDouble() - 0.5f) * 14f,
                    Life = 0.7f + (float)_rng.NextDouble() * 0.6f,
                    Color = colors[_rng.Next(colors.Length)],
                    Size = new Vector2(10 + _rng.Next(8), 4 + _rng.Next(3))
                });
            }
        }

        private void UpdateEffects(float dt)
        {
            _shake = MathF.Max(0f, _shake - 40f * dt);
            for (int i = _particles.Count - 1; i >= 0; i--)
            {
                Particle p = _particles[i];
                p.Age += dt;
                p.Velocity.Y += 600f * dt;
                p.Velocity *= MathF.Exp(-2.5f * dt);   // feathers drift
                p.Position += p.Velocity * dt;
                p.Rotation += p.Spin * dt;
                if (p.Age >= p.Life || p.Position.Y > FloorY + 20) _particles.RemoveAt(i);
                else _particles[i] = p;
            }
            for (int i = _texts.Count - 1; i >= 0; i--)
            {
                FloatingText t = _texts[i];
                t.Age += dt;
                t.Position.Y -= 50f * dt;
                if (t.Age >= 0.9f) _texts.RemoveAt(i);
                else _texts[i] = t;
            }
        }

        // ------------------------------------------------------------------ drawing

        /// <summary>Draws the whole room. Call with no SpriteBatch open; the target is the 1280x720 frame.</summary>
        public void Draw(SpriteBatch sb, float totalTime, bool gamepad)
        {
            var shake = Vector2.Zero;
            if (_shake > 0)
                shake = new Vector2(MathF.Sin(totalTime * 91f), MathF.Cos(totalTime * 73f)) * _shake;
            Matrix world = Matrix.CreateTranslation(MathF.Round(shake.X), MathF.Round(shake.Y), 0f);

            sb.Begin(transformMatrix: world, samplerState: SamplerState.LinearClamp);
            // Overscan the sky so camera shake never exposes an edge.
            sb.Draw(_sky, new Rectangle(-20, -20, ScreenW + 40, ScreenH + 40), new Color(190, 175, 185));
            for (int x = -64; x < ScreenW + 64; x += 64)
            {
                sb.Draw(_floorTop, new Vector2(x, FloorY), Color.White);
                for (int y = (int)FloorY + 64; y < ScreenH + 64; y += 64)
                    sb.Draw(_floorFill[Math.Abs(x / 64 * 7 + y / 64 * 13) % 3], new Vector2(x, y), Color.White);
            }
            // Fighting ring markings on the floor.
            sb.Draw(_soft, new Rectangle(220, (int)FloorY - 18, ScreenW - 440, 40), new Color(255, 220, 150) * 0.18f);

            if (_phase == Phase.Finisher || _finisherLanded)
                DrawFinisher(sb);
            else
            {
                DrawRival(sb);
                Player.Draw(sb, _rooster, _roosterBlock, _roosterKick, _roosterBlock, _pixel, _soft, FloorY);
            }

            foreach (var p in _particles)
            {
                float alpha = 1f - MathHelper.Clamp((p.Age - p.Life * 0.6f) / (p.Life * 0.4f), 0f, 1f);
                sb.Draw(_pixel, p.Position, null, p.Color * alpha, p.Rotation, new Vector2(0.5f), p.Size, SpriteEffects.None, 0f);
            }
            foreach (var t in _texts)
                _font.DrawCentered(sb, t.Text, t.Position, t.Scale, t.Color * (1f - MathF.Max(0, t.Age - 0.5f) / 0.4f));
            sb.End();

            sb.Begin(samplerState: SamplerState.PointClamp);
            DrawVignette(sb);
            DrawHud(sb, totalTime, gamepad);
            sb.End();
        }

        private void DrawVignette(SpriteBatch sb)
        {
            for (int i = 0; i < 6; i++)
            {
                float a = 0.07f * (6 - i) / 6f;
                sb.Draw(_pixel, new Rectangle(0, i * 12, ScreenW, 12), Color.Black * a * 2f);
                sb.Draw(_pixel, new Rectangle(i * 14, 0, 14, ScreenH), Color.Black * a);
                sb.Draw(_pixel, new Rectangle(ScreenW - (i + 1) * 14, 0, 14, ScreenH), Color.Black * a);
            }
        }

        private void DrawHud(SpriteBatch sb, float totalTime, bool gamepad)
        {
            const int barW = 500, barH = 30, top = 52;
            DrawHealthBar(sb, Player, new Rectangle(40, top, barW, barH), rightToLeft: false);
            DrawHealthBar(sb, Rival, new Rectangle(ScreenW - 40 - barW, top, barW, barH), rightToLeft: true);

            _font.Draw(sb, Player.Name, new Vector2(42, top - 30), 3, new Color(255, 230, 170));
            Vector2 rivalName = _font.Measure(Rival.Name, 3);
            _font.Draw(sb, Rival.Name, new Vector2(ScreenW - 42 - rivalName.X, top - 30), 3, new Color(190, 205, 255));

            // Round badge between the bars.
            var badge = new Rectangle(ScreenW / 2 - 52, 30, 104, 64);
            sb.Draw(_pixel, badge, new Color(34, 18, 40));
            Menu.DrawFrame(sb, _pixel, badge, new Color(212, 160, 60), 3);
            _font.DrawCentered(sb, "VS", new Vector2(ScreenW / 2, 52), 4, new Color(255, 214, 92));
            _font.DrawCentered(sb, "ROUND " + Round, new Vector2(ScreenW / 2, 80), 2, new Color(240, 228, 200));

            if (_phase == Phase.Intro || _phase == Phase.Fight)
                DrawFinisherMeter(sb, totalTime, gamepad);
            if (_phase == Phase.Finisher || _finisherLanded)
            {
                _font.DrawCentered(sb, _finisherLanded ? "EL ULTIMO CANTO!" : "FINISHER",
                    new Vector2(ScreenW / 2, 200), _finisherLanded ? 8 : 5, Gold);
                return;
            }

            if (_phase == Phase.Intro)
            {
                string text = _phaseTime < 1.2f ? "ROUND " + Round : "FIGHT!";
                float pop = _phaseTime < 1.2f ? MathHelper.Clamp(_phaseTime * 4f, 0f, 1f) : MathHelper.Clamp((_phaseTime - 1.2f) * 6f, 0f, 1f);
                int scale = (int)MathHelper.Lerp(4, 12, pop);
                _font.DrawCentered(sb, text, new Vector2(ScreenW / 2, 300), scale, new Color(255, 214, 92));
            }
            else if (_phase == Phase.Fight && _phaseTime < 0.6f)
            {
                _font.DrawCentered(sb, "FIGHT!", new Vector2(ScreenW / 2, 300), 12, new Color(255, 214, 92) * (1f - _phaseTime / 0.6f));
            }
            else if (_phase == Phase.KO || _phase == Phase.Over)
            {
                int scale = (int)MathHelper.Lerp(6, 16, MathHelper.Clamp(_phaseTime * 5f, 0f, 1f));
                if (_phase == Phase.Over) scale = 16;
                _font.DrawCentered(sb, "K.O.!", new Vector2(ScreenW / 2, 250), scale, new Color(255, 80, 60));
            }

            _font.DrawCentered(sb, gamepad ? "STICK MOVE   A JUMP   X PECK   Y KICK   LT BLOCK   RT FINISH   MENU PAUSE"
                                           : "A/D MOVE   W JUMP   J PECK   K KICK   S BLOCK   F FINISH   ESC MENU",
                               new Vector2(ScreenW / 2, ScreenH - 22), 2, new Color(255, 240, 210) * 0.85f);
        }

        private void DrawHealthBar(SpriteBatch sb, Fighter f, Rectangle r, bool rightToLeft)
        {
            sb.Draw(_pixel, new Rectangle(r.X - 4, r.Y - 4, r.Width + 8, r.Height + 8), new Color(20, 10, 20));
            sb.Draw(_pixel, r, new Color(70, 20, 24));

            float pct = f.Health / f.MaxHealth;
            float trail = f.ShownHealth / f.MaxHealth;
            Color fill = pct > 0.5f ? Color.Lerp(new Color(240, 200, 60), new Color(90, 200, 90), (pct - 0.5f) * 2f)
                                    : Color.Lerp(new Color(220, 50, 40), new Color(240, 200, 60), pct * 2f);

            DrawBarPart(sb, r, trail, rightToLeft, new Color(255, 245, 220));
            DrawBarPart(sb, r, pct, rightToLeft, fill);
            // Shine on the top half.
            DrawBarPart(sb, new Rectangle(r.X, r.Y + 3, r.Width, r.Height / 3), pct, rightToLeft, Color.White * 0.25f);

            // Tick marks every 10%.
            for (int i = 1; i < 10; i++)
                sb.Draw(_pixel, new Rectangle(r.X + r.Width * i / 10, r.Y, 2, r.Height), Color.Black * 0.25f);
            Menu.DrawFrame(sb, _pixel, new Rectangle(r.X - 4, r.Y - 4, r.Width + 8, r.Height + 8), new Color(212, 160, 60), 3);

            string hp = (int)MathF.Ceiling(f.Health) + "/" + (int)f.MaxHealth;
            Vector2 size = _font.Measure(hp, 2);
            float x = rightToLeft ? r.X + 10 : r.Right - size.X - 10;
            _font.Draw(sb, hp, new Vector2(x, r.Center.Y - size.Y / 2), 2, Color.White);
        }

        private void DrawBarPart(SpriteBatch sb, Rectangle r, float pct, bool rightToLeft, Color c)
        {
            int w = (int)(r.Width * MathHelper.Clamp(pct, 0f, 1f));
            int x = rightToLeft ? r.Right - w : r.X;
            sb.Draw(_pixel, new Rectangle(x, r.Y, w, r.Height), c);
        }

        private struct Particle
        {
            public Vector2 Position, Velocity, Size;
            public float Rotation, Spin, Age, Life;
            public Color Color;
        }

        private struct FloatingText
        {
            public string Text;
            public Vector2 Position;
            public Color Color;
            public int Scale;
            public float Age;
            public FloatingText(string text, Vector2 position, Color color, int scale)
            {
                Text = text; Position = position; Color = color; Scale = scale; Age = 0f;
            }
        }
    }

    // Simple rival brain: closes distance, mixes pecks and kicks, sometimes reads your attack and blocks,
    // and gets more aggressive as it loses health.
    public sealed class RivalAI
    {
        private float _attackCooldown, _blockTimer, _retreatTimer, _hopCooldown;
        private int _lastSeenAttack;

        public void Reset()
        {
            _attackCooldown = 0.6f;
            _blockTimer = _retreatTimer = 0f;
            _hopCooldown = 2f;
            _lastSeenAttack = 0;
        }

        public FighterInput Think(Fighter me, Fighter foe, float dt, Random rng)
        {
            var input = new FighterInput();
            _attackCooldown -= dt; _blockTimer -= dt; _retreatTimer -= dt; _hopCooldown -= dt;

            float dx = foe.Center.X - me.Center.X;
            float dist = MathF.Abs(dx);
            float dir = MathF.Sign(dx);
            float hurt = 1f - me.Health / me.MaxHealth;          // 0 = fresh, 1 = nearly out
            float aggression = 0.5f + 0.4f * hurt;

            // React once to each attack the player starts.
            if (foe.Attack != AttackKind.None && foe.AttackId != _lastSeenAttack)
            {
                _lastSeenAttack = foe.AttackId;
                if (dist < 170 && me.CanAct && rng.NextDouble() < 0.45)
                    _blockTimer = 0.35f + (float)rng.NextDouble() * 0.15f;
            }

            if (_blockTimer > 0) { input.Block = true; return input; }
            if (_retreatTimer > 0) { input.Move = -dir; return input; }
            if (!me.CanAct || foe.IsKO) return input;

            if (dist > 110)
            {
                input.Move = dir;
                if (dist > 380 && _hopCooldown <= 0 && rng.NextDouble() < 0.02)
                {
                    input.Jump = true;
                    _hopCooldown = 2.5f;
                }
            }
            else if (_attackCooldown <= 0)
            {
                double roll = rng.NextDouble();
                if (roll < 0.55) input.Peck = true;
                else if (roll < 0.85) input.Kick = true;
                else _retreatTimer = 0.3f + (float)rng.NextDouble() * 0.3f;
                _attackCooldown = MathHelper.Lerp(1.0f, 0.45f, aggression) + (float)rng.NextDouble() * 0.35f;
            }
            else if (dist < 70)
            {
                input.Move = -dir * 0.6f;   // give itself room to swing
            }
            return input;
        }
    }
}
