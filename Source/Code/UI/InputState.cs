using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace RoosterGame.UI
{
    // Gamepad layout (Xbox names), shared by the level and the battle.
    // The left stick counts as the D-pad, see InputState.ReadButtons.
    public static class Pad
    {
        public const Buttons Left = Buttons.DPadLeft, Right = Buttons.DPadRight;
        public const Buttons Up = Buttons.DPadUp, Down = Buttons.DPadDown;
        public const Buttons Jump = Buttons.A;
        public const Buttons Peck = Buttons.X;
        public const Buttons Kick = Buttons.Y | Buttons.B;
        public const Buttons BattleBlock = Buttons.LeftTrigger | Buttons.RightShoulder | Buttons.LeftShoulder;
        public const Buttons Finisher = Buttons.RightTrigger;
        public const Buttons Block = Buttons.RightTrigger | BattleBlock;
        public const Buttons Pause = Buttons.Start;
        public const Buttons Respawn = Buttons.Back;
        public const Buttons Confirm = Buttons.A;
        public const Buttons Cancel = Buttons.B;
    }

    // Keyboard + mouse + gamepad snapshot with "pressed this frame" helpers.
    // The mouse is converted into the 1280x720 virtual screen (the game is letterboxed).
    public sealed class InputState
    {
        public KeyboardState Keyboard, PreviousKeyboard;
        public MouseState Mouse, PreviousMouse;
        public Buttons PadButtons, PreviousPadButtons;
        public Point MouseVirtual;

        /// <summary>True while the gamepad is the last device used, so prompts can show its buttons.</summary>
        public bool UsingGamepad { get; private set; }

        private const float StickOn = 0.45f, StickOff = 0.30f;   // separate thresholds so the stick can't flicker
        private const float TriggerOn = 0.30f;
        private const Buttons DigitalButtons =
            Buttons.A | Buttons.B | Buttons.X | Buttons.Y | Buttons.Start | Buttons.Back |
            Buttons.LeftShoulder | Buttons.RightShoulder |
            Buttons.DPadUp | Buttons.DPadDown | Buttons.DPadLeft | Buttons.DPadRight;

        private int _padIndex;

        /// <param name="active">False while the window is in the background: the gamepad is ignored then.</param>
        public void Update(Rectangle letterbox, int virtualWidth, int virtualHeight, bool active)
        {
            PreviousKeyboard = Keyboard;
            PreviousMouse = Mouse;
            PreviousPadButtons = PadButtons;
            Keyboard = Microsoft.Xna.Framework.Input.Keyboard.GetState();
            Mouse = Microsoft.Xna.Framework.Input.Mouse.GetState();
            PadButtons = active ? ReadPads() : 0;
            if (letterbox.Width > 0 && letterbox.Height > 0)
            {
                MouseVirtual = new Point(
                    (Mouse.X - letterbox.X) * virtualWidth / letterbox.Width,
                    (Mouse.Y - letterbox.Y) * virtualHeight / letterbox.Height);
            }

            if (PadButtons != 0) UsingGamepad = true;
            else if (Keyboard.GetPressedKeyCount() > 0 || Clicked) UsingGamepad = false;
        }

        /// <summary>Buttons held on the pad in use. Any connected pad takes over when the current one is idle.</summary>
        private Buttons ReadPads()
        {
            Buttons held = ReadButtons(GamePad.GetState(_padIndex), PreviousPadButtons);
            for (int i = 0; held == 0 && i < GamePad.MaximumGamePadCount; i++)
            {
                if (i == _padIndex) continue;
                held = ReadButtons(GamePad.GetState(i), 0);
                if (held != 0) _padIndex = i;
            }
            return held;
        }

        /// <summary>Turns a pad state into plain buttons: the left stick becomes D-pad directions.</summary>
        private static Buttons ReadButtons(GamePadState pad, Buttons previous)
        {
            if (!pad.IsConnected) return 0;
            Buttons held = 0;
            for (int bit = 0; bit < 31; bit++)
            {
                var b = (Buttons)(1 << bit);
                if ((DigitalButtons & b) != 0 && pad.IsButtonDown(b)) held |= b;
            }
            if (pad.Triggers.Left > TriggerOn) held |= Buttons.LeftTrigger;
            if (pad.Triggers.Right > TriggerOn) held |= Buttons.RightTrigger;

            Vector2 stick = pad.ThumbSticks.Left;   // Y is positive upwards
            float Threshold(Buttons b) => (previous & b) != 0 ? StickOff : StickOn;
            if (-stick.X > Threshold(Pad.Left)) held |= Pad.Left;
            if (stick.X > Threshold(Pad.Right)) held |= Pad.Right;
            if (stick.Y > Threshold(Pad.Up)) held |= Pad.Up;
            if (-stick.Y > Threshold(Pad.Down)) held |= Pad.Down;
            return held;
        }

        public bool Down(params Keys[] keys)
        {
            foreach (var k in keys) if (Keyboard.IsKeyDown(k)) return true;
            return false;
        }

        public bool Pressed(params Keys[] keys)
        {
            foreach (var k in keys) if (Keyboard.IsKeyDown(k) && !PreviousKeyboard.IsKeyDown(k)) return true;
            return false;
        }

        /// <summary>True if any of these gamepad buttons is held (combine them with |).</summary>
        public bool Down(Buttons buttons) => (PadButtons & buttons) != 0;

        /// <summary>True if any of these gamepad buttons went down this frame (combine them with |).</summary>
        public bool Pressed(Buttons buttons) => (PadButtons & ~PreviousPadButtons & buttons) != 0;

        public bool MouseMoved => Mouse.X != PreviousMouse.X || Mouse.Y != PreviousMouse.Y;
        public bool Clicked => Mouse.LeftButton == ButtonState.Pressed && PreviousMouse.LeftButton == ButtonState.Released;

        /// <summary>Clears edge detection so a key that opened a screen doesn't also trigger it.</summary>
        public void Consume()
        {
            PreviousKeyboard = Keyboard;
            PreviousMouse = Mouse;
            PreviousPadButtons = PadButtons;
        }
    }
}
