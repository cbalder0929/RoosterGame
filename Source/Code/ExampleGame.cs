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
    // Main menu -> level select -> platforming level -> (break a glowing vase) -> battle against Malay Game Fowl.
    // Level 1 (level1.json) is the short training road: a vase drops in right after the how-to-play training is done.
    // Level 2 (level2.json) is the long road (~2 min): moving platforms, lamp-post checkpoints and cempasuchil to collect.
    // Both end in the arena, where a glowing vase waits at the far right of the road.
    //   Program.cs:  using var game = new RoosterGame.ExampleGame(); game.Run();
    // Level controls: A/D or arrows to run, Space/W/Up to jump, J peck, K kick, S block,
    //                 F1 = collision debug, R = respawn, Esc = menu.
    // Battle controls: A/D move, W jump, J peck, K kick, S block, Esc = menu.
    // Gamepad (both): left stick / D-pad move, A jump, X peck, Y or B kick, LT / bumpers block,
    //                 Menu = pause, View = respawn (level only). See Pad in UI/InputState.cs.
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

        // Walk animation: Content/Characters/rooster_walk.png is a 6-frame strip
        // (built from the sprite sheet by Tools/rooster_sheet.py).
        private const int RoosterFrameCount = 6;
        private const float WalkFps = 10f;          // frames per second at full run speed
        private const int IdleFrame = 5;            // legs together = standing pose
        private const int AirFrame = 1;             // one leg tucked = jump/fall pose

        // Where "Back to level" drops you: on the grass just before the arena.
        private const int ReturnBeforeArena = 216;

        // Level files, in the order the level select lists them.
        private static readonly (string Path, string Label, string Blurb)[] LevelFiles =
        {
            ("Content/Levels/level1.json", "1  EL CAMINO",     "1 - TRAINING ROAD  (ABOUT 1 MIN)"),
            ("Content/Levels/level2.json", "2  CAMINO LARGO",  "2 - THE LONG ROAD  (ABOUT 2 MIN)"),
        };
        private static readonly string[] LevelTitles = { "LEVEL 1: EL CAMINO", "LEVEL 2: EL CAMINO LARGO" };

        // Cempasuchil pickups and checkpoints (level 2).
        private const float FlowerScale = 0.55f;
        private const float CollectAnimTime = 0.45f;
        private const float ToastTime = 2.4f;

        // The glowing vase sits this far from the right end of the level.
        private const int VaseFromRightEdge = 130;
        private const float VasePromptDistance = 420f;   // show "attack the vase" within this range
        private const float VaseBreakToBattle = 1.1f;    // seconds of shattering before the fade
        private const float TrainingVaseAhead = 320f;    // training vase drops this far in front of the rooster

        private readonly GraphicsDeviceManager _graphics;
        private SpriteBatch _sb;
        private RenderTarget2D _target;
        private Texture2D _pixel, _soft;
        private Texture2D _rooster;   // walk-cycle strip; falls back to a red box if missing
        private Texture2D _roosterBlock, _roosterKick;
        private PixelFont _font;
        private readonly InputState _input = new InputState();
        private Rectangle _letterbox;
        private float _animTime, _totalTime;
        private int _frame = IdleFrame;

        private Level[] _levels;
        private Level _level;                  // the level being played (one of _levels)
        private int _levelIndex;
        private MovingPlatform _riding;        // moving platform under the rooster's feet
        private int _checkpoint = -1;          // furthest lamp post lit (-1 = level start)
        private bool[] _collected = Array.Empty<bool>();
        private float[] _collectedAt = Array.Empty<float>();
        private int _flowers;
        private float _levelTime;              // stopwatch from the start of the level to the arena
        private string _toast;
        private float _toastTimer;
        private Texture2D _flowerTex;
        private readonly Camera2D _camera = new Camera2D(VirtualWidth, VirtualHeight);
        private readonly BattleScene _battle = new BattleScene();

        private Vector2 _pos, _vel;
        private bool _grounded, _facingLeft, _debug, _inArena;
        private float _coyote, _buffer;

        // Level attacks (same timings as the battle) - used to break the vase.
        private AttackKind _attack;
        private AttackSpec _attackSpec;
        private float _attackTime;
        private bool _blocking;
        private float _blockTime;     // how long the current block has been held

        private BreakableVase _vase;           // end of the road
        private BreakableVase _trainingVase;   // appears once the tutorial is finished
        private bool _trainingVaseShown;
        private readonly TutorialHud _tutorial = new TutorialHud();

        // Screens, overlays and fades
        private Screen _screen = Screen.MainMenu;
        private Menu _overlay;                 // pause / results menu drawn on top of the current screen
        private Menu _mainMenu, _levelSelect, _controlsMenu, _levelPause, _battlePause, _resultMenu;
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
            _roosterKick = Content.Load<Texture2D>("Characters/rooster_kick");
            _roosterBlock = Content.Load<Texture2D>("Characters/rooster_block");

            _levels = Array.ConvertAll(LevelFiles, f => Level.Load(Content, f.Path));
            foreach (Level level in _levels) level.ArenaEntered += OnArenaEntered;
            _level = _levels[0];
            _flowerTex = Content.Load<Texture2D>("Environment/Decor/cempasuchil");
            _vase = new BreakableVase(Content.Load<Texture2D>("Environment/Decor/olla"),
                                      _level.Width - VaseFromRightEdge, _level.Data.GroundY);
            _trainingVase = new BreakableVase(Content.Load<Texture2D>("Environment/Decor/olla"), _level.Spawn.X, _level.Data.GroundY);
            _battle.Load(Content, _rooster, _roosterBlock, _roosterKick, _pixel, _soft, _font);
            _battle.Finished += OnBattleFinished;

            BuildMenus();
            SelectLevel(0);
            RestartLevel();
        }

        /// <summary>Switches which level is loaded (does not reset the rooster; call RestartLevel after).</summary>
        private void SelectLevel(int index)
        {
            _levelIndex = index;
            _level = _levels[index];
            _vase.PlaceAt(_level.Width - VaseFromRightEdge, _level.Data.GroundY);
            _collected = new bool[_level.Data.Collectibles.Count];
            _collectedAt = new float[_collected.Length];
        }

        /// <summary>Fresh run of the current level: back to the start, checkpoints and flowers reset.</summary>
        private void RestartLevel()
        {
            _checkpoint = -1;
            Array.Clear(_collected);
            _flowers = 0;
            _levelTime = 0f;
            _toast = null;
            _level.ResetPlatforms();
            Respawn();
        }

        /// <summary>Level select / restart: a fresh run, plus the tutorial (level 1) or the level's title card.</summary>
        private void BeginLevel(int index)
        {
            CloseOverlay();
            SelectLevel(index);
            RestartLevel();
            if (_level.Data.Tutorial) _tutorial.Start();
            else
            {
                _tutorial.Stop();
                ShowToast(LevelTitles[index]);
            }
            _screen = Screen.Level;
        }

        private void ShowToast(string text)
        {
            _toast = text;
            _toastTimer = ToastTime;
        }

        private void OnArenaEntered()
        {
            _inArena = true;
            if (!_level.Data.Tutorial) ShowToast("PALENQUE REACHED IN " + FormatTime(_levelTime));
        }

        private static string FormatTime(float seconds)
        {
            int s = (int)seconds;
            return $"{s / 60}:{s % 60:00}";
        }

        private void BuildMenus()
        {
            _mainMenu = new Menu("EL CAMINO AL PALENQUE") { DimBackground = false }
                .Add("START", () => { _rootMenu = _levelSelect; _levelSelect.ResetSelection(); })
                .Add("FIGHT NOW", () => FadeTo(StartBattle))
                .Add("CONTROLS", () => { _rootMenu = _controlsMenu; _controlsMenu.ResetSelection(); })
                .Add("QUIT", Exit);
            _mainMenu.Body.Add("PLAY AS " + _battle.Player.Name);
            _mainMenu.Body.Add("DEFEAT " + _battle.Rival.Name);

            _levelSelect = new Menu("SELECT LEVEL") { DimBackground = false, OnBack = () => _rootMenu = _mainMenu };
            for (int i = 0; i < LevelFiles.Length; i++)
            {
                int index = i;
                _levelSelect.Add(LevelFiles[i].Label, () => FadeTo(() => BeginLevel(index)));
                _levelSelect.Body.Add(LevelFiles[i].Blurb);
            }
            _levelSelect.Add("BACK", () => _rootMenu = _mainMenu);

            _controlsMenu = new Menu("CONTROLS") { DimBackground = false, OnBack = () => _rootMenu = _mainMenu }
                .Add("BACK", () => _rootMenu = _mainMenu);

            _levelPause = new Menu("PAUSED") { OnBack = CloseOverlay }
                .Add("RESUME", CloseOverlay)
                .Add("RESTART LEVEL", () => FadeTo(() => BeginLevel(_levelIndex)))
                .Add("LEVEL SELECT", GoToLevelSelect)
                .Add("MAIN MENU", GoToMainMenu)
                .Add("QUIT GAME", Exit);

            _battlePause = new Menu("PAUSED") { OnBack = CloseOverlay }
                .Add("RESUME", CloseOverlay)
                .Add("RESTART FIGHT", () => FadeTo(StartBattle))
                .Add("BACK TO LEVEL", () => FadeTo(ReturnToLevel))
                .Add("MAIN MENU", GoToMainMenu)
                .Add("QUIT GAME", Exit);

            _rootMenu = _mainMenu;
        }

        /// <summary>Win -> "NEXT LEVEL" is offered when there is one.</summary>
        private Menu BuildResultMenu(bool playerWon)
        {
            var menu = new Menu("");
            if (playerWon && _levelIndex + 1 < _levels.Length)
                menu.Add("NEXT LEVEL", () => FadeTo(() => BeginLevel(_levelIndex + 1)));
            return menu.Add("REMATCH", () => FadeTo(StartBattle))
                       .Add("BACK TO LEVEL", () => FadeTo(ReturnToLevel))
                       .Add("LEVEL SELECT", GoToLevelSelect)
                       .Add("MAIN MENU", GoToMainMenu);
        }

        private static readonly string[] KeyboardControls =
        {
            "A / D  OR  ARROWS : MOVE",
            "W / SPACE / UP : JUMP",
            "J : PECK  (FAST)",
            "K : SPUR KICK  (SLOW, STRONG)",
            "S  (HOLD) : BLOCK",
            "F : FINISH AFTER 4 CLEAN KICKS",
            "ESC : PAUSE MENU"
        };

        private static readonly string[] GamepadControls =
        {
            "LEFT STICK / D-PAD : MOVE",
            "A : JUMP",
            "X : PECK  (FAST)",
            "Y / B : SPUR KICK  (STRONG)",
            "LT / RB / LB  (HOLD) : BLOCK",
            "RT : FINISH AFTER 4 CLEAN KICKS",
            "MENU BUTTON : PAUSE MENU"
        };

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

        private void GoToLevelSelect() => FadeTo(() =>
        {
            CloseOverlay();
            _rootMenu = _levelSelect;
            _levelSelect.ResetSelection();
            _screen = Screen.MainMenu;
        });

        private void StartBattle()
        {
            CloseOverlay();
            _tutorial.Stop();
            _battle.Start();
            _screen = Screen.Battle;
        }

        private void ReturnToLevel()
        {
            CloseOverlay();
            _inArena = false;
            _level.ResetArena();
            _vase.Reset();
            HideTrainingVase();
            _pos = new Vector2(_level.ArenaBounds.Left - ReturnBeforeArena, _level.Data.GroundY - PlayerSize.Y);
            _vel = Vector2.Zero;
            _riding = null;
            _facingLeft = false;
            _attack = AttackKind.None;
            _blocking = false;
            _camera.SnapTo(_pos, _level);
            _screen = Screen.Level;
        }

        private void OnBattleFinished(bool playerWon)
        {
            if (playerWon) _wins++; else _losses++;
            _resultMenu = BuildResultMenu(playerWon);
            _resultMenu.Title = playerWon ? "VICTORY!" : "DEFEAT";
            _resultMenu.TitleColor = playerWon ? new Color(255, 214, 92) : new Color(255, 90, 70);
            _resultMenu.Body.Clear();
            var winner = playerWon ? _battle.Player : _battle.Rival;
            _resultMenu.Body.Add(winner.Name + " WINS!");
            _resultMenu.Body.Add("WINS " + _wins + "   LOSSES " + _losses);
            OpenOverlay(_resultMenu);
        }

        private void Respawn()
        {
            _inArena = false;
            _level.ResetArena();
            _vase.Reset();
            HideTrainingVase();
            if (_checkpoint >= 0)
            {
                PointData cp = _level.Data.Checkpoints[_checkpoint];
                _pos = new Vector2(cp.X - PlayerSize.X / 2f, cp.Y - PlayerSize.Y);
            }
            else _pos = new Vector2(_level.Spawn.X, _level.Spawn.Y - PlayerSize.Y);
            _vel = Vector2.Zero;
            _riding = null;
            _attack = AttackKind.None;
            _blocking = false;
            _camera.SnapTo(_pos, _level);
        }

        // ------------------------------------------------------------------ update

        protected override void Update(GameTime gameTime)
        {
            float dt = MathF.Min((float)gameTime.ElapsedGameTime.TotalSeconds, 1f / 30f);
            _totalTime += dt;
            _input.Update(_letterbox, VirtualWidth, VirtualHeight, IsActive);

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
                    else if (PausePressed) OpenOverlay(_levelPause);
                    else UpdateLevel(dt);
                    break;

                case Screen.Battle:
                    if (_overlay != null)
                    {
                        _overlay.Update(_input, dt);
                        if (_overlay == _resultMenu) _battle.Update(dt, _input);   // let feathers settle
                    }
                    else if (PausePressed) OpenOverlay(_battlePause);
                    else _battle.Update(dt, _input);
                    break;
            }
            base.Update(gameTime);
        }

        private bool PausePressed => _input.Pressed(Keys.Escape, Keys.P) || _input.Pressed(Pad.Pause);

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
            if (_input.Pressed(Keys.R) || _input.Pressed(Pad.Respawn)) Respawn();

            UpdateAttack(dt);

            // --- input -> velocity (planted on the ground while blocking or attacking)
            bool rooted = _blocking || (_attack != AttackKind.None && _grounded);
            float dir = 0;
            if (_input.Down(Keys.A, Keys.Left) || _input.Down(Pad.Left)) dir -= 1;
            if (_input.Down(Keys.D, Keys.Right) || _input.Down(Pad.Right)) dir += 1;
            if (dir != 0 && _attack == AttackKind.None) _facingLeft = dir < 0;
            if (rooted) dir = 0;
            _vel.X = dir * RunSpeed;

            _coyote = _grounded ? CoyoteTime : _coyote - dt;
            _buffer = _input.Pressed(Keys.Space, Keys.W, Keys.Up) || _input.Pressed(Pad.Jump) ? JumpBuffer : _buffer - dt;
            if (_buffer > 0 && _coyote > 0 && !rooted)
            {
                _vel.Y = JumpVelocity;
                _buffer = _coyote = 0;
                _tutorial.Report(TutorialAction.Jump);
            }
            bool jumpHeld = _input.Down(Keys.Space, Keys.W, Keys.Up) || _input.Down(Pad.Jump);
            if (!jumpHeld && _vel.Y < 0) _vel.Y += Gravity * dt;   // short hop when released early

            _vel.Y = MathF.Min(_vel.Y + Gravity * dt, MaxFallSpeed);

            // --- move + collide (moving platforms first, so a rider is carried by this frame's motion)
            _level.UpdatePlatforms(dt);
            if (_riding != null) PlatformerPhysics.Carry(_level, ref _pos, PlayerSize, _riding.Delta);
            float startX = _pos.X;
            MoveResult r = PlatformerPhysics.Move(_level, ref _pos, ref _vel, PlayerSize, dt);
            _grounded = r.Grounded;
            _riding = r.Platform;
            _tutorial.ReportMove(_pos.X - startX);
            if (r.TouchedHazard || r.FellOut) { Respawn(); return; }

            UpdateAnimation(dt);
            _tutorial.Update(dt);
            UpdatePickups(dt);

            _level.Update(PlatformerPhysics.Box(_pos, PlayerSize));
            _camera.Follow(_pos + PlayerSize.ToVector2() / 2f, _level, dt);

            // Training done -> a glowing vase drops in just ahead of the rooster.
            if (!_trainingVaseShown && _tutorial.Finished) ShowTrainingVase();

            // Glowing vases: attack one to break it, then fade into the battle room.
            UpdateVase(_vase, dt);
            if (_trainingVaseShown) UpdateVase(_trainingVase, dt);
        }

        /// <summary>Lamp-post checkpoints, cempasuchil pickups, the level stopwatch and the toast message.</summary>
        private void UpdatePickups(float dt)
        {
            if (!_level.ArenaLocked) _levelTime += dt;
            if (_toastTimer > 0) _toastTimer -= dt;

            float centerX = _pos.X + PlayerSize.X / 2f;
            var checkpoints = _level.Data.Checkpoints;
            for (int i = checkpoints.Count - 1; i > _checkpoint; i--)
            {
                if (centerX < checkpoints[i].X) continue;
                _checkpoint = i;
                ShowToast("CHECKPOINT!");
                break;
            }

            Rectangle grab = PlatformerPhysics.Box(_pos, PlayerSize);
            grab.Inflate(12, 12);
            var flowers = _level.Data.Collectibles;
            for (int i = 0; i < flowers.Count; i++)
            {
                if (_collected[i] || !grab.Intersects(FlowerBox(flowers[i]))) continue;
                _collected[i] = true;
                _collectedAt[i] = _totalTime;
                _flowers++;
                if (_flowers == flowers.Count) ShowToast("ALL CEMPASUCHIL FOUND!");
            }
        }

        private Rectangle FlowerBox(PointData f)
        {
            int w = (int)(_flowerTex.Width * FlowerScale), h = (int)(_flowerTex.Height * FlowerScale);
            return new Rectangle(f.X - w / 2, f.Y - h / 2, w, h);
        }

        private void UpdateVase(BreakableVase vase, float dt)
        {
            if (!vase.Broken && TryGetAttackHitbox(out Rectangle hitbox))
                vase.TryHit(hitbox, _facingLeft ? -1 : 1);
            if (!vase.Broken && DistanceTo(vase) < 140f) vase.Nudge();
            vase.Update(dt, _level.Data.GroundY);
            if (vase.Broken && vase.BrokenTime >= VaseBreakToBattle)
                FadeTo(StartBattle);
        }

        private void HideTrainingVase()
        {
            _trainingVaseShown = false;
            _trainingVase.Reset();
        }

        private void ShowTrainingVase()
        {
            _trainingVaseShown = true;
            _trainingVase.PlaceAt(FindTrainingVaseX(), _level.Data.GroundY);
            _trainingVase.Appear();
        }

        /// <summary>A spot on flat ground near the rooster (ahead first, then behind), clear of crates, pits and the arena.</summary>
        private float FindTrainingVaseX()
        {
            float playerX = _pos.X + PlayerSize.X / 2f;
            int ahead = _facingLeft ? -1 : 1;
            float[] offsets = { TrainingVaseAhead, TrainingVaseAhead + 140f, TrainingVaseAhead - 100f, TrainingVaseAhead + 280f };
            foreach (int side in new[] { ahead, -ahead })
                foreach (float offset in offsets)
                {
                    float x = playerX + side * offset;
                    if (IsClearVaseSpot(x)) return x;
                }
            return _level.Spawn.X + 400f;   // fallback: the open grass at the start
        }

        private bool IsClearVaseSpot(float centerX)
        {
            int floor = _level.Data.GroundY;
            if (centerX < 160 || centerX > _level.ArenaBounds.Left - 200) return false;
            var box = new Rectangle((int)centerX - 64, floor - 128, 128, 128);
            bool leftFoot = false, rightFoot = false;
            foreach (Rectangle s in _level.Solids)
            {
                if (s.Intersects(box)) return false;
                if (s.Top == floor && s.Contains((int)centerX - 56, floor + 1)) leftFoot = true;
                if (s.Top == floor && s.Contains((int)centerX + 56, floor + 1)) rightFoot = true;
            }
            foreach (Rectangle h in _level.Hazards)
                if (h.Intersects(new Rectangle(box.X - 40, box.Y, box.Width + 80, box.Height + 8))) return false;
            return leftFoot && rightFoot;
        }

        private float DistanceTo(BreakableVase vase) => MathF.Abs(_pos.X + PlayerSize.X / 2f - vase.Center.X);

        /// <summary>The intact vase closest to the rooster (the training vase only once it has appeared).</summary>
        private BreakableVase NearestVase()
        {
            if (!_trainingVaseShown) return _vase;
            if (_vase.Broken) return _trainingVase;
            if (_trainingVase.Broken) return _vase;
            return DistanceTo(_trainingVase) <= DistanceTo(_vase) ? _trainingVase : _vase;
        }

        private void UpdateAttack(float dt)
        {
            if (_attack != AttackKind.None)
            {
                _attackTime += dt;
                if (_attackTime >= _attackSpec.Total) _attack = AttackKind.None;
            }

            _blocking = _attack == AttackKind.None && _grounded && (_input.Down(Keys.S) || _input.Down(Pad.Block));
            _tutorial.ReportBlock(_blocking, dt);
            if (_attack != AttackKind.None || _blocking) return;

            if (_input.Pressed(Keys.J) || _input.Pressed(Pad.Peck)) StartAttack(AttackKind.Peck, AttackSpec.Peck);
            else if (_input.Pressed(Keys.K) || _input.Pressed(Pad.Kick)) StartAttack(AttackKind.Kick, AttackSpec.Kick);
        }

        private void StartAttack(AttackKind kind, AttackSpec spec)
        {
            _attack = kind;
            _attackSpec = spec;
            _attackTime = 0f;
            _tutorial.Report(kind == AttackKind.Peck ? TutorialAction.Peck : TutorialAction.Kick);
        }

        /// <summary>Same reach as the battle attacks, while the attack is in its active window.</summary>
        private bool TryGetAttackHitbox(out Rectangle hitbox)
        {
            hitbox = Rectangle.Empty;
            if (_attack == AttackKind.None) return false;
            if (_attackTime < _attackSpec.Windup || _attackTime > _attackSpec.Windup + _attackSpec.Active) return false;
            Rectangle b = PlatformerPhysics.Box(_pos, PlayerSize);
            int x = _facingLeft ? b.Left - (int)_attackSpec.Range + 8 : b.Right - 8;
            hitbox = new Rectangle(x, b.Top + (int)_attackSpec.Top, (int)_attackSpec.Range, (int)_attackSpec.Height);
            return true;
        }

        private void UpdateAnimation(float dt)
        {
            _blockTime = _blocking ? _blockTime + dt : 0f;
            if (!_grounded || (_attack == AttackKind.Kick && _attackTime >= _attackSpec.Windup))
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
                case Screen.Battle: _battle.Draw(_sb, _totalTime, _input.UsingGamepad); break;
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
            _controlsMenu.Body.Clear();
            _controlsMenu.Body.AddRange(_input.UsingGamepad ? GamepadControls : KeyboardControls);
            _rootMenu.Draw(_sb, _pixel, _font);
            _font.DrawCentered(_sb, _input.UsingGamepad ? "STICK OR D-PAD TO CHOOSE   A TO SELECT" : "UP/DOWN TO CHOOSE   ENTER TO SELECT",
                               new Vector2(VirtualWidth / 2, VirtualHeight - 24), 2,
                               new Color(255, 240, 210) * 0.8f);
            _sb.End();
        }

        private void DrawLevel()
        {
            _level.DrawBackground(_sb, _camera);
            _level.DrawWorld(_sb, _camera);

            // Glowing vase: additive halo first, then the clay itself.
            _sb.Begin(transformMatrix: _camera.Transform, samplerState: SamplerState.LinearClamp, blendState: BreakableVase.GlowBlend);
            _vase.DrawGlow(_sb, _soft, _totalTime);
            if (_trainingVaseShown) _trainingVase.DrawGlow(_sb, _soft, _totalTime);
            DrawPickupGlows();
            _sb.End();
            _sb.Begin(transformMatrix: _camera.Transform, samplerState: SamplerState.PointClamp);
            _vase.Draw(_sb, _pixel, _totalTime);
            if (_trainingVaseShown) _trainingVase.Draw(_sb, _pixel, _totalTime);
            _sb.End();

            _sb.Begin(transformMatrix: _camera.Transform, samplerState: SamplerState.LinearClamp);
            DrawFlowers();
            DrawPlayer();
            if (_debug)
            {
                _level.DrawDebug(_sb, _pixel);
                _sb.Draw(_pixel, PlatformerPhysics.Box(_pos, PlayerSize), Color.Yellow * 0.35f);
                _sb.Draw(_pixel, _vase.Box, Color.Orange * 0.3f);
                if (_trainingVaseShown) _sb.Draw(_pixel, _trainingVase.Box, Color.Orange * 0.3f);
                if (TryGetAttackHitbox(out Rectangle hb)) _sb.Draw(_pixel, hb, Color.Red * 0.4f);
            }
            _sb.End();

            _level.DrawForeground(_sb, _camera);

            if (_overlay != null) return;
            _sb.Begin(samplerState: SamplerState.PointClamp);
            BreakableVase nearest = NearestVase();
            bool promptUp = !nearest.Broken && DistanceTo(nearest) <= VasePromptDistance;
            // The "training done" box steps aside once the vase's own prompt is showing.
            if (!_inArena && !(promptUp && _tutorial.Finished)) _tutorial.Draw(_sb, _pixel, _font, _input.UsingGamepad);
            DrawVasePrompt(nearest);
            DrawLevelHud();
            _sb.End();
        }

        private bool OnScreen(float worldX, float margin) =>
            worldX > _camera.Position.X - margin && worldX < _camera.Position.X + VirtualWidth + margin;

        /// <summary>Additive pass: warm light on lit lamp posts and a soft halo behind each flower.</summary>
        private void DrawPickupGlows()
        {
            var checkpoints = _level.Data.Checkpoints;
            for (int i = 0; i <= _checkpoint && i < checkpoints.Count; i++)
            {
                PointData cp = checkpoints[i];
                if (!OnScreen(cp.X, 200)) continue;
                float flicker = 0.75f + 0.1f * MathF.Sin(_totalTime * 9f + i) + 0.05f * MathF.Sin(_totalTime * 23f);
                var lamp = new Vector2(cp.X, cp.Y - 174);
                _sb.Draw(_soft, new Rectangle((int)lamp.X - 90, (int)lamp.Y - 90, 180, 180), new Color(255, 190, 80) * (0.55f * flicker));
                _sb.Draw(_soft, new Rectangle((int)lamp.X - 30, (int)lamp.Y - 30, 60, 60), new Color(255, 240, 180) * flicker);
            }

            var flowers = _level.Data.Collectibles;
            for (int i = 0; i < flowers.Count; i++)
            {
                if (_collected[i] || !OnScreen(flowers[i].X, 80)) continue;
                float pulse = 0.45f + 0.15f * MathF.Sin(_totalTime * 4f + i * 1.7f);
                _sb.Draw(_soft, new Rectangle(flowers[i].X - 44, flowers[i].Y - 40 + FlowerBob(i), 88, 80), new Color(255, 170, 40) * pulse);
            }
        }

        private int FlowerBob(int i) => (int)MathF.Round(MathF.Sin(_totalTime * 3f + i * 1.3f) * 5f);

        private void DrawFlowers()
        {
            var flowers = _level.Data.Collectibles;
            var origin = new Vector2(_flowerTex.Width, _flowerTex.Height) / 2f;
            for (int i = 0; i < flowers.Count; i++)
            {
                if (!OnScreen(flowers[i].X, 80)) continue;
                var at = new Vector2(flowers[i].X, flowers[i].Y + FlowerBob(i));
                if (!_collected[i])
                {
                    _sb.Draw(_flowerTex, at, null, Color.White, 0f, origin, FlowerScale, SpriteEffects.None, 0f);
                    continue;
                }
                // Just picked: pops up, swells and fades out.
                float t = (_totalTime - _collectedAt[i]) / CollectAnimTime;
                if (t >= 1f) continue;
                at.Y -= 50f * t;
                _sb.Draw(_flowerTex, at, null, Color.White * (1f - t), 0f, origin, FlowerScale * (1f + 0.6f * t), SpriteEffects.None, 0f);
            }
        }

        /// <summary>Flower counter + stopwatch (only on levels with pickups), and the centre toast.</summary>
        private void DrawLevelHud()
        {
            int total = _level.Data.Collectibles.Count;
            if (total > 0)
            {
                var panel = new Rectangle(24, 24, 340, 72);
                Menu.DrawPanel(_sb, _pixel, panel);
                _sb.Draw(_flowerTex, new Vector2(40, 38), null, Color.White, 0f, Vector2.Zero, 0.5f, SpriteEffects.None, 0f);
                Color count = _flowers == total ? new Color(255, 214, 92) : Menu.TextColor;
                _font.Draw(_sb, $"{_flowers}/{total}", new Vector2(100, 41), 3, count);
                _font.Draw(_sb, FormatTime(_levelTime), new Vector2(250, 41), 3, Menu.TextColor);
            }

            if (_toastTimer <= 0 || _toast == null) return;
            float age = ToastTime - _toastTimer;
            float alpha = MathHelper.Clamp(MathF.Min(age / 0.2f, _toastTimer / 0.5f), 0f, 1f);
            int rise = (int)(MathF.Max(0f, 0.2f - age) * 60f);
            _font.DrawCentered(_sb, _toast, new Vector2(VirtualWidth / 2, 200 + rise), 5, new Color(255, 214, 92) * alpha);
        }

        private void DrawVasePrompt(BreakableVase vase)
        {
            if (vase.Broken) return;
            float pulse = 0.65f + 0.35f * MathF.Sin(_totalTime * 5f);
            float distance = DistanceTo(vase);

            if (distance > VasePromptDistance)
            {
                if (_inArena)
                    _font.DrawCentered(_sb, "THE PALENQUE AWAITS - FIND THE GLOWING VASE >", new Vector2(VirtualWidth / 2, 130), 3,
                                       new Color(255, 214, 92) * pulse);
                return;
            }

            // Menu-style box hanging above the vase; fades in as the rooster walks up.
            float alpha = MathHelper.Clamp((VasePromptDistance - distance) / 120f, 0f, 1f);
            int vaseX = (int)(vase.Center.X - MathF.Round(_camera.Position.X));
            const int width = 600, height = 150;
            int cx = Math.Clamp(vaseX, width / 2 + 8, VirtualWidth - width / 2 - 8);
            var panel = new Rectangle(cx - width / 2, vase.Box.Top - 290, width, height);
            Menu.DrawPanel(_sb, _pixel, panel, alpha);

            Color title = Color.Lerp(new Color(255, 214, 92), Color.White, (pulse - 0.65f) / 0.35f * 0.5f);
            _font.DrawCentered(_sb, "ATTACK THE VASE!", new Vector2(cx, panel.Y + 48), 5, title * alpha);
            TutorialHud.DrawKeyLine(_sb, _pixel, _font, _input.UsingGamepad ? "X" : "J", "PECK", new Vector2(cx - 130, panel.Y + 108), 3, alpha);
            TutorialHud.DrawKeyLine(_sb, _pixel, _font, _input.UsingGamepad ? "Y" : "K", "SPUR KICK", new Vector2(cx + 100, panel.Y + 108), 3, alpha);

            // Bobbing arrow pointing down at the vase.
            int ay = vase.Box.Top - 112 + (int)(MathF.Sin(_totalTime * 6f) * 8f);
            for (int i = 0; i < 6; i++)
            {
                int w = 36 - i * 6;
                _sb.Draw(_pixel, new Rectangle(vaseX - w / 2 + 3, ay + i * 6 + 3, w, 6), Color.Black * (0.5f * alpha));
                _sb.Draw(_pixel, new Rectangle(vaseX - w / 2, ay + i * 6, w, 6), new Color(255, 214, 92) * alpha);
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
            Texture2D sheet = _rooster;
            bool pecking = _attack == AttackKind.Peck;
            if (_blocking || pecking)
            {
                sheet = _roosterBlock;
                src = pecking ? BlockAnimation.PeckSource(sheet, _attackTime) : BlockAnimation.Source(sheet, _blockTime);
                frameW = src.Width;
                frameH = src.Height;
            }
            if (_attack == AttackKind.Kick)
            {
                sheet = _roosterKick;
                src = KickAnimation.Source(sheet, _attackTime);
                frameW = src.Width;
                frameH = src.Height;
            }
            float s = Fighter.DrawHeight / (_attack == AttackKind.Kick ? KickAnimation.ReferenceHeight : frameH);
            var scale = new Vector2(s, s);

            // Same attack poses as the battle fighters.
            int f = _facingLeft ? -1 : 1;
            float rotation = 0f;
            var offset = Vector2.Zero;
            if (pecking)
            {
                if (_attackTime >= _attackSpec.Windup) offset.X = f * 14f;
            }
            else if (_attack == AttackKind.Kick && _attackTime < _attackSpec.Windup)
            {
                float a = 0.35f + 0.35f * MathF.Sin(_attackTime * 60f);
                _sb.Draw(_soft, new Rectangle(box.Center.X - 70, box.Bottom - 60, 140, 70), new Color(255, 210, 80) * a);
            }

            _sb.Draw(sheet, new Vector2(box.Center.X, box.Bottom + 4) + offset, src, Color.White, rotation,
                     new Vector2(frameW / 2f, frameH), scale,
                     _facingLeft ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0f);

            if (_blocking)
            {
                // Feathered guard in front of the body.
                int gx = _facingLeft ? box.Left - 26 : box.Right - 6;
                _sb.Draw(_soft, new Rectangle(gx, box.Top - 4, 32, box.Height), new Color(150, 220, 255) * 0.4f);
                _sb.Draw(_pixel, new Rectangle(gx + 14, box.Top + 6, 4, box.Height - 16), Color.White * 0.4f);
            }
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
