using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using RoosterGame.World;

namespace RoosterGame
{
    // Drop-in example showing the whole environment working with a controllable player.
    // Run it as-is to test the level, then move the pieces into your own Game1.
    //   Program.cs:  using var game = new RoosterGame.ExampleGame(); game.Run();
    // Controls: A/D or arrows to run, Space/W/Up to jump, F1 = collision debug, R = respawn.
    public class ExampleGame : Game
    {
        private const int VirtualWidth = 1280, VirtualHeight = 720;

        // Tuned so every jump in level1 is possible (verified by simulation).
        private const float Gravity = 1800f;
        private const float JumpVelocity = -780f;   // apex ~169 px
        private const float RunSpeed = 340f;        // run-jump distance ~295 px
        private const float MaxFallSpeed = 1100f;
        private const float CoyoteTime = 0.10f;     // jump shortly after leaving a ledge
        private const float JumpBuffer = 0.10f;     // jump pressed shortly before landing
        private static readonly Point PlayerSize = new Point(64, 96);  // body hitbox (no tail)
        private const int RoosterDrawHeight = 112;

        // Walk animation: Content/Characters/rooster_walk.png is a 6-frame strip
        // (built from the sprite sheet by Tools/rooster_sheet.py).
        private const int RoosterFrameCount = 6;
        private const float WalkFps = 10f;          // frames per second at full run speed
        private const int IdleFrame = 5;            // legs together = standing pose
        private const int AirFrame = 1;             // one leg tucked = jump/fall pose

        private readonly GraphicsDeviceManager _graphics;
        private SpriteBatch _sb;
        private RenderTarget2D _target;
        private Texture2D _pixel;
        private Texture2D _rooster;   // walk-cycle strip; falls back to a red box if missing
        private float _animTime;
        private int _frame = IdleFrame;

        private Level _level;
        private readonly Camera2D _camera = new Camera2D(VirtualWidth, VirtualHeight);

        private Vector2 _pos, _vel;
        private bool _grounded, _facingLeft, _debug, _inArena;
        private float _coyote, _buffer;
        private KeyboardState _prevKeys;

        public ExampleGame()
        {
            _graphics = new GraphicsDeviceManager(this)
            {
                PreferredBackBufferWidth = VirtualWidth,
                PreferredBackBufferHeight = VirtualHeight
            };
            Content.RootDirectory = "Content";
            IsMouseVisible = true;
            Window.AllowUserResizing = true;
        }

        protected override void LoadContent()
        {
            _sb = new SpriteBatch(GraphicsDevice);
            _target = new RenderTarget2D(GraphicsDevice, VirtualWidth, VirtualHeight);
            _pixel = new Texture2D(GraphicsDevice, 1, 1);
            _pixel.SetData(new[] { Color.White });
            try { _rooster = Content.Load<Texture2D>("Characters/rooster_walk"); } catch (ContentLoadException) { _rooster = null; }

            _level = Level.Load(Content);
            _level.ArenaEntered += () =>
            {
                _inArena = true;
                Window.Title = "Arena reached - start the fight!";   // hook your fight state here
            };
            Respawn();
        }

        private void Respawn()
        {
            _inArena = false;
            _level.ResetArena();
            _pos = new Vector2(_level.Spawn.X, _level.Spawn.Y - PlayerSize.Y);
            _vel = Vector2.Zero;
            _camera.SnapTo(_pos, _level);
        }

        protected override void Update(GameTime gameTime)
        {
            float dt = MathF.Min((float)gameTime.ElapsedGameTime.TotalSeconds, 1f / 30f);
            KeyboardState k = Keyboard.GetState();
            if (k.IsKeyDown(Keys.Escape)) Exit();
            if (Pressed(k, Keys.F1)) _debug = !_debug;
            if (Pressed(k, Keys.R)) Respawn();

            // --- input -> velocity
            float dir = 0;
            if (k.IsKeyDown(Keys.A) || k.IsKeyDown(Keys.Left)) dir -= 1;
            if (k.IsKeyDown(Keys.D) || k.IsKeyDown(Keys.Right)) dir += 1;
            _vel.X = dir * RunSpeed;
            if (dir != 0) _facingLeft = dir < 0;

            _coyote = _grounded ? CoyoteTime : _coyote - dt;
            _buffer = (Pressed(k, Keys.Space) || Pressed(k, Keys.W) || Pressed(k, Keys.Up)) ? JumpBuffer : _buffer - dt;
            if (_buffer > 0 && _coyote > 0)
            {
                _vel.Y = JumpVelocity;
                _buffer = _coyote = 0;
            }
            bool jumpHeld = k.IsKeyDown(Keys.Space) || k.IsKeyDown(Keys.W) || k.IsKeyDown(Keys.Up);
            if (!jumpHeld && _vel.Y < 0) _vel.Y += Gravity * dt;   // short hop when released early

            _vel.Y = MathF.Min(_vel.Y + Gravity * dt, MaxFallSpeed);

            // --- move + collide
            MoveResult r = PlatformerPhysics.Move(_level, ref _pos, ref _vel, PlayerSize, dt);
            _grounded = r.Grounded;
            if (r.TouchedHazard || r.FellOut) Respawn();

            UpdateAnimation(dt);

            _level.Update(PlatformerPhysics.Box(_pos, PlayerSize));
            _camera.Follow(_pos + PlayerSize.ToVector2() / 2f, _level, dt);

            if (_inArena)
            {
                // Arena is locked and the camera is parked on it: run your fight update here.
            }

            _prevKeys = k;
            base.Update(gameTime);
        }

        private void UpdateAnimation(float dt)
        {
            if (!_grounded)
            {
                _frame = AirFrame;
                _animTime = 0f;
            }
            else if (MathF.Abs(_vel.X) > 1f)
            {
                _animTime += dt * WalkFps * MathF.Abs(_vel.X) / RunSpeed;
                _frame = (int)_animTime % RoosterFrameCount;
            }
            else
            {
                _frame = IdleFrame;
                _animTime = 0f;
            }
        }

        private bool Pressed(KeyboardState k, Keys key) => k.IsKeyDown(key) && !_prevKeys.IsKeyDown(key);

        protected override void Draw(GameTime gameTime)
        {
            GraphicsDevice.SetRenderTarget(_target);
            GraphicsDevice.Clear(Color.Black);

            _level.DrawBackground(_sb, _camera);
            _level.DrawWorld(_sb, _camera);

            _sb.Begin(transformMatrix: _camera.Transform, samplerState: SamplerState.LinearClamp);
            DrawPlayer();
            if (_debug)
            {
                _level.DrawDebug(_sb, _pixel);
                _sb.Draw(_pixel, PlatformerPhysics.Box(_pos, PlayerSize), Color.Yellow * 0.35f);
            }
            _sb.End();

            _level.DrawForeground(_sb, _camera);

            // --- scale the 1280x720 frame to the window (letterboxed)
            GraphicsDevice.SetRenderTarget(null);
            GraphicsDevice.Clear(Color.Black);
            var vp = GraphicsDevice.Viewport;
            float scale = MathF.Min(vp.Width / (float)VirtualWidth, vp.Height / (float)VirtualHeight);
            int w = (int)(VirtualWidth * scale), h = (int)(VirtualHeight * scale);
            _sb.Begin(samplerState: SamplerState.LinearClamp);
            _sb.Draw(_target, new Rectangle((vp.Width - w) / 2, (vp.Height - h) / 2, w, h), Color.White);
            _sb.End();

            base.Draw(gameTime);
        }

        private void DrawPlayer()
        {
            Rectangle box = PlatformerPhysics.Box(_pos, PlayerSize);
            if (_rooster == null)
            {
                _sb.Draw(_pixel, box, new Color(181, 38, 30));   // placeholder: rooster red
                return;
            }
            // Sprite faces right; feet line up with the bottom of the hitbox.
            int frameW = _rooster.Width / RoosterFrameCount, frameH = _rooster.Height;
            var src = new Rectangle(_frame * frameW, 0, frameW, frameH);
            int drawW = frameW * RoosterDrawHeight / frameH;
            var dest = new Rectangle(box.Center.X - drawW / 2, box.Bottom - RoosterDrawHeight + 4, drawW, RoosterDrawHeight);
            _sb.Draw(_rooster, dest, src, Color.White, 0f, Vector2.Zero,
                     _facingLeft ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0f);
        }
    }
}
