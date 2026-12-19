using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace RoosterGame.World
{
    // A horizontally repeating background strip drawn in SCREEN space.
    // factor 0.1 = barely moves (far sky), 1.0 = moves with the world, >1 = foreground.
    public sealed class ParallaxLayer
    {
        private readonly Texture2D[] _strip;
        private readonly int _stripWidth;
        private readonly int _leadingGap;

        public float Factor { get; }
        public int Y { get; }

        public ParallaxLayer(Texture2D[] strip, float factor, int y, int leadingGap = 0)
        {
            _strip = strip;
            _leadingGap = Math.Max(0, leadingGap);
            _stripWidth = _leadingGap;
            Factor = factor;
            Y = y;
            foreach (var t in strip) _stripWidth += t.Width;
        }

        public void Draw(SpriteBatch spriteBatch, float cameraX, int viewWidth)
        {
            int scroll = (int)MathF.Floor(cameraX * Factor);
            int start = ((scroll % _stripWidth) + _stripWidth) % _stripWidth;   // positive modulo
            int x = -start;
            while (x < viewWidth)
            {
                x += _leadingGap;
                foreach (var tex in _strip)
                {
                    if (x + tex.Width > 0 && x < viewWidth)
                        spriteBatch.Draw(tex, new Vector2(x, Y), Color.White);
                    x += tex.Width;
                }
            }
        }
    }
}
