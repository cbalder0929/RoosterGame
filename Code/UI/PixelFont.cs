using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace RoosterGame.UI
{
    // Tiny 5x7 bitmap font drawn with a 1x1 white pixel, so the game needs no SpriteFont asset.
    // Text is upper-cased; unknown characters draw as blanks.
    public sealed class PixelFont
    {
        private const int GlyphW = 5, GlyphH = 7;
        private readonly Dictionary<char, bool[]> _glyphs = new Dictionary<char, bool[]>();
        private readonly Texture2D _pixel;

        public PixelFont(Texture2D pixel)
        {
            _pixel = pixel;
            Add('A', "01110 10001 10001 11111 10001 10001 10001");
            Add('B', "11110 10001 10001 11110 10001 10001 11110");
            Add('C', "01110 10001 10000 10000 10000 10001 01110");
            Add('D', "11110 10001 10001 10001 10001 10001 11110");
            Add('E', "11111 10000 10000 11110 10000 10000 11111");
            Add('F', "11111 10000 10000 11110 10000 10000 10000");
            Add('G', "01110 10001 10000 10111 10001 10001 01111");
            Add('H', "10001 10001 10001 11111 10001 10001 10001");
            Add('I', "01110 00100 00100 00100 00100 00100 01110");
            Add('J', "00111 00010 00010 00010 00010 10010 01100");
            Add('K', "10001 10010 10100 11000 10100 10010 10001");
            Add('L', "10000 10000 10000 10000 10000 10000 11111");
            Add('M', "10001 11011 10101 10101 10001 10001 10001");
            Add('N', "10001 10001 11001 10101 10011 10001 10001");
            Add('O', "01110 10001 10001 10001 10001 10001 01110");
            Add('P', "11110 10001 10001 11110 10000 10000 10000");
            Add('Q', "01110 10001 10001 10001 10101 10010 01101");
            Add('R', "11110 10001 10001 11110 10100 10010 10001");
            Add('S', "01111 10000 10000 01110 00001 00001 11110");
            Add('T', "11111 00100 00100 00100 00100 00100 00100");
            Add('U', "10001 10001 10001 10001 10001 10001 01110");
            Add('V', "10001 10001 10001 10001 10001 01010 00100");
            Add('W', "10001 10001 10001 10101 10101 10101 01010");
            Add('X', "10001 10001 01010 00100 01010 10001 10001");
            Add('Y', "10001 10001 01010 00100 00100 00100 00100");
            Add('Z', "11111 00001 00010 00100 01000 10000 11111");
            Add('0', "01110 10001 10011 10101 11001 10001 01110");
            Add('1', "00100 01100 00100 00100 00100 00100 01110");
            Add('2', "01110 10001 00001 00010 00100 01000 11111");
            Add('3', "11110 00001 00001 01110 00001 00001 11110");
            Add('4', "00010 00110 01010 10010 11111 00010 00010");
            Add('5', "11111 10000 11110 00001 00001 10001 01110");
            Add('6', "00110 01000 10000 11110 10001 10001 01110");
            Add('7', "11111 00001 00010 00100 01000 01000 01000");
            Add('8', "01110 10001 10001 01110 10001 10001 01110");
            Add('9', "01110 10001 10001 01111 00001 00010 01100");
            Add('!', "00100 00100 00100 00100 00100 00000 00100");
            Add('?', "01110 10001 00001 00010 00100 00000 00100");
            Add('.', "00000 00000 00000 00000 00000 01100 01100");
            Add(',', "00000 00000 00000 00000 01100 00100 01000");
            Add(':', "00000 01100 01100 00000 01100 01100 00000");
            Add('-', "00000 00000 00000 11111 00000 00000 00000");
            Add('+', "00000 00100 00100 11111 00100 00100 00000");
            Add('/', "00001 00010 00010 00100 01000 01000 10000");
            Add('\'', "00100 00100 01000 00000 00000 00000 00000");
            Add('>', "01000 00100 00010 00001 00010 00100 01000");
            Add('<', "00010 00100 01000 10000 01000 00100 00010");
            Add('(', "00010 00100 01000 01000 01000 00100 00010");
            Add(')', "01000 00100 00010 00010 00010 00100 01000");
        }

        private void Add(char c, string rows)
        {
            string bits = rows.Replace(" ", "");
            var g = new bool[GlyphW * GlyphH];
            for (int i = 0; i < g.Length; i++) g[i] = bits[i] == '1';
            _glyphs[c] = g;
        }

        /// <summary>Width/height in pixels of the text at this scale (1 scale unit = 1 font pixel).</summary>
        public Vector2 Measure(string text, int scale)
        {
            if (string.IsNullOrEmpty(text)) return Vector2.Zero;
            return new Vector2((text.Length * (GlyphW + 1) - 1) * scale, GlyphH * scale);
        }

        public void Draw(SpriteBatch sb, string text, Vector2 position, int scale, Color color, bool shadow = true)
        {
            if (shadow) DrawRaw(sb, text, position + new Vector2(scale, scale), scale, Color.Black * (color.A / 255f * 0.8f));
            DrawRaw(sb, text, position, scale, color);
        }

        public void DrawCentered(SpriteBatch sb, string text, Vector2 center, int scale, Color color, bool shadow = true)
        {
            Vector2 size = Measure(text, scale);
            Draw(sb, text, new Vector2(MathHelper.Max(0, center.X - size.X / 2f), center.Y - size.Y / 2f), scale, color, shadow);
        }

        private void DrawRaw(SpriteBatch sb, string text, Vector2 position, int scale, Color color)
        {
            int x0 = (int)position.X, y0 = (int)position.Y;
            foreach (char raw in text.ToUpperInvariant())
            {
                if (_glyphs.TryGetValue(raw, out bool[] g))
                {
                    for (int row = 0; row < GlyphH; row++)
                    {
                        // Merge horizontal runs into one rectangle to keep draw calls low.
                        int col = 0;
                        while (col < GlyphW)
                        {
                            if (!g[row * GlyphW + col]) { col++; continue; }
                            int start = col;
                            while (col < GlyphW && g[row * GlyphW + col]) col++;
                            sb.Draw(_pixel, new Rectangle(x0 + start * scale, y0 + row * scale, (col - start) * scale, scale), color);
                        }
                    }
                }
                x0 += (GlyphW + 1) * scale;
            }
        }
    }
}
