using System;
using System.Collections.Generic;
using Eleven.Simulation;
using Eleven.Simulation.Randomness;

namespace Eleven.Career
{
    /// <summary>
    /// Training's knobs (#196), all technical references, not tuned feel. UEFA's Elite Club Injury
    /// Study (Ekstrand, Hägglund and Waldén 2011) measures about 3–4 injuries per 1,000 hours of
    /// training, most of them minor: about 0.004 a footballer a training day of an hour and a
    /// quarter. Gabbett (2016): heavier training builds players, and brings injuries.
    /// </summary>
    public sealed class TrainingRules
    {
        /// <summary>Development's pace (#194) by intensity: Light, Normal, Hard.</summary>
        public double[] Growth = { 0.8, 1.0, 1.25 };

        /// <summary>Recovery's pace (#177) by intensity.</summary>
        public double[] Recovery = { 1.2, 1.0, 0.8 };

        /// <summary>Training injuries' rate by intensity, times <see cref="InjuryPerDay"/>.</summary>
        public double[] Injury = { 0.6, 1.0, 1.5 };

        /// <summary>A fit footballer's chance of an injury in a day's Normal training.</summary>
        public double InjuryPerDay = 0.004;

        /// <summary>Auto: Light below this XI's mean condition; Hard from <see cref="HardFrom"/> with <see cref="HardGapDays"/> or more to the next match.</summary>
        public double LightBelow = 85, HardFrom = 97;

        public int HardGapDays = 7;

        /// <summary>At coaching 1 an assistant estimates condition in bands this wide; coaching 20 reads it to the nearest point.</summary>
        public int AssistantMaxBand = 10;

        /// <summary>Condition points either side of the manager's workload thresholds for a recovery or development preference.</summary>
        public double AssistantPreference = 3;

        public static TrainingRules Reference => new TrainingRules();
    }

    /// <summary>The assistant's standing training advice for one recovery interval (#219).</summary>
    public readonly struct TrainingAdvice
    {
        public readonly int Coaching, EstimatedCondition, Days;
        public readonly bool FavoursDevelopment;
        public readonly TrainingIntensity Intensity;

        public TrainingAdvice(int coaching, bool favoursDevelopment, double xiCondition, int days, TrainingRules rules)
        {
            Coaching = coaching;
            FavoursDevelopment = favoursDevelopment;
            Days = days;
            int band = 1 + (int)Math.Round((20 - coaching) * (rules.AssistantMaxBand - 1) / 19.0);
            EstimatedCondition = Math.Min(100, (int)Math.Round(xiCondition / band) * band);
            double preference = favoursDevelopment ? rules.AssistantPreference : -rules.AssistantPreference;
            Intensity = Training.Choose(EstimatedCondition + preference, days, rules);
        }
    }

    /// <summary>A footballer injured in training (#196): who, and his days out.</summary>
    public readonly struct TrainingInjury
    {
        public readonly int Player, Days;

        public TrainingInjury(int player, int days)
        {
            Player = player;
            Days = days;
        }
    }

    /// <summary>
    /// Training (#196): each club's intensity sets, between matches, how fast its footballers
    /// develop and recover, and how often they're injured in training.
    /// </summary>
    public static class Training
    {
        /// <summary>The intensity a manager chooses on Auto: by his XI's mean condition at its last kick-off and the days to his next match.</summary>
        public static TrainingIntensity Choose(double xiCondition, int gapDays, TrainingRules? rules = null)
        {
            rules ??= TrainingRules.Reference;
            if (xiCondition < rules.LightBelow) return TrainingIntensity.Light;
            return xiCondition >= rules.HardFrom && gapDays >= rules.HardGapDays ? TrainingIntensity.Hard : TrainingIntensity.Normal;
        }

        /// <summary>The same assistant on each visit and after loading; only the observable XI condition and calendar change.</summary>
        public static TrainingAdvice Assistant(ulong seed, int club, double xiCondition, int days, TrainingRules? rules = null)
        {
            int coaching = 1 + (int)(20 * CounterRng.Uniform(seed, 0, RandomStream.Assistant, club, 0));
            bool development = CounterRng.Uniform(seed, 0, RandomStream.Assistant, club, 1) < 0.5;
            return new TrainingAdvice(coaching, development, xiCondition, days, rules ?? TrainingRules.Reference);
        }

        /// <summary>An intensity's row of a knob: Light, Normal or Hard; Auto reads as Normal.</summary>
        public static double Of(double[] row, TrainingIntensity intensity) =>
            intensity == TrainingIntensity.Light ? row[0] : intensity == TrainingIntensity.Hard ? row[2] : row[1];

        /// <summary>
        /// The <paramref name="days"/> to the next matchday: each club's footballers recover by its
        /// intensity, the injured heal, and each fit footballer may be injured in training, his
        /// layoff in the minor bands (#176). Returns those injured.
        /// </summary>
        public static List<TrainingInjury> Pass(World world, Season season, int days, IReadOnlyDictionary<int, TrainingIntensity> intensity, SquadRules squad, TrainingRules? rules = null)
        {
            rules ??= TrainingRules.Reference;
            var injuries = new List<TrainingInjury>();
            long tick = (long)season.Number * 1024 + season.Matchday;
            foreach (Player p in world.Players)
            {
                TrainingIntensity t = intensity.TryGetValue(p.ClubId, out TrainingIntensity x) ? x : TrainingIntensity.Normal;
                bool fit = p.InjuredDays == 0;

                // The injured heal and everyone recovers, as Availability.Pass, at the intensity's pace.
                if (p.InjuredDays > 0) p.InjuredDays = Math.Max(0, p.InjuredDays - days);
                int recovered = squad.RecoveryDays > 0 ? (int)Math.Round(days * squad.ConditionCostPerMatch / squad.RecoveryDays * Of(rules.Recovery, t)) : 100;
                if (p.Fitness < 100) p.Fitness = Math.Min(100, p.Fitness + recovered);
                if (!fit) continue;

                // A fit footballer may be injured in training on any of the days; he heals over the rest.
                double chance = rules.InjuryPerDay * Of(rules.Injury, t);
                for (int d = 0; d < days; d++)
                {
                    if (CounterRng.Uniform(world.Seed, tick, RandomStream.Training, p.Id, 3 * d) >= chance) continue;
                    int layoff = Availability.LayoffFrom(
                        CounterRng.Uniform(world.Seed, tick, RandomStream.Training, p.Id, 3 * d + 1),
                        CounterRng.Uniform(world.Seed, tick, RandomStream.Training, p.Id, 3 * d + 2), 1, squad);
                    injuries.Add(new TrainingInjury(p.Id, layoff));
                    p.InjuredDays = Math.Max(0, layoff - (days - d - 1));
                    break;
                }
            }

            return injuries;
        }
    }
}
