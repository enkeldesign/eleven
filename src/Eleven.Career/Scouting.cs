#nullable enable
using System;
using System.Collections.Generic;
using Eleven.Simulation;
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
        public const int AssignmentLimit = 3;
        public const int FullKnowledge = 140, DailyGain = 5, AppearanceGain = 14;

        public static int Points(Club observer, int target) => observer.ScoutKnowledge.TryGetValue(target, out int points) ? points : 0;

        public static bool Assign(Club observer, Player target)
        {
            if (target.ClubId == observer.Id || target.ClubId == 0 || target.ContractYears < 1) return false;
            if (observer.ScoutAssignments.Contains(target.Id)) return true;
            if (observer.ScoutAssignments.Count >= AssignmentLimit || Points(observer, target.Id) == FullKnowledge) return false;
            observer.ScoutAssignments.Add(target.Id);
            observer.ScoutKnowledge[target.Id] = Points(observer, target.Id);
            return true;
        }

        public static void Stop(Club club, int target)
        {
            club.ScoutAssignments.Remove(target);
            if (Points(club, target) == 0) club.ScoutKnowledge.Remove(target);
        }

        public static void Pass(World world, int days)
        {
            foreach (Club club in world.Clubs)
                foreach (int target in club.ScoutAssignments)
                    Gain(club, target, Math.Clamp(days, 0, FullKnowledge) * DailyGain);
        }

        public static void Observe(Club observer, Club opponent, MatchResult result, IReadOnlyDictionary<int, int> lineup)
        {
            var seen = new HashSet<int>();
            foreach (ResultPlayer line in result.Players)
                if (line.Seconds > 0 && lineup.TryGetValue(line.Player, out int id) && opponent.Squad.Contains(id) && seen.Add(id))
                    Gain(observer, id, AppearanceGain);
        }

        private static void Gain(Club club, int target, int amount) =>
            club.ScoutKnowledge[target] = Math.Min(FullKnowledge, Points(club, target) + amount);

        internal static void RefreshAssignments(World world)
        {
            foreach (Club club in world.Clubs)
            {
                foreach (int id in new List<int>(club.ScoutAssignments))
                {
                    Player? p = world.Players.Find(candidate => candidate.Id == id);
                    if (p == null || p.ClubId == club.Id || p.ClubId == 0 || p.ContractYears < 1) Stop(club, id);
                }
            }
        }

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
