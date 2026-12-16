using System;

namespace Eleven.Presentation
{
    /// <summary>First team in solid shirts, visitors with a contrasting band, even in monochrome.</summary>
    public readonly struct Strip
    {
        public readonly Rgba Shirt, Shorts;
        public readonly bool Hooped;
        public Rgba Trim => Rgba.Contrast(Shirt, Domain.Pitch) >= 3 ? Shirt : Kit.White;
        public Rgba Band => Shirt.Luminance > 0.32 ? Kit.Navy : Kit.White;
        public Strip(Rgba shirt, Rgba shorts, bool hooped = false) => (Shirt, Shorts, Hooped) = (shirt, shorts, hooped);

        public static Strip Change(Strip home, Rgba shirt, Rgba shorts)
        {
            // Reserve the first shirt. A change strip keeps the original shirt on the shorts.
            if (Rgba.Contrast(home.Shirt, shirt) >= 1.8) return new Strip(shirt, shorts, true);
            return new Strip(home.Shirt.Luminance < 0.25 ? Kit.White : Kit.Navy, shirt, true);
        }
    }

    /// <summary>Original pixel art. Coordinates start at top left, storage at bottom left.</summary>
    internal sealed class Pixels
    {
        public readonly Rgba[] Data;
        private readonly int _w, _h;

        public Pixels(int w, int h)
        {
            _w = w;
            _h = h;
            Data = new Rgba[w * h];
        }

        public void Box(int x, int y, int w, int h, Rgba ink)
        {
            for (int j = Math.Max(0, y); j < Math.Min(_h, y + h); j++)
                for (int i = Math.Max(0, x); i < Math.Min(_w, x + w); i++)
                    Data[(_h - 1 - j) * _w + i] = ink;
        }

        public void Stroke(int x, int y, int dx, int dy, int weight, Rgba ink)
        {
            int steps = Math.Max(1, Math.Max(Math.Abs(dx), Math.Abs(dy)));
            for (int i = 0; i <= steps; i++)
                Box(x + dx * i / steps, y + dy * i / steps, weight, weight, ink);
        }

        public void Outline(Rgba ink)
        {
            // A sentinel alpha lets us edge only original pixels in one pass.
            Rgba edge = ink.WithAlpha(0.99);
            for (int i = 0; i < Data.Length; i++)
            {
                if (Data[i].A != 255) continue;
                if (i % _w > 0) Mark(i - 1);
                if (i % _w < _w - 1) Mark(i + 1);
                if (i >= _w) Mark(i - _w);
                if (i < Data.Length - _w) Mark(i + _w);
            }
            void Mark(int at)
            {
                if (Data[at].A < 255) Data[at] = edge;
            }
            for (int i = 0; i < Data.Length; i++)
                if (Data[i].Equals(edge)) Data[i] = ink;
        }
    }

    public static partial class MatchArt
    {
        public const int Size = 24;
        // Solid arrowhead for a team-mate, forked tail for a threat, both edged in chalk.
        public static Rgba[] Pointer(Strip strip)
        {
            var p = new Pixels(Size, Size);
            for (int x = 1; x < Size - 1; x++)
            {
                int half = (Size - x) / 2;
                int notch = strip.Hooped ? Math.Max(0, 8 - x) : 0;
                for (int y = notch; y < half; y++)
                {
                    bool rim = x <= 2 || y >= half - 2 || (notch > 0 && y < notch + 2);
                    var ink = rim ? Kit.White : strip.Shirt;
                    p.Box(x, 11 - y, 1, 1, ink);
                    p.Box(x, 12 + y, 1, 1, ink);
                }
            }
            return p.Data;
        }

        // A long shaft distinguishes the ball direction from either team's triangle.
        public static Rgba[] BallPointer()
        {
            var p = new Pixels(Size, Size);
            p.Box(1, 9, 12, 6, Domain.Ball);
            for (int x = 11; x <= 22; x++)
            {
                int half = 23 - x;
                p.Box(x, 12 - half, 1, 2 * half, Domain.Ball);
            }
            p.Outline(Ink);
            return p.Data;
        }

        private static readonly int[] East = { 1, 1, 0, -1, -1, -1, 0, 1 };
        private static readonly int[] South = { 0, -1, -1, -1, 0, 1, 1, 1 };
        private static readonly Rgba Ink = ActionSprites.Outline;
        private static readonly Rgba Light = Primitives.Paper0;
        private static readonly Rgba Copper = Domain.SkinCopper;
        private static readonly Rgba Sun = Domain.SkinSun;

        /// <summary>Eight screen headings, counter-clockwise from right. Keep faces upright at both ends.</summary>
        public static Rgba[] Player(Pose pose, int direction, Strip strip, int look = 0)
        {
            var p = new Pixels(Size, Size);
            int dx = East[direction], dy = South[direction];
            int stride = pose == Pose.RunA ? 1 : pose == Pose.RunB ? -1 : 0;
            bool jump = pose == Pose.Header || pose == Pose.Volley;
            bool down = pose == Pose.Slide || pose == Pose.Grounded || pose == Pose.KeeperDive;
            bool dive = pose == Pose.KeeperDive;
            // A dive's gloves point to its left (#101). A slide leads with the boots.
            int ax = dive ? dy : -dx, ay = dive ? -dx : -dy;
            int x = 12 + (down ? ax : stride != 0 ? dx : 0);
            int y = down ? 15 : jump ? 9 : stride != 0 ? 11 : 12;
            Rgba skin = look == 1 ? Copper : look == 2 ? ActionSprites.Skin : Sun;
            Rgba hair = look == 2 ? Primitives.Gold300 : look == 1 ? Ink : ActionSprites.Hair;
            p.Box(7, 18, 12, 3, Domain.BallShadow);
            p.Box(5, 19, 16, 1, Domain.BallShadow);

            for (int side = -1; side <= 1; side += 2)
            {
                int step = stride * side * 4;
                if (side == 1 && (pose == Pose.Kick || pose == Pose.Volley || pose == Pose.Receive))
                    step = pose == Pose.Receive ? 3 : 6;
                int footX = x + side * 2 + step * dx;
                int footY = y + 6 + step * dy / 2 - (step < 0 || jump ? 2 : 0);
                if (down)
                {
                    footX = x - ax * 7 + side * ay * 2;
                    footY = y - ay * 6 + side * ax * 2;
                    if (pose == Pose.Grounded && side == 1) footY -= 3;
                }
                p.Stroke(x + side - 1, y + 1, footX - x - side, footY - y - 2, 2, strip.Shirt);
                p.Box(footX - 1, footY - 1, 2, 2, strip.Trim);
                p.Box(footX - 1 + dx, footY, 3, 2, Ink);
                p.Box(footX + dx, footY, 1, 1, Kit.Grey);

                int reach = pose == Pose.Shield || jump || pose == Pose.Receive ? 7 : 5;
                int hx = x + side * reach - stride * side * dx * 2;
                int hy = y + (jump ? -3 : pose == Pose.Shield ? -1 : pose == Pose.Receive ? 0 : 2) - stride * side * 2;
                if (dive || pose == Pose.KeeperHold)
                {
                    hx = x + (dive ? ax * 8 + side * ay * 3 : side * 2 + dx * 3);
                    hy = y + (dive ? ay * 6 + side * ax * 3 : dy * 4);
                }
                p.Stroke(x + side * 3 - 1, y - 2, hx - x - side * 3, hy - y + 1, 2, strip.Shirt);
                p.Box(hx - 1, hy, 2, 2, dive || pose == Pose.KeeperHold ? Light : skin);
            }

            // Dark seams, white piping and an away hoop survive even at a distant camera.
            p.Box(x - 3, y + 2, 7, 3, strip.Shorts);
            p.Box(x, y + 4, 1, 1, Ink);
            p.Box(x - 4, y - 3, 9, 3, strip.Shirt);
            p.Box(x - 3, y, 7, 3, strip.Shirt);
            p.Box(x - 4, y - 3, 9, 1, strip.Trim);
            p.Box(x - 4, y - 2, 1, 2, strip.Trim);
            p.Box(x + 4, y - 2, 1, 2, strip.Trim);
            if (strip.Hooped) p.Box(x - 3, y + 1, 7, 1, strip.Band);
            else p.Box(x - 2, y + 1, 1, 2, strip.Trim);

            if (down) p.Box(x - 2 - 3 * ax, y - 3 * ay, 5, 2, strip.Shorts);

            int headX = x + (down ? ax * 4 : dx);
            int headY = y + (down ? ay * 4 - 1 : -5);
            p.Box(headX - 2, headY - 2, 5, 5, skin);
            p.Box(headX - 3, headY - 1, 7, 2, skin);
            p.Box(headX - 2, headY - 3, 5, 2, hair);
            p.Box(headX - 3, headY - 2, 7, dy < 0 ? 4 : 2, hair);
            p.Box(headX - 2, headY - 2, look == 1 ? 1 : 3, 1, look == 2 ? Light : ActionSprites.Hair);
            p.Box(headX - 2 * dx - 1, headY - 1, 2, 2, hair);
            if (dy >= 0)
            {
                p.Box(headX + dx * 2 + (dx == 0 ? 1 : 0), headY, 1, 1, Ink);
                if (dx == 0) p.Box(headX - 1, headY, 1, 1, Ink);
                else p.Box(headX + dx * 3, headY + 1, 1, 1, skin);
            }
            else p.Box(headX - 1 - dx, headY + 2, 3, 1, hair);
            p.Outline(Ink);
            return p.Data;
        }
    }
}
