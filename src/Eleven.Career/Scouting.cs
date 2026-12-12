#nullable enable
using System;
using Eleven.Simulation.Randomness;

namespace Eleven.Career
{
    /// <summary>Technical defaults from #207. Spread is the maximum absolute error in levels.</summary>
    public sealed class ScoutingRules
    {
        public double BaseSpread = 2;
        public double SameDivisionKnowledge = 0.5;
        public double OtherDivisionKnowledge = 0.25;
        public double LeastSkilledScale = 1.45;
        public double MostSkilledScale = 0.5;
    }

    public static class Scouting
    {
        public static bool Assign(Club observer, Player target) => false;

        public static void Pass(World world, int days) { }

        public static (double Level, double Low, double High) Seen(World world, Club observer, Player target, double knowledge, ScoutingRules? rules = null)
        {
            double level = Development.Level(target);
            if (observer.Id == target.ClubId || knowledge >= 1) return (level, level, level);
            rules ??= new ScoutingRules();
            Manager? manager = world.Managers.Find(m => m.Id == observer.ManagerId);
            double skill = manager?.Competences[ManagerCompetences.Ids.IndexOf("scouting")] ?? 10.5;
            double fraction = (Math.Clamp(skill, 1, 20) - 1) / 19;
            double scale = rules.LeastSkilledScale + fraction * (rules.MostSkilledScale - rules.LeastSkilledScale);
            double spread = rules.BaseSpread * scale * (1 - Math.Clamp(knowledge, 0, 1));
            double draw = CounterRng.Uniform(world.Seed, 0, RandomStream.Scouting, observer.Id, target.Id);
            double estimate = Math.Clamp(level + (2 * draw - 1) * spread, 1, 20);
            return (estimate, Math.Max(1, estimate - spread), Math.Min(20, estimate + spread));
        }
    }
}
