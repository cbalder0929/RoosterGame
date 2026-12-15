using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace RoosterGame.Battle
{
    public static class KickAnimation
    {
        // The standing pose occupies 229 pixels. Match its scale to the idle rooster.
        public const int ReferenceHeight = 240;

        public static Rectangle Source(Texture2D sheet, float time)
        {
            var kick = AttackSpec.Kick;
            int frame;
            if (time < kick.Windup)
                frame = (int)(11 * time / kick.Windup);
            else if (time < kick.Windup + kick.Active)
                frame = Math.Min(15, 11 + (int)(5 * (time - kick.Windup) / kick.Active));
            else
                frame = Math.Max(0, 15 - (int)(16 * (time - kick.Windup - kick.Active) / kick.Recover));

            int w = sheet.Width / 4, h = sheet.Height / 4;
            return new Rectangle(frame % 4 * w, frame / 4 * h, w, h);
        }
    }
}
