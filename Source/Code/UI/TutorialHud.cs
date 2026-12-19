using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace RoosterGame.UI
{
    public enum TutorialAction { None, Move, Jump, Peck, Kick, Block }

    // Step-by-step "how to play" box at the top of the level, drawn in the same style as the menus.
    // Each step stays up until the player has actually done what it asks.
    public sealed class TutorialHud
    {
        private sealed class Line
        {
            public string Key, Action, PadKey, PadAction;
            public TutorialAction Needs;
            public bool Done;
            public Line(string key, string action, TutorialAction needs, string padKey = "", string padAction = null)
            {
                Key = key; Action = action; Needs = needs;
                PadKey = padKey; PadAction = padAction ?? action;
            }
        }

        private sealed class Step
        {
            public string Title;
            public Line[] Lines;
            public Step(string title, params Line[] lines) { Title = title; Lines = lines; }
            public bool Complete => Array.TrueForAll(Lines, l => l.Done || l.Needs == TutorialAction.None);
        }

        private const float MoveDistanceNeeded = 220f, BlockTimeNeeded = 0.35f;
        private const float StepDonePause = 0.9f, FinalMessageTime = 4.5f, FadeTime = 0.25f;
        private const int Top = 18;

        private Step[] _steps;
        private int _index;
        private float _doneTimer, _finalTimer, _alpha, _time, _moved, _blockHeld;
        private bool _active;

        public void Start()
        {
            _steps = new[]
            {
                new Step("MOVE",
                    new Line("A / D", "OR  ARROWS : RUN", TutorialAction.Move, "LEFT STICK", "OR  D-PAD : RUN")),
                new Step("JUMP",
                    new Line("W / SPACE / UP", "JUMP", TutorialAction.Jump, "A"),
                    new Line("", "HOLD FOR A HIGHER JUMP", TutorialAction.None)),
                new Step("ATTACK",
                    new Line("J", "PECK  (FAST)", TutorialAction.Peck, "X"),
                    new Line("K", "SPUR KICK  (STRONG)", TutorialAction.Kick, "Y")),
                new Step("BLOCK",
                    new Line("S", "HOLD TO BLOCK", TutorialAction.Block, "RT")),
            };
            _index = 0;
            _doneTimer = _finalTimer = _alpha = _moved = _blockHeld = 0f;
            _active = true;
        }

        public void Stop() { _active = false; _steps = null; }

        /// <summary>True once every step has been done (the training vase appears then).</summary>
        public bool Finished => _steps != null && _index >= _steps.Length;

        public void ReportMove(float distance) => _moved += MathF.Abs(distance);

        public void ReportBlock(bool held, float dt) => _blockHeld = held ? _blockHeld + dt : 0f;

        public void Report(TutorialAction action)
        {
            if (!_active || _index >= _steps.Length || _doneTimer > 0) return;
            foreach (Line l in _steps[_index].Lines)
                if (l.Needs == action) l.Done = true;
        }

        public void Update(float dt)
        {
            if (!_active) { _alpha = MathF.Max(0f, _alpha - dt / FadeTime); return; }
            _time += dt;

            if (_index < _steps.Length)
            {
                _alpha = MathF.Min(1f, _alpha + dt / FadeTime);
                if (_moved >= MoveDistanceNeeded) Report(TutorialAction.Move);
                if (_blockHeld >= BlockTimeNeeded) Report(TutorialAction.Block);

                if (_doneTimer > 0)
                {
                    _doneTimer -= dt;
                    if (_doneTimer <= 0) { _index++; _moved = 0; _blockHeld = 0; }
                }
                else if (_steps[_index].Complete) _doneTimer = StepDonePause;
            }
            else
            {
                _finalTimer += dt;
                _alpha = _finalTimer < FinalMessageTime ? 1f : MathF.Max(0f, 1f - (_finalTimer - FinalMessageTime) / FadeTime);
                if (_alpha <= 0f) _active = false;
            }
        }

        public void Draw(SpriteBatch sb, Texture2D pixel, PixelFont font, bool gamepad)
        {
            if (_alpha <= 0f || _steps == null) return;

            if (_index >= _steps.Length)
            {
                DrawBox(sb, pixel, font, "TRAINING DONE!", "BREAK THE GLOWING VASE", "TO START THE FIGHT", _alpha);
                return;
            }

            Step step = _steps[_index];
            bool done = _doneTimer > 0;
            const int lineH = 40;
            int width = 520;
            foreach (Line l in step.Lines) width = Math.Max(width, (int)LineWidth(font, gamepad ? l.PadKey : l.Key, gamepad ? l.PadAction : l.Action, 3) + 100);
            int height = 30 + 16 + 14 + 35 + 18 + step.Lines.Length * lineH + 14;
            var panel = new Rectangle(640 - width / 2, Top, width, height);
            Menu.DrawPanel(sb, pixel, panel, _alpha);

            int y = panel.Y + 26;
            font.DrawCentered(sb, "HOW TO PLAY   " + (_index + 1) + "/" + _steps.Length, new Vector2(640, y), 2, Menu.TextColor * (0.7f * _alpha));
            y += 16 + 14;
            float bob = done ? MathF.Sin(_time * 10f) * 2f : 0f;
            font.DrawCentered(sb, done ? "WELL DONE!" : step.Title, new Vector2(640, y + 17 + bob), 5,
                              (done ? new Color(140, 230, 120) : new Color(255, 214, 92)) * _alpha);
            y += 35 + 18;
            foreach (Line l in step.Lines)
            {
                DrawKeyLine(sb, pixel, font, gamepad ? l.PadKey : l.Key,
                            (gamepad ? l.PadAction : l.Action) + (l.Done ? "  OK!" : ""), new Vector2(640, y + lineH / 2f), 3, _alpha,
                            l.Done ? new Color(140, 230, 120) : (Color?)null);
                y += lineH;
            }
        }

        /// <summary>Small framed box with a title and up to two lines (used for the final message and the vase prompt).</summary>
        public static void DrawBox(SpriteBatch sb, Texture2D pixel, PixelFont font, string title, string line1, string line2,
                                   float alpha, int centerX = 640, int top = Top, Color? titleColor = null)
        {
            int width = (int)Math.Max(font.Measure(title, 5).X, Math.Max(font.Measure(line1, 3).X, font.Measure(line2 ?? "", 3).X)) + 100;
            int lines = line2 == null ? 1 : 2;
            int height = 30 + 35 + 22 + lines * 34 + 10;
            centerX = Math.Clamp(centerX, width / 2 + 8, 1280 - width / 2 - 8);
            var panel = new Rectangle(centerX - width / 2, top, width, height);
            Menu.DrawPanel(sb, pixel, panel, alpha);
            int y = panel.Y + 30;
            font.DrawCentered(sb, title, new Vector2(centerX, y + 17), 5, (titleColor ?? new Color(255, 214, 92)) * alpha);
            y += 35 + 22;
            font.DrawCentered(sb, line1, new Vector2(centerX, y + 10), 3, Menu.TextColor * alpha);
            if (line2 != null) font.DrawCentered(sb, line2, new Vector2(centerX, y + 44), 3, Menu.TextColor * alpha);
        }

        /// <summary>"[KEY]  ACTION" centered on <paramref name="center"/>; the key gets a little key-cap frame.</summary>
        public static void DrawKeyLine(SpriteBatch sb, Texture2D pixel, PixelFont font, string key, string action, Vector2 center,
                                       int scale, float alpha, Color? overrideColor = null)
        {
            float total = LineWidth(font, key, action, scale);
            float x = center.X - total / 2f;
            float textH = 7 * scale;
            if (!string.IsNullOrEmpty(key))
            {
                Vector2 ks = font.Measure(key, scale);
                var cap = new Rectangle((int)x, (int)(center.Y - textH / 2f) - 7, (int)ks.X + 20, (int)textH + 14);
                sb.Draw(pixel, cap, new Color(70, 30, 40) * alpha);
                Menu.DrawFrame(sb, pixel, cap, (overrideColor ?? Menu.GoldColor) * alpha, 2);
                sb.Draw(pixel, new Rectangle(cap.X + 2, cap.Bottom - 5, cap.Width - 4, 3), Color.Black * (0.35f * alpha));
                font.Draw(sb, key, new Vector2(cap.X + 10, center.Y - textH / 2f), scale, (overrideColor ?? new Color(255, 214, 92)) * alpha);
                x = cap.Right + 16;
            }
            font.Draw(sb, action, new Vector2(x, center.Y - textH / 2f), scale, (overrideColor ?? Menu.TextColor) * alpha);
        }

        private static float LineWidth(PixelFont font, string key, string action, int scale)
        {
            float w = font.Measure(action, scale).X;
            if (!string.IsNullOrEmpty(key)) w += font.Measure(key, scale).X + 20 + 16;
            return w;
        }
    }
}
