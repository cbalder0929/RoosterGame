using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace RoosterGame.Battle
{
    public static class KickAnimation
    {
        // The standing pose occupies 229 pixels. Match its scale to the idle rooster.
        public const int ReferenceHeight = 240;
        public const int MalayReferenceHeight = 278;

        // The Malay sheet includes recovery poses. Frames 7 and 8 show full extension.
        public static Rectangle MalaySource(float time)
        {
            var kick = AttackSpec.Kick;
            float recoveryStart = kick.Windup + kick.Active;
            int frame;
            if (time < kick.Windup)
                frame = (int)(7 * time / kick.Windup);
            else if (time < recoveryStart)
                frame = Math.Min(8, 7 + (int)(2 * (time - kick.Windup) / kick.Active));
            else
                frame = Math.Min(15, 9 + (int)(7 * (time - recoveryStart) / kick.Recover));

            // The 1254px grid has fractional cell boundaries and uneven foot baselines.
            ReadOnlySpan<int> feet = [289, 289, 288, 289, 293, 292, 292, 288,
                                      287, 284, 282, 284, 289, 287, 293, 294];
            return new Rectangle(frame % 4 * 1254 / 4, frame / 4 * 1254 / 4, 313, feet[frame] + 11);
        }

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
