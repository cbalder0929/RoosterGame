using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace RoosterGame.Battle
{
    public enum AttackKind { None, Peck, Kick }

    /// <summary>What a fighter wants to do this frame (from the keyboard, the gamepad or the AI).</summary>
    public struct FighterInput
    {
        public float Move;      // -1 .. 1
        public bool Jump, Peck, Kick, Block;
    }

    public sealed class AttackSpec
    {
        public float Windup, Active, Recover;
        public float Damage, Range, Top, Height, Knockback, Hitstun, Lunge;
        public float Total => Windup + Active + Recover;

        // Quick jab with the beak: short reach, fast recovery.
        public static readonly AttackSpec Peck = new AttackSpec
        {
            Windup = 0.10f, Active = 0.10f, Recover = 0.20f,
            Damage = 6, Range = 60, Top = 4, Height = 52, Knockback = 260, Hitstun = 0.24f, Lunge = 120
        };

        // Spur kick: slow, telegraphed, hits hard and far.
        public static readonly AttackSpec Kick = new AttackSpec
        {
            Windup = 0.26f, Active = 0.12f, Recover = 0.34f,
            Damage = 13, Range = 84, Top = 40, Height = 56, Knockback = 520, Hitstun = 0.40f, Lunge = 260
        };
    }

    public readonly struct HitResult
    {
        public readonly float Damage;
        public readonly bool Blocked, KnockedOut;
        public HitResult(float damage, bool blocked, bool ko) { Damage = damage; Blocked = blocked; KnockedOut = ko; }
    }

    // One battling rooster. Position is the top-left of a 64x96 body hitbox (same as the level player).
    public sealed class Fighter
    {
        public const int Width = 64, Height = 96;
        private const float Gravity = 1800f, JumpVelocity = -700f, WalkSpeed = 300f, BlockSpeed = 0f;
        // Shared by level and battle sprites. Collision dimensions stay in world units.
        internal const float VisualScale = 1.29f;
        internal const float DrawHeight = 112f * VisualScale;
        private const int AirFrame = 1;
        private readonly bool _malay;
        private int FrameCount => _malay ? 8 : 6;
        private int IdleFrame => _malay ? 0 : 5;
        private const float WalkFps = 10f;
        private const float BlockDamageScale = 0.2f;

        public string Name;
        public Color Tint;
        public float MaxHealth = 100f;
        public float Health;
        public float ShownHealth;      // trailing "damage" bar
        private float _trailDelay;

        public Vector2 Position, Velocity;
        public bool FacingLeft, Grounded;
        public bool Blocking { get; private set; }
        public bool IsKO => Health <= 0f;

        public AttackKind Attack { get; private set; }
        public int AttackId { get; private set; }      // increments every attack (lets the AI react once)
        private AttackSpec _spec;
        private float _attackTime;
        private bool _attackConnected;

        private float _hitstun, _blockstun, _flash, _blockFlash;
        private float _animTime, _blockTime, _guardRelease;
        private int _frame;
        private float _koTime;

        public Fighter(string name, Color tint, bool malay = false)
        {
            Name = name;
            Tint = tint;
            _malay = malay;
            _frame = IdleFrame;
        }

        public Rectangle Box => new Rectangle((int)MathF.Floor(Position.X), (int)MathF.Floor(Position.Y), Width, Height);
        public Vector2 Center => Position + new Vector2(Width / 2f, Height / 2f);
        public bool CanAct => !IsKO && _hitstun <= 0 && _blockstun <= 0 && Attack == AttackKind.None;
        public bool IsWindingUp => Attack != AttackKind.None && _attackTime < _spec.Windup;
        private int Facing => FacingLeft ? -1 : 1;

        public void Reset(float x, float floorY, bool facingLeft)
        {
            Position = new Vector2(x, floorY - Height);
            Velocity = Vector2.Zero;
            FacingLeft = facingLeft;
            Health = ShownHealth = MaxHealth;
            _animTime = _guardRelease = 0f;
            _frame = IdleFrame;
            Attack = AttackKind.None;
            _hitstun = _blockstun = _flash = _blockFlash = _trailDelay = _koTime = _blockTime = 0f;
            Blocking = false;
            Grounded = true;
        }

        public void Update(FighterInput input, float dt, float floorY, float minX, float maxX)
        {
            _hitstun -= dt; _blockstun -= dt; _flash -= dt; _blockFlash -= dt;
            UpdateHealthTrail(dt);

            if (IsKO)
            {
                _koTime += dt;
                Attack = AttackKind.None;
                Blocking = false;
            }
            else
            {
                Blocking = _blockstun > 0 || (CanAct && input.Block && Grounded);

                if (CanAct && !Blocking)
                {
                    Velocity.X = MathHelper.Clamp(input.Move, -1f, 1f) * WalkSpeed;
                    if (input.Jump && Grounded) { Velocity.Y = JumpVelocity; Grounded = false; }
                    if (input.Peck) StartAttack(AttackKind.Peck, AttackSpec.Peck);
                    else if (input.Kick) StartAttack(AttackKind.Kick, AttackSpec.Kick);
                }
                else if (Blocking && _blockstun <= 0)
                {
                    Velocity.X = BlockSpeed;
                }

                if (Attack != AttackKind.None)
                {
                    float before = _attackTime;
                    _attackTime += dt;
                    // Lunge forward the moment the attack becomes active.
                    if (before < _spec.Windup && _attackTime >= _spec.Windup)
                        Velocity.X = Facing * _spec.Lunge;
                    if (_attackTime >= _spec.Total) Attack = AttackKind.None;
                }
            }

            // Knockback / lunges slide to a stop.
            if (!CanAct || IsKO || Blocking)
            {
                float friction = Grounded ? 9f : 2f;
                Velocity.X *= MathF.Exp(-friction * dt);
            }

            Velocity.Y = MathF.Min(Velocity.Y + Gravity * dt, 1100f);
            Position += Velocity * dt;

            Grounded = false;
            if (Position.Y + Height >= floorY)
            {
                Position.Y = floorY - Height;
                Velocity.Y = 0;
                Grounded = true;
            }
            Position.X = MathHelper.Clamp(Position.X, minX, maxX - Width);

            UpdateAnimation(dt);
        }

        private void StartAttack(AttackKind kind, AttackSpec spec)
        {
            Attack = kind;
            AttackId++;
            _spec = spec;
            _attackTime = 0f;
            _attackConnected = false;
            Velocity.X = 0;
        }

        private void UpdateHealthTrail(float dt)
        {
            if (ShownHealth <= Health) { ShownHealth = Health; return; }
            _trailDelay -= dt;
            if (_trailDelay <= 0) ShownHealth = MathF.Max(Health, ShownHealth - 60f * dt);
        }

        private void UpdateAnimation(float dt)
        {
            // Lower the wings after blocking, without delaying the next action.
            if (_malay && !Blocking && Grounded && CanAct && (_blockTime > 0 || _guardRelease > 0))
            {
                _guardRelease += dt;
                if (_guardRelease >= BlockAnimation.MalayReleaseDuration) _guardRelease = 0;
            }
            else _guardRelease = 0;
            _blockTime = Blocking ? _blockTime + dt : 0f;
            if (!Grounded) { _frame = AirFrame; _animTime = 0; }
            else if (MathF.Abs(Velocity.X) > 20f && CanAct)
            {
                _animTime += dt * WalkFps * MathF.Abs(Velocity.X) / WalkSpeed;
                _frame = (int)_animTime % FrameCount;
            }
            else if (Attack == AttackKind.Kick && _attackTime >= _spec.Windup) _frame = AirFrame;
            else { _frame = IdleFrame; _animTime = 0; }
        }

        /// <summary>The damaging rectangle while the attack is active and hasn't landed yet.</summary>
        public bool TryGetHitbox(out Rectangle hitbox, out AttackSpec spec)
        {
            hitbox = Rectangle.Empty;
            spec = _spec;
            if (Attack == AttackKind.None || _attackConnected) return false;
            if (_attackTime < _spec.Windup || _attackTime > _spec.Windup + _spec.Active) return false;

            Rectangle b = Box;
            int x = FacingLeft ? b.Left - (int)_spec.Range + 8 : b.Right - 8;
            hitbox = new Rectangle(x, b.Top + (int)_spec.Top, (int)_spec.Range, (int)_spec.Height);
            return true;
        }

        public void MarkConnected() => _attackConnected = true;

        /// <summary>Apply a hit coming from <paramref name="direction"/> (+1 = pushed right).</summary>
        public HitResult TakeHit(AttackSpec spec, int direction)
        {
            // Blocking only works when facing the attacker.
            bool facingAttacker = FacingLeft ? direction > 0 : direction < 0;
            bool blocked = Blocking && facingAttacker;

            float damage = blocked ? MathF.Ceiling(spec.Damage * BlockDamageScale) : spec.Damage;
            Health = MathF.Max(0f, Health - damage);
            _trailDelay = 0.45f;

            Attack = AttackKind.None;     // getting hit interrupts your own attack
            if (blocked)
            {
                _blockstun = 0.16f;
                _blockFlash = 0.15f;
                Velocity.X = direction * spec.Knockback * 0.45f;
            }
            else
            {
                _hitstun = spec.Hitstun;
                _flash = 0.18f;
                Velocity.X = direction * spec.Knockback;
                if (spec == AttackSpec.Kick) Velocity.Y = -260f;
            }

            if (IsKO)
            {
                Velocity = new Vector2(direction * 420f, -520f);
                _koTime = 0f;
            }
            return new HitResult(damage, blocked, IsKO);
        }

        // ------------------------------------------------------------------ drawing

        public void Draw(SpriteBatch sb, Texture2D sheet, Texture2D blockSheet, Texture2D kickSheet, Texture2D peckSheet, Texture2D pixel, Texture2D soft, float floorY)
        {
            Rectangle box = Box;

            // Ground shadow shrinks while airborne.
            float air = MathHelper.Clamp((floorY - (box.Bottom)) / 200f, 0f, 1f);
            int shadowW = (int)(90 * VisualScale * (1f - air * 0.5f));
            sb.Draw(soft, new Rectangle(box.Center.X - shadowW / 2, (int)floorY - 10, shadowW, 18), Color.Black * (0.45f * (1f - air * 0.6f)));

            if (sheet == null)
            {
                sb.Draw(pixel, box, Tint);
                return;
            }

            Rectangle src;
            if (!IsKO && Attack == AttackKind.Peck)
            {
                sheet = peckSheet;
                src = _malay ? PeckAnimation.MalaySource(_attackTime) : BlockAnimation.PeckSource(sheet, _attackTime);
            }
            else if (!IsKO && _hitstun <= 0 && (Blocking || _guardRelease > 0))
            {
                sheet = blockSheet;
                src = _malay ? BlockAnimation.MalaySource(_blockTime, _guardRelease) : BlockAnimation.Source(sheet, _blockTime);
            }
            else if (Attack == AttackKind.Kick)
            {
                sheet = kickSheet;
                src = _malay ? KickAnimation.MalaySource(_attackTime) : KickAnimation.Source(sheet, _attackTime);
            }
            else if (_malay)
            {
                // Four columns of 543x362 cells. The second row's feet sit five pixels lower.
                int row = _frame / 4;
                src = new Rectangle((_frame % 4) * 543 + 108, row * 362 + row * 5, 390, 334);
            }
            else
            {
                int width = sheet.Width / FrameCount;
                src = new Rectangle(_frame * width, 0, width, sheet.Height);
            }
            int frameW = src.Width, frameH = src.Height;
            int referenceHeight = frameH;
            if (Attack == AttackKind.Kick)
                referenceHeight = _malay ? KickAnimation.MalayReferenceHeight : KickAnimation.ReferenceHeight;
            float scale = DrawHeight / (float)referenceHeight;
            var scaleV = new Vector2(scale, scale);

            float rotation = 0f;
            var offset = Vector2.Zero;
            int f = Facing;

            if (IsKO)
            {
                float t = MathHelper.Clamp(_koTime / 0.35f, 0f, 1f);
                rotation = -f * MathHelper.PiOver2 * t;     // tip over backwards
                offset.Y = 10f * t;
            }
            else if (Attack == AttackKind.Peck)
            {
                if (_attackTime >= _spec.Windup) offset.X = f * 14f;
            }
            else if (_hitstun > 0) rotation = -f * 0.22f;

            Color color = Tint;
            if (_flash > 0) color = Color.Lerp(Tint, new Color(255, 70, 60), 0.75f);
            if (IsKO) color = Color.Lerp(Tint, Color.Gray, MathHelper.Clamp(_koTime, 0f, 0.6f));

            // Kick wind-up telegraph: a gold glint the defender can learn to read.
            if (Attack == AttackKind.Kick && _attackTime < _spec.Windup)
            {
                float a = 0.35f + 0.35f * MathF.Sin(_attackTime * 60f);
                sb.Draw(soft, new Rectangle(box.Center.X - 70, box.Bottom - 60, 140, 70), new Color(255, 210, 80) * a);
            }

            var origin = new Vector2(frameW / 2f, frameH);
            var position = new Vector2(box.Center.X, box.Bottom + 4) + offset;
            sb.Draw(sheet, position, src, color, rotation, origin, scaleV,
                    FacingLeft ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0f);

            if (Blocking && !IsKO)
            {
                // Feathered guard in front of the body.
                float a = _blockFlash > 0 ? 0.85f : 0.4f;
                int gx = FacingLeft ? box.Left - 26 : box.Right - 6;
                sb.Draw(soft, new Rectangle(gx, box.Top - 4, 32, box.Height), new Color(150, 220, 255) * a);
                sb.Draw(pixel, new Rectangle(gx + 14, box.Top + 6, 4, box.Height - 16), Color.White * a);
            }
        }
    }
}
