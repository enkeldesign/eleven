using System;

namespace Eleven.Career
{
    /// <summary>Technical defaults from #207. Spread is the maximum absolute error in levels.</summary>
    public sealed class ScoutingRules
    {
        public double BaseSpread = 2;
        public double LeastSkilledScale = 1.45;
        public double MostSkilledScale = 0.5;
    }

    public static class Scouting
    {
        public static (double Level, double Low, double High) Seen(World world, Club observer, Player target, double knowledge, ScoutingRules? rules = null)
        {
            double level = Development.Level(target);
            return (level, level, level);
        }
    }
}
