using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace RoosterGame.UI
{
    // Keyboard + mouse snapshot with "pressed this frame" helpers.
    // The mouse is converted into the 1280x720 virtual screen (the game is letterboxed).
    public sealed class InputState
    {
        public KeyboardState Keyboard, PreviousKeyboard;
        public MouseState Mouse, PreviousMouse;
        public Point MouseVirtual;

        public void Update(Rectangle letterbox, int virtualWidth, int virtualHeight)
        {
            PreviousKeyboard = Keyboard;
            PreviousMouse = Mouse;
            Keyboard = Microsoft.Xna.Framework.Input.Keyboard.GetState();
            Mouse = Microsoft.Xna.Framework.Input.Mouse.GetState();
            if (letterbox.Width > 0 && letterbox.Height > 0)
            {
                MouseVirtual = new Point(
                    (Mouse.X - letterbox.X) * virtualWidth / letterbox.Width,
                    (Mouse.Y - letterbox.Y) * virtualHeight / letterbox.Height);
            }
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

        public bool MouseMoved => Mouse.X != PreviousMouse.X || Mouse.Y != PreviousMouse.Y;
        public bool Clicked => Mouse.LeftButton == ButtonState.Pressed && PreviousMouse.LeftButton == ButtonState.Released;

        /// <summary>Clears edge detection so a key that opened a screen doesn't also trigger it.</summary>
        public void Consume()
        {
            PreviousKeyboard = Keyboard;
            PreviousMouse = Mouse;
        }
    }
}
