using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace RoosterGame.UI
{
    // Vertical menu: Up/Down or W/S to move, Enter/Space to choose, Esc/Backspace = OnBack.
    // The mouse also works (hover to highlight, click to choose).
    // Gamepad: D-pad or left stick to move, A to choose, B or Menu = OnBack.
    public sealed class Menu
    {
        public string Title;
        public Color TitleColor = new Color(255, 214, 92);
        public List<string> Body = new List<string>();
        public Action OnBack;
        public bool DimBackground = true;

        private readonly List<(string Label, Action Action)> _items = new List<(string, Action)>();
        private readonly List<Rectangle> _itemRects = new List<Rectangle>();
        private int _selected;
        private float _time;

        private const int TitleScale = 7, BodyScale = 3, ItemScale = 4, ItemSpacing = 62;

        public Menu(string title) { Title = title; }

        public Menu Add(string label, Action action)
        {
            _items.Add((label, action));
            return this;
        }

        public void ResetSelection() => _selected = 0;

        public void Update(InputState input, float dt)
        {
            _time += dt;
            Layout();
            if (_items.Count == 0) return;

            if (input.Pressed(Keys.Up, Keys.W) || input.Pressed(Pad.Up)) _selected = (_selected + _items.Count - 1) % _items.Count;
            if (input.Pressed(Keys.Down, Keys.S) || input.Pressed(Pad.Down)) _selected = (_selected + 1) % _items.Count;

            int hovered = -1;
            for (int i = 0; i < _itemRects.Count; i++)
                if (_itemRects[i].Contains(input.MouseVirtual)) hovered = i;
            if (hovered >= 0 && input.MouseMoved) _selected = hovered;

            if (input.Pressed(Keys.Enter, Keys.Space) || input.Pressed(Pad.Confirm) || (input.Clicked && hovered >= 0))
            {
                if (input.Clicked && hovered >= 0) _selected = hovered;
                input.Consume();
                _items[_selected].Action?.Invoke();
                return;
            }
            if (OnBack != null && (input.Pressed(Keys.Escape, Keys.Back) || input.Pressed(Pad.Cancel | Pad.Pause)))
            {
                input.Consume();
                OnBack();
            }
        }

        private int ContentTop()
        {
            int height = TitleScale * 7 + 40 + Body.Count * (BodyScale * 7 + 14) + (Body.Count > 0 ? 30 : 0) + _items.Count * ItemSpacing;
            return Math.Max(40, 360 - height / 2);
        }

        private void Layout()
        {
            _itemRects.Clear();
            int y = ContentTop() + TitleScale * 7 + 40 + Body.Count * (BodyScale * 7 + 14) + (Body.Count > 0 ? 30 : 0);
            foreach (var _ in _items)
            {
                _itemRects.Add(new Rectangle(640 - 260, y - 10, 520, ItemScale * 7 + 20));
                y += ItemSpacing;
            }
        }

        public void Draw(SpriteBatch sb, Texture2D pixel, PixelFont font)
        {
            Layout();
            if (DimBackground) sb.Draw(pixel, new Rectangle(0, 0, 1280, 720), Color.Black * 0.6f);

            int top = ContentTop();
            int bottom = _itemRects.Count > 0 ? _itemRects[^1].Bottom : top + 200;
            var panel = new Rectangle(640 - 330, top - 36, 660, bottom - top + 72);
            DrawPanel(sb, pixel, panel);

            int y = top;
            font.DrawCentered(sb, Title, new Vector2(640, y + TitleScale * 7 / 2f), TitleScale, TitleColor);
            y += TitleScale * 7 + 40;
            foreach (var line in Body)
            {
                font.DrawCentered(sb, line, new Vector2(640, y + BodyScale * 7 / 2f), BodyScale, new Color(240, 228, 200));
                y += BodyScale * 7 + 14;
            }

            for (int i = 0; i < _items.Count; i++)
            {
                Rectangle r = _itemRects[i];
                bool sel = i == _selected;
                if (sel)
                {
                    sb.Draw(pixel, r, new Color(170, 40, 40) * 0.85f);
                    DrawFrame(sb, pixel, r, new Color(255, 214, 92), 2);
                }
                string label = sel ? "> " + _items[i].Label + " <" : _items[i].Label;
                float bob = sel ? MathF.Sin(_time * 6f) * 2f : 0f;
                font.DrawCentered(sb, label, new Vector2(640, r.Center.Y + bob), ItemScale,
                                  sel ? Color.White : new Color(220, 200, 170));
            }
        }

        // Shared look of every menu / tutorial box: dark plum panel, gold outer frame, red inner frame.
        public static readonly Color PanelColor = new Color(34, 18, 40);
        public static readonly Color GoldColor = new Color(212, 160, 60);
        public static readonly Color RedColor = new Color(170, 40, 40);
        public static readonly Color TextColor = new Color(240, 228, 200);

        public static void DrawPanel(SpriteBatch sb, Texture2D pixel, Rectangle panel, float alpha = 1f)
        {
            sb.Draw(pixel, panel, PanelColor * (0.92f * alpha));
            DrawFrame(sb, pixel, panel, GoldColor * alpha, 4);
            DrawFrame(sb, pixel, new Rectangle(panel.X + 10, panel.Y + 10, panel.Width - 20, panel.Height - 20), RedColor * alpha, 2);
        }

        public static void DrawFrame(SpriteBatch sb, Texture2D px, Rectangle r, Color c, int t)
        {
            sb.Draw(px, new Rectangle(r.X, r.Y, r.Width, t), c);
            sb.Draw(px, new Rectangle(r.X, r.Bottom - t, r.Width, t), c);
            sb.Draw(px, new Rectangle(r.X, r.Y, t, r.Height), c);
            sb.Draw(px, new Rectangle(r.Right - t, r.Y, t, r.Height), c);
        }
    }
}
