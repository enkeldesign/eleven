using System;

namespace Eleven.Presentation
{
    /// <summary>Hand-built stadium tiles and the title panorama. No network, fonts or imported assets.</summary>
    public static partial class MatchArt
    {
        public const int CoverWidth = 256, CoverHeight = 144;
        public const int StandWidth = 240, StandHeight = 88;
        private static readonly Rgba Night = Primitives.Night900;
        private static readonly Rgba Beam = Primitives.Sky300;
        private static readonly Rgba Dusk = Domain.StadiumDusk;
        private static readonly Rgba Sunset = Domain.StadiumSunset;
        private static readonly Rgba Gold = Primitives.Gold300;
        private static readonly Rgba Moss = Domain.CoverTurfDark;
        private static readonly Rgba Lawn = Domain.CoverTurfLight;
        private static readonly Rgba[] Sky = { Night, Kit.Navy, Dusk, Primitives.Violet700, Domain.StadiumGlow, Sunset };
        private static readonly Rgba[] Fans = { Kit.Navy, Dusk, Kit.Blue, Kit.Maroon, Kit.Red, Kit.Grey, Kit.White, Kit.SkyBlue };
        private static readonly Rgba[] Faces = { Copper, Sun, ActionSprites.Skin };

        // Coordinates are sufficient for window lights and crowd variation. No simulation streams.
        private static int Speck(int x, int y)
        {
            int v = (x + 101) * 157 + (y + 79) * 337;
            return ((v ^ (v >> 4)) * 1093 >> 3) & 255;
        }

        // Custom terrace lettering. Each bit is one brick of a five-wide, seven-high letter.
        private static readonly int[][] Word =
        {
            new[] {31,31,24,30,24,31,31}, new[] {24,24,24,24,24,31,31},
            new[] {31,31,24,30,24,31,31}, new[] {27,27,27,27,27,14,4},
            new[] {31,31,24,30,24,31,31}, new[] {17,25,29,31,23,19,17},
        };

        private static void Logo(Pixels p, int left, int top, int s, Rgba colour)
        {
            for (int i = 0; i < Word.Length; i++)
                for (int y = 0; y < 7; y++)
                    for (int x = 0; x < 5; x++)
                        if ((Word[i][y] & (16 >> x)) != 0)
                            for (int j = 0; j < s; j++)
                                p.Box(left + (6 * i + x) * s + (7 * s - y * s - j) / 5, top + y * s + j, s, 1, colour);
        }

        public static Rgba[] Cover()
        {
            var p = new Pixels(CoverWidth, CoverHeight);
            for (int i = 0; i < Sky.Length; i++) p.Box(0, i * 13, CoverWidth, 13, Sky[i]);
            for (int x = 0; x < CoverWidth; x++)
            {
                int n = Speck(x, 1);
                if (n < 38) p.Box(x, Speck(x, 2) % 39, 1, 1, Beam);
                if (n > 209) p.Box(x, 58 + n % 15, n % 21, 1, Gold);
                int ridge = 66 + Math.Min(x, 255 - x) / 9 + Speck(x / 4, 3) % 4;
                p.Box(x, ridge, 1, 28, Dusk);
            }
            for (int x = 0; x < CoverWidth; x += 6)
            {
                int y = 72 + Speck(x, 4) % 12;
                p.Box(x, y, 7, 18, Kit.Navy);
                p.Box(x + 2, y - 3, 1, 4, Kit.Navy);
                for (int k = 0; k < 4; k++)
                    if (Speck(x, k) < 140) p.Box(x + 1 + k % 2 * 3, y + 2 + k / 2 * 3, 2, 1, Gold);
            }
            p.Box(0, 85, 256, 31, Ink);
            for (int x = 0; x < CoverWidth; x++)
            {
                int roof = 84 - Math.Max(0, Math.Abs(128 - x) - 74) / 4;
                p.Box(x, roof, 1, 18, Night);
                p.Box(x, roof, 1, 1, Sunset);
                p.Box(x, roof + 3, 1, 1, Beam);
                for (int y = roof + 6; y < 109; y += 2)
                    if (x % 18 > 1 && y != 98) p.Box(x, y, 1, 1, Fans[Speck(x, y) % 8]);
            }
            foreach (int side in new[] { -1, 1 })
            {
                int x = 128 + side * 107;
                p.Box(x - 2, 58, 5, 28, Night);
                p.Stroke(x, 58, side * 14, 24, 2, Night);
                p.Stroke(x, 58, -side * 14, 24, 2, Night);
                p.Box(x - 13, 46, 26, 13, Ink);
                for (int i = 0; i < 6; i++)
                    for (int j = 0; j < 3; j++)
                        p.Box(x - 11 + i * 4, 48 + j * 3, 3, 2, j == 2 ? Beam : Light);
                p.Box(x, 41, 1, 4, Light);
                p.Box(x - 2, 43, 5, 1, Light);
            }
            for (int i = 0; i < 16; i++) p.Box(i * 16, 110, 15, 3, i % 2 == 0 ? Kit.Blue : Kit.White);
            for (int y = 0; y < 31; y++)
            {
                int span = 15 + y / 2;
                p.Box(0, 113 + y, 256, 1, Moss);
                for (int i = -10; i <= 10; i += 2) p.Box(128 + i * span, 113 + y, span, 1, Lawn);
                p.Box(127, 113 + y, 2, 1, Light);
                if (y < 27)
                {
                    int r = (int)(Math.Sqrt(169 - (13 - y) * (13 - y)) * 3);
                    int weight = Math.Abs(y - 13) > 10 ? 13 : 3;
                    p.Box(128 - r - weight + 1, 113 + y, weight, 1, Light);
                    p.Box(128 + r - 1, 113 + y, weight, 1, Light);
                }
            }
            p.Box(0, 114, 256, 1, Light);
            p.Box(125, 126, 6, 2, Light);
            for (int y = 9; y >= 0; y--) Logo(p, 19, 13 + y, 6, y > 5 ? Ink : y > 2 ? Kit.Red : Gold);
            Logo(p, 19, 13, 6, Light);
            return p.Data;
        }

        public static Rgba[] Net()
        {
            var p = new Pixels(120, 40);
            for (int y = 0; y < 40; y++)
            {
                int inset = (40 - y) / 5;
                p.Box(inset, y, 120 - 2 * inset, 1, Ink.WithAlpha(y < 12 ? 0.54 : 0.26));
                for (int x = inset; x < 120 - inset; x++)
                    if (y % 6 == 0 || (x + y / 3) % 6 == 0)
                        p.Box(x, y, 1, 1, Light.WithAlpha(0.58));
            }
            p.Stroke(0, 37, 8, -36, 2, Domain.PitchLine);
            p.Stroke(118, 37, -8, -36, 2, Domain.PitchLine);
            p.Box(8, 1, 104, 2, Domain.PitchLine);
            return p.Data;
        }

        public static Rgba[] Football()
        {
            var p = new Pixels(12, 12);
            p.Box(3, 1, 6, 10, Domain.Ball);
            p.Box(1, 3, 10, 6, Domain.Ball);
            p.Box(2, 2, 8, 8, Domain.Ball);
            p.Box(3, 2, 5, 2, Light);
            p.Box(4, 5, 3, 3, Ink);
            p.Box(8, 2, 2, 2, Ink);
            p.Box(1, 4, 1, 3, Ink);
            p.Box(7, 9, 2, 1, Ink);
            p.Outline(Ink);
            return p.Data;
        }

        public static Rgba[] Terrace()
        {
            var p = new Pixels(StandWidth, StandHeight);
            p.Box(0, 0, StandWidth, StandHeight, Night);
            for (int j = 0; j < 7; j++)
            {
                int y = 2 + j * 9;
                p.Box(0, y, 12, 4, Primitives.Slate700);
                for (int i = 0; i < 28; i++)
                {
                    int x = 13 + i * 8 + j % 2;
                    int n = Speck(i, j);
                    if (n % 17 == 0) continue;
                    Rgba shirt = Fans[n % Fans.Length];
                    p.Box(x, y + 4, 7, 4, shirt);
                    p.Box(x + 2, y + 1, 4, 4, Faces[n % 3]);
                    p.Box(x + 2, y, 4, 2, n % 5 == 0 ? Gold : Ink);
                    if (n % 11 == 0) p.Box(x - 1, y - 1, 10, 2, Light);
                    if (n % 7 == 0) p.Box(x + 6, y + 1, 2, 4, Faces[n % 3]);
                }
            }
            p.Box(0, 64, StandWidth, 2, Kit.Grey);
            for (int i = 0; i < 3; i++)
            {
                int x = i * 80;
                p.Box(x, 68, 78, 17, i == 1 ? Kit.Blue : Kit.White);
                if (i == 1) Logo(p, x + 3, 69, 2, Light);
                else for (int j = 0; j < 9; j++)
                    p.Stroke(x + 3 + j * 8, 80, 5, -10, 3, j < 5 ? Kit.Navy : Kit.Red);
            }
            return p.Data;
        }
    }
}
