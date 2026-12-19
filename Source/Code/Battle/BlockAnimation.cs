using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace RoosterGame.Battle
{
    // Frame lookup for Content/Characters/rooster_block.png (built by Tools/block_sheet.py).
    // Used for blocking and for the peck; shared by the level player and the battle fighters.
    public static class BlockAnimation
    {
        private const int Columns = 6, Rows = 2;
        private const float Fps = 30f, PeckFps = 20f;

        // The two rows have uneven spacing. Center each pose and keep feet 11px above the bottom.
        public static Rectangle MalaySource(float guardTime, float releaseTime)
        {
            int frame = releaseTime > 0 ? Math.Min(11, 7 + (int)(releaseTime * Fps))
                                        : Math.Min(6, (int)(guardTime * Fps));
            ReadOnlySpan<int> centers = [193, 580, 960, 1340, 1690, 2018, 192, 552, 916, 1287, 1625, 1973];
            ReadOnlySpan<int> widths = [330, 346, 364, 358, 330, 304, 322, 318, 324, 314, 322, 320];
            ReadOnlySpan<int> feet = [322, 319, 316, 310, 308, 308, 314, 314, 315, 316, 316, 317];
            return new Rectangle(centers[frame] - widths[frame] / 2, frame / 6 * 362 + feet[frame] - 305,
                                 widths[frame], 316);
        }

        public const float MalayReleaseDuration = 5 / Fps;

        // Sheet frames (0 = standing, 11 = lowest crouch). A twitch: snap down past the guard pose,
        // recoil, and hold the last entry. Resting there takes 0.1 s.
        private static readonly int[] Sequence = { 2, 6, 5, 4 };

        // Matches AttackSpec.Peck at 0.05 s per entry: 2 wind-up, 2 strike, 4 recover.
        private static readonly int[] PeckSequence = { 1, 3, 7, 8, 7, 5, 3, 1 };

        /// <summary>Source rectangle after <paramref name="time"/> seconds of blocking; holds the last pose.</summary>
        public static Rectangle Source(Texture2D sheet, float time) => Frame(sheet, Sequence, time * Fps);

        /// <summary>Source rectangle <paramref name="time"/> seconds into a peck.</summary>
        public static Rectangle PeckSource(Texture2D sheet, float time) => Frame(sheet, PeckSequence, time * PeckFps);

        private static Rectangle Frame(Texture2D sheet, int[] sequence, float step)
        {
            int frame = sequence[Math.Min((int)step, sequence.Length - 1)];
            int w = sheet.Width / Columns, h = sheet.Height / Rows;
            return new Rectangle(frame % Columns * w, frame / Columns * h, w, h);
        }
    }
}
