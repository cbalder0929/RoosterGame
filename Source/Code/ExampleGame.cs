using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using RoosterGame.Battle;
using RoosterGame.UI;
using RoosterGame.World;

namespace RoosterGame
{
    // Main menu -> platforming level -> (walk off the right edge) -> battle room vs. a rival rooster.
    //   Program.cs:  using var game = new RoosterGame.ExampleGame(); game.Run();
    // Level controls: A/D or arrows to run, Space/W/Up to jump, F1 = collision debug, R = respawn, Esc = menu.
    // Battle controls: A/D move, W jump, J peck, K kick, S block, Esc = menu.
    public class ExampleGame : Game
    {
        private enum Screen { MainMenu, Level, Battle }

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

        // Where "Back to level" drops you: on the grass just before the arena.
        private const int ReturnX = 9000;

        private readonly GraphicsDeviceManager _graphics;
        private SpriteBatch _sb;
        private RenderTarget2D _target;
        private Texture2D _pixel, _soft;
        private Texture2D _rooster;   // walk-cycle strip; falls back to a red box if missing
        private PixelFont _font;
        private readonly InputState _input = new InputState();
        private Rectangle _letterbox;
        private float _animTime, _totalTime;
        private int _frame = IdleFrame;

        private Level _level;
        private readonly Camera2D _camera = new Camera2D(VirtualWidth, VirtualHeight);
        private readonly BattleScene _battle = new BattleScene();

        private Vector2 _pos, _vel;
        private bool _grounded, _facingLeft, _debug, _inArena;
        private float _coyote, _buffer;

        // Screens, overlays and fades
        private Screen _screen = Screen.MainMenu;
        private Menu _overlay;                 // pause / results menu drawn on top of the current screen
        private Menu _mainMenu, _controlsMenu, _levelPause, _battlePause, _resultMenu;
        private Menu _rootMenu;                // what the main-menu screen is currently showing
        private float _fade;                   // 0 = clear, 1 = black
        private int _fadeDirection;            // +1 fading out, -1 fading in
        private Action _onFadedOut;
        private int _wins, _losses;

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
            Window.Title = "El Camino al Palenque";
        }

        protected override void LoadContent()
        {
            _sb = new SpriteBatch(GraphicsDevice);
            _target = new RenderTarget2D(GraphicsDevice, VirtualWidth, VirtualHeight);
            _pixel = new Texture2D(GraphicsDevice, 1, 1);
            _pixel.SetData(new[] { Color.White });
            _soft = CreateSoftCircle(GraphicsDevice, 64);
            _font = new PixelFont(_pixel);
            try { _rooster = Content.Load<Texture2D>("Characters/rooster_walk"); } catch (ContentLoadException) { _rooster = null; }

            _level = Level.Load(Content);
            _level.ArenaEntered += () => _inArena = true;
            _battle.Load(Content, _rooster, _pixel, _soft, _font);
            _battle.Finished += OnBattleFinished;

            BuildMenus();
            Respawn();
        }

        private void BuildMenus()
        {
            _mainMenu = new Menu("EL CAMINO AL PALENQUE") { DimBackground = false }
                .Add("START", () => FadeTo(() => { Respawn(); _screen = Screen.Level; }))
                .Add("FIGHT NOW", () => FadeTo(StartBattle))
                .Add("CONTROLS", () => { _rootMenu = _controlsMenu; _controlsMenu.ResetSelection(); })
                .Add("QUIT", Exit);
            _mainMenu.Body.Add("REACH THE END OF THE ROAD");
            _mainMenu.Body.Add("AND DEFEAT THE RIVAL ROOSTER");

            _controlsMenu = new Menu("CONTROLS") { DimBackground = false, OnBack = () => _rootMenu = _mainMenu }
                .Add("BACK", () => _rootMenu = _mainMenu);
            _controlsMenu.Body.AddRange(new[]
            {
                "A / D  OR  ARROWS : MOVE",
                "W / SPACE / UP : JUMP",
                "J : PECK  (FAST)",
                "K : SPUR KICK  (SLOW, STRONG)",
                "S  (HOLD) : BLOCK",
                "ESC : PAUSE MENU"
            });

            _levelPause = new Menu("PAUSED") { OnBack = CloseOverlay }
                .Add("RESUME", CloseOverlay)
                .Add("RESTART LEVEL", () => FadeTo(() => { CloseOverlay(); Respawn(); }))
                .Add("MAIN MENU", GoToMainMenu)
                .Add("QUIT GAME", Exit);

            _battlePause = new Menu("PAUSED") { OnBack = CloseOverlay }
                .Add("RESUME", CloseOverlay)
                .Add("RESTART FIGHT", () => FadeTo(StartBattle))
                .Add("BACK TO LEVEL", () => FadeTo(ReturnToLevel))
                .Add("MAIN MENU", GoToMainMenu)
                .Add("QUIT GAME", Exit);

            _resultMenu = new Menu("")
                .Add("REMATCH", () => FadeTo(StartBattle))
                .Add("BACK TO LEVEL", () => FadeTo(ReturnToLevel))
                .Add("MAIN MENU", GoToMainMenu);

            _rootMenu = _mainMenu;
        }

        // ------------------------------------------------------------------ screen changes

        private void FadeTo(Action whenBlack)
        {
            if (_fadeDirection > 0) return;     // already fading out
            _fadeDirection = 1;
            _onFadedOut = whenBlack;
        }

        private void OpenOverlay(Menu menu)
        {
            _overlay = menu;
            menu.ResetSelection();
            _input.Consume();
        }

        private void CloseOverlay() => _overlay = null;

        private void GoToMainMenu() => FadeTo(() =>
        {
            CloseOverlay();
            _rootMenu = _mainMenu;
            _mainMenu.ResetSelection();
            _screen = Screen.MainMenu;
        });

        private void StartBattle()
        {
            CloseOverlay();
            _battle.Start();
            _screen = Screen.Battle;
        }

        private void ReturnToLevel()
        {
            CloseOverlay();
            _inArena = false;
            _level.ResetArena();
            _pos = new Vector2(ReturnX, _level.Data.GroundY - PlayerSize.Y);
            _vel = Vector2.Zero;
            _facingLeft = false;
            _camera.SnapTo(_pos, _level);
            _screen = Screen.Level;
        }

        private void OnBattleFinished(bool playerWon)
        {
            if (playerWon) _wins++; else _losses++;
            _resultMenu.Title = playerWon ? "VICTORY!" : "DEFEAT";
            _resultMenu.TitleColor = playerWon ? new Color(255, 214, 92) : new Color(255, 90, 70);
            _resultMenu.Body.Clear();
            _resultMenu.Body.Add(playerWon ? "THE PALENQUE IS YOURS" : "YOUR ROOSTER NEEDS A REST");
            _resultMenu.Body.Add("WINS " + _wins + "   LOSSES " + _losses);
            OpenOverlay(_resultMenu);
        }

        private void Respawn()
        {
            _inArena = false;
            _level.ResetArena();
            _pos = new Vector2(_level.Spawn.X, _level.Spawn.Y - PlayerSize.Y);
            _vel = Vector2.Zero;
            _camera.SnapTo(_pos, _level);
        }

        // ------------------------------------------------------------------ update

        protected override void Update(GameTime gameTime)
        {
            float dt = MathF.Min((float)gameTime.ElapsedGameTime.TotalSeconds, 1f / 30f);
            _totalTime += dt;
            _input.Update(_letterbox, VirtualWidth, VirtualHeight);

            if (UpdateFade(dt)) { base.Update(gameTime); return; }

            switch (_screen)
            {
                case Screen.MainMenu:
                    // Slow pan across the level behind the title.
                    _camera.Position.X = (MathF.Sin(_totalTime * 0.05f) * 0.5f + 0.5f) * (_level.Width - VirtualWidth);
                    _rootMenu.Update(_input, dt);
                    break;

                case Screen.Level:
                    if (_overlay != null) _overlay.Update(_input, dt);
                    else if (_input.Pressed(Keys.Escape, Keys.P)) OpenOverlay(_levelPause);
                    else UpdateLevel(dt);
                    break;

                case Screen.Battle:
                    if (_overlay != null)
                    {
                        _overlay.Update(_input, dt);
                        if (_overlay == _resultMenu) _battle.Update(dt, _input);   // let feathers settle
                    }
                    else if (_input.Pressed(Keys.Escape, Keys.P)) OpenOverlay(_battlePause);
                    else _battle.Update(dt, _input);
                    break;
            }
            base.Update(gameTime);
        }

        /// <summary>Returns true while the screen is fading out (input is ignored then).</summary>
        private bool UpdateFade(float dt)
        {
            if (_fadeDirection == 0) return false;
            _fade += _fadeDirection * dt / 0.35f;
            if (_fadeDirection > 0 && _fade >= 1f)
            {
                _fade = 1f;
                _fadeDirection = -1;
                Action action = _onFadedOut;
                _onFadedOut = null;
                action?.Invoke();
                _input.Consume();
            }
            else if (_fadeDirection < 0 && _fade <= 0f)
            {
                _fade = 0f;
                _fadeDirection = 0;
            }
            return _fadeDirection > 0;
        }

        private void UpdateLevel(float dt)
        {
            if (_input.Pressed(Keys.F1)) _debug = !_debug;
            if (_input.Pressed(Keys.R)) Respawn();

            // --- input -> velocity
            float dir = 0;
            if (_input.Down(Keys.A, Keys.Left)) dir -= 1;
            if (_input.Down(Keys.D, Keys.Right)) dir += 1;
            _vel.X = dir * RunSpeed;
            if (dir != 0) _facingLeft = dir < 0;

            _coyote = _grounded ? CoyoteTime : _coyote - dt;
            _buffer = _input.Pressed(Keys.Space, Keys.W, Keys.Up) ? JumpBuffer : _buffer - dt;
            if (_buffer > 0 && _coyote > 0)
            {
                _vel.Y = JumpVelocity;
                _buffer = _coyote = 0;
            }
            bool jumpHeld = _input.Down(Keys.Space, Keys.W, Keys.Up);
            if (!jumpHeld && _vel.Y < 0) _vel.Y += Gravity * dt;   // short hop when released early

            _vel.Y = MathF.Min(_vel.Y + Gravity * dt, MaxFallSpeed);

            // --- move + collide
            MoveResult r = PlatformerPhysics.Move(_level, ref _pos, ref _vel, PlayerSize, dt);
            _grounded = r.Grounded;
            if (r.TouchedHazard || r.FellOut) Respawn();

            UpdateAnimation(dt);

            _level.Update(PlatformerPhysics.Box(_pos, PlayerSize));
            _camera.Follow(_pos + PlayerSize.ToVector2() / 2f, _level, dt);

            // Reached the right edge of the level -> into the battle room.
            if (_pos.X + PlayerSize.X >= _level.Width - 4)
                FadeTo(StartBattle);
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

        // ------------------------------------------------------------------ draw

        protected override void Draw(GameTime gameTime)
        {
            GraphicsDevice.SetRenderTarget(_target);
            GraphicsDevice.Clear(Color.Black);

            switch (_screen)
            {
                case Screen.MainMenu: DrawMainMenu(); break;
                case Screen.Level: DrawLevel(); break;
                case Screen.Battle: _battle.Draw(_sb, _totalTime); break;
            }

            _sb.Begin(samplerState: SamplerState.PointClamp);
            if (_overlay != null) _overlay.Draw(_sb, _pixel, _font);
            if (_fade > 0) _sb.Draw(_pixel, new Rectangle(0, 0, VirtualWidth, VirtualHeight), Color.Black * _fade);
            _sb.End();

            // --- scale the 1280x720 frame to the window (letterboxed)
            GraphicsDevice.SetRenderTarget(null);
            GraphicsDevice.Clear(Color.Black);
            var vp = GraphicsDevice.Viewport;
            float scale = MathF.Min(vp.Width / (float)VirtualWidth, vp.Height / (float)VirtualHeight);
            int w = (int)(VirtualWidth * scale), h = (int)(VirtualHeight * scale);
            _letterbox = new Rectangle((vp.Width - w) / 2, (vp.Height - h) / 2, w, h);
            _sb.Begin(samplerState: SamplerState.LinearClamp);
            _sb.Draw(_target, _letterbox, Color.White);
            _sb.End();

            base.Draw(gameTime);
        }

        private void DrawMainMenu()
        {
            _level.DrawBackground(_sb, _camera);
            _level.DrawWorld(_sb, _camera);
            _level.DrawForeground(_sb, _camera);
            _sb.Begin(samplerState: SamplerState.PointClamp);
            _sb.Draw(_pixel, new Rectangle(0, 0, VirtualWidth, VirtualHeight), Color.Black * 0.35f);
            _rootMenu.Draw(_sb, _pixel, _font);
            _font.DrawCentered(_sb, "UP/DOWN TO CHOOSE   ENTER TO SELECT", new Vector2(VirtualWidth / 2, VirtualHeight - 24), 2,
                               new Color(255, 240, 210) * 0.8f);
            _sb.End();
        }

        private void DrawLevel()
        {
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

            if (_inArena && _overlay == null)
            {
                _sb.Begin(samplerState: SamplerState.PointClamp);
                float pulse = 0.65f + 0.35f * MathF.Sin(_totalTime * 5f);
                _font.DrawCentered(_sb, "THE PALENQUE AWAITS - KEEP WALKING RIGHT >", new Vector2(VirtualWidth / 2, 130), 3,
                                   new Color(255, 214, 92) * pulse);
                _sb.End();
            }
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

        private static Texture2D CreateSoftCircle(GraphicsDevice device, int size)
        {
            var tex = new Texture2D(device, size, size);
            var data = new Color[size * size];
            float r = size / 2f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r)) / r;
                    float a = MathHelper.Clamp(1f - d, 0f, 1f);
                    a *= a;
                    data[y * size + x] = Color.White * a;   // premultiplied alpha
                }
            tex.SetData(data);
            return tex;
        }
    }
}
