using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using RoosterGame.World;
using XnaRect = Microsoft.Xna.Framework.Rectangle;

namespace LevelGen
{
    // Renders the level the way Level.DrawWorld does (no parallax) so the layout can be eyeballed:
    //   level_overview.png  whole level in rows, with collision, moving-platform paths, flowers, checkpoints
    //                        and the fastest route the checker found
    //   level_NN.png        1280x720 screens along the road at full size
    public static class Preview
    {
        private static readonly Dictionary<string, Image> Cache = new Dictionary<string, Image>();
        private static string _content;

        public static void Render(string source, LevelData d, VerifyResult result, string outDir)
        {
            _content = Path.Combine(source, "Content");
            var level = new Level(d);

            using var world = new Bitmap(d.Width, d.Height);
            using (var g = Graphics.FromImage(world))
            {
                g.Clear(Color.FromArgb(120, 170, 200));
                DrawWorld(g, d, level);
            }

            // Screens at full size.
            int shots = 0;
            for (int x = 0; x < d.Width; x += 3200)
            {
                using var shot = new Bitmap(1280, 720);
                using (var g = Graphics.FromImage(shot))
                    g.DrawImage(world, new Rectangle(0, 0, 1280, 720), new Rectangle(Math.Min(x, d.Width - 1280), 0, 1280, 720), GraphicsUnit.Pixel);
                shot.Save(Path.Combine(outDir, $"level_{++shots:00}.png"));
            }

            // Overview with overlays, split into rows.
            using var overlay = new Bitmap(world);
            using (var g = Graphics.FromImage(overlay))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                foreach (var s in level.Solids) Outline(g, s, Color.LimeGreen);
                foreach (var s in level.OneWayPlatforms) Outline(g, s, Color.DeepSkyBlue);
                foreach (var s in level.Hazards) g.FillRectangle(new SolidBrush(Color.FromArgb(140, 255, 0, 0)), ToRect(s));
                foreach (var m in d.MovingPlatforms)
                {
                    var hb = EnvironmentCatalog.Get(m.Type).Hitbox;
                    using var pen = new Pen(Color.Cyan, 6) { DashStyle = DashStyle.Dash };
                    g.DrawLine(pen, m.X + hb.Width / 2, m.Y, m.ToX + hb.Width / 2, m.ToY);
                    g.DrawRectangle(new Pen(Color.Cyan, 4), m.ToX, m.ToY, hb.Width, hb.Height);
                }
                foreach (var cp in d.Checkpoints) g.FillEllipse(Brushes.Magenta, cp.X - 18, cp.Y - 210, 36, 36);
                foreach (var f in d.Collectibles) g.FillEllipse(Brushes.Gold, f.X - 14, f.Y - 14, 28, 28);
                for (int i = 1; i < result.Path.Count; i++)
                {
                    var a = result.Path[i - 1]; var b = result.Path[i];
                    g.DrawLine(new Pen(Color.White, 5), a.X + 32, a.Y + 48, b.X + 32, b.Y + 48);
                }
                g.DrawRectangle(new Pen(Color.Gold, 10), d.Arena.X, 0, d.Arena.Width, d.Height);
            }

            const int rowWorld = 5760, scale = 4;
            int rows = (d.Width + rowWorld - 1) / rowWorld;
            using var sheet = new Bitmap(rowWorld / scale, rows * (d.Height / scale + 24));
            using (var g = Graphics.FromImage(sheet))
            {
                g.Clear(Color.FromArgb(20, 16, 24));
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                using var font = new Font("Consolas", 11, FontStyle.Bold);
                for (int r = 0; r < rows; r++)
                {
                    int x0 = r * rowWorld, w = Math.Min(rowWorld, d.Width - x0);
                    int y = r * (d.Height / scale + 24);
                    g.DrawString($"x {x0} - {x0 + w}", font, Brushes.White, 4, y + 2);
                    g.DrawImage(overlay, new Rectangle(0, y + 22, w / scale, d.Height / scale), new Rectangle(x0, 0, w, d.Height), GraphicsUnit.Pixel);
                }
            }
            string file = Path.Combine(outDir, "level_overview.png");
            sheet.Save(file);
            Console.WriteLine($"preview: {file} (+{shots} screens)");
        }

        private static void DrawWorld(Graphics g, LevelData d, Level level)
        {
            foreach (var p in d.Decor) if (p.Layer != "front") Draw(g, p.Type, p.X, p.Y);
            int ts = d.TileSize;
            for (int c = 0; c < d.Width / ts; c++)
            {
                int top = -1;
                foreach (var gr in d.Ground) if (c * ts >= gr.X && c * ts < gr.X + gr.Width) top = gr.Top;
                if (top < 0) continue;
                for (int y = top; y < d.Height; y += ts) Draw(g, level.GroundTileAt(c, y), c * ts, y);
            }
            foreach (var p in d.Platforms) Draw(g, p.Type, p.X, p.Y);
            foreach (var p in d.Obstacles) Draw(g, p.Type, p.X, p.Y);
            foreach (var m in d.MovingPlatforms) Draw(g, m.Type, m.X, m.Y);
            foreach (var f in d.Collectibles)
            {
                var img = Load("cempasuchil");
                int w = (int)(img.Width * 0.55f), h = (int)(img.Height * 0.55f);
                g.DrawImage(img, f.X - w / 2, f.Y - h / 2, w, h);
            }
            foreach (var p in d.Decor) if (p.Layer == "front") Draw(g, p.Type, p.X, p.Y);
        }

        private static void Draw(Graphics g, string type, int x, int y)
        {
            var img = Load(type);
            g.DrawImage(img, x, y, img.Width, img.Height);
        }

        private static Image Load(string type)
        {
            if (!Cache.TryGetValue(type, out var img))
                Cache[type] = img = Image.FromFile(Path.Combine(_content, EnvironmentCatalog.Get(type).ContentPath + ".png"));
            return img;
        }

        private static Rectangle ToRect(XnaRect r) => new Rectangle(r.X, r.Y, r.Width, r.Height);

        private static void Outline(Graphics g, XnaRect r, Color c) => g.DrawRectangle(new Pen(c, 4), ToRect(r));
    }
}
