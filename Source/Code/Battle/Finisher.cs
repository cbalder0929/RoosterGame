using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using RoosterGame.UI;

namespace RoosterGame.Battle
{
    public sealed partial class BattleScene
    {
        private const int KicksRequired = 4;
        // Timeline in seconds: wind-up, strike, recoil/landing, then a short hold before the result screen.
        private const float Launch = 0.4f, Impact = 2.0f, Landing = 3.0f, FinisherEnd = 3.8f;
        private Texture2D _finisherSheet;
        // The six poses in each row have different widths and ground lines.
        private static readonly Rectangle[] Poses =
        {
            new(5,110,194,205), new(203,143,199,172), new(405,170,204,145),
            new(611,150,207,165), new(820,102,205,213), new(1027,52,226,263),
            new(5,343,194,285), new(207,345,192,283), new(412,362,201,266),
            new(619,397,193,231), new(826,396,207,232), new(1036,378,218,250),
            new(4,658,216,254), new(222,660,196,252), new(420,660,202,252),
            new(624,665,198,247), new(826,659,203,253), new(1031,659,222,253),
            new(5,933,194,257), new(208,943,197,247), new(409,965,205,225),
            new(617,995,213,195), new(834,1007,208,183), new(1048,980,204,210)
        };
        private static readonly Color Gold = new Color(255, 214, 92);
        private int _cleanKicks;
        private bool _finisherLanded;
        private Vector2 _launchFeet, _strikeFeet;

        private void StartFinisher()
        {
            _cleanKicks = 0;
            _phase = Phase.Finisher;
            _phaseTime = _hitStop = _shake = 0;
            _texts.Clear();
            Player.FacingLeft = Rival.Center.X < Player.Center.X;
            int direction = Player.FacingLeft ? -1 : 1;
            _launchFeet = new Vector2(Player.Center.X, Player.Box.Bottom);
            _strikeFeet = new Vector2(Rival.Center.X - direction * 72, Rival.Box.Bottom - 42);
        }

        private void UpdateFinisher()
        {
            // Normal combat is paused. Resolve the strike exactly once, even on a long frame.
            if (!_finisherLanded && _phaseTime >= Impact)
            {
                _finisherLanded = true;
                Rival.Health = Rival.ShownHealth = 0;
                PlayerWon = true;
                _shake = 16f;
                Burst(Rival.Center, 96, FeatherColors, 820f);
                Burst(Rival.Center, 40, new[] { Gold, Color.White }, 540f);
            }
            if (_phaseTime >= FinisherEnd)
            {
                _phase = Phase.Over;
                Finished?.Invoke(PlayerWon);
            }
        }

        private void DrawRival(SpriteBatch sb) =>
            Rival.Draw(sb, _malayWalk, _malayGuard, _malayKick, _malayPeck, _pixel, _soft, FloorY);

        private void DrawFinisher(SpriteBatch sb)
        {
            float t = _phaseTime;
            float flight = MathHelper.Clamp((t - Launch) / (Impact - Launch), 0, 1);
            float settle = MathHelper.Clamp((t - Impact - 0.12f) / (Landing - Impact - 0.12f), 0, 1);
            float dim = MathHelper.Clamp(t / Launch, 0, 1) * (1 - settle);
            sb.Draw(_pixel, new Rectangle(-20, -20, ScreenW + 40, ScreenH + 40), Color.Black * (0.62f * dim));
            if (!_finisherLanded) DrawRival(sb);

            // Hold the first slash on impact, then play the recoil and landing.
            int frame = t < Impact ? (int)(12 * t / Impact) : 12 + (int)(11 * settle);
            Rectangle src = Poses[frame];
            Vector2 feet = Vector2.Lerp(_launchFeet, _strikeFeet, MathHelper.SmoothStep(0, 1, flight));
            feet.Y -= 4 * 116f * flight * (1 - flight);
            feet.Y = MathHelper.Lerp(feet.Y, FloorY, settle * settle);
            float scale = Fighter.DrawHeight / 190f;
            var center = feet - new Vector2(0, src.Height * scale / 2);
            sb.Draw(_soft, new Rectangle((int)feet.X - 60, (int)FloorY - 10, 120, 18), Color.Black * 0.5f);
            sb.Draw(_soft, new Rectangle((int)center.X - 150, (int)center.Y - 150, 300, 300), Gold * (0.6f * dim));
            sb.Draw(_finisherSheet, center, src, Color.White, 0, new Vector2(src.Width, src.Height) / 2,
                scale, Player.FacingLeft ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0);
            if (_finisherLanded && t < Impact + 0.16f)
                sb.Draw(_pixel, new Rectangle(-20, -20, ScreenW + 40, ScreenH + 40),
                    Gold * (0.65f * (1 - (t - Impact) / 0.16f)));
        }

        private void DrawFinisherMeter(SpriteBatch sb, float time, bool gamepad)
        {
            bool ready = _cleanKicks == KicksRequired;
            Color fill = ready ? Color.Lerp(Gold, Color.White, 0.35f + 0.35f * MathF.Sin(time * 7)) : Gold;
            var panel = new Rectangle(36, 92, 404, 32);
            sb.Draw(_pixel, panel, new Color(30, 16, 36));
            Menu.DrawFrame(sb, _pixel, panel, ready ? fill : new Color(154, 113, 62), 2);
            for (int i = 0; i < KicksRequired; i++)
            {
                var slot = new Rectangle(45 + i * 39, 100, 34, 16);
                sb.Draw(_pixel, slot, i < _cleanKicks ? fill : new Color(83, 61, 80));
                if (i < _cleanKicks)
                    sb.Draw(_pixel, new Rectangle(slot.X, slot.Y, slot.Width, 3), Color.White * 0.5f);
            }
            string label = ready ? (gamepad ? "RT FINISHER READY" : "F FINISHER READY")
                                 : $"HEAVY KICKS {_cleanKicks}/{KicksRequired}";
            _font.Draw(sb, label, new Vector2(207, 101), 2, ready ? fill : Color.White);
        }
    }
}
