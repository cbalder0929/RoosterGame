using System;
using Microsoft.Xna.Framework;

namespace RoosterGame.Battle
{
    public static class PeckAnimation
    {
        public static Rectangle MalaySource(float time)
        {
            var peck = AttackSpec.Peck;
            float recoveryStart = peck.Windup + peck.Active;
            int frame;
            if (time < peck.Windup)
                frame = (int)(5 * time / peck.Windup);
            else if (time < recoveryStart)
                frame = Math.Min(6, 5 + (int)(2 * (time - peck.Windup) / peck.Active));
            else
                frame = Math.Min(11, 7 + (int)(5 * (time - recoveryStart) / peck.Recover));

            // Uneven columns on the original sheet. Keep the feet 11px above the bottom.
            ReadOnlySpan<int> left = [13, 369, 722, 1078, 1439, 1805, 0, 375, 731, 1090, 1453, 1817];
            ReadOnlySpan<int> width = [302, 313, 336, 353, 352, 363, 360, 334, 329, 316, 298, 293];
            ReadOnlySpan<int> feet = [301, 299, 297, 295, 294, 293, 291, 293, 294, 296, 299, 301];
            return new Rectangle(left[frame], frame / 6 * 362 + feet[frame] - 289, width[frame], 300);
        }
    }
}
