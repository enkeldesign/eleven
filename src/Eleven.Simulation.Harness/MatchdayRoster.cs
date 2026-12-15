#nullable enable
using System.Collections.Generic;
using Eleven.Career;

namespace Eleven.Simulation.Harness
{
    /// <summary>Bind once at kick-off. The substitution changes the active id, never a shirt's owner.</summary>
    public sealed class MatchdayRoster
    {
        private readonly Dictionary<int, (int Club, int Look, string Name, string Skill)> _entries =
            new Dictionary<int, (int, int, string, string)>();

        private static readonly (string Id, string Label)[] Skills =
        {
            ("topSpeed", "Pace"), ("dribbling", "Dribble"), ("shortPassing", "Pass"), ("vision", "Vision"),
            ("tackling", "Tackle"), ("strength", "Strength"), ("firstTouch", "Touch"), ("heading", "Header"),
            ("finishing", "Finish"), ("shootingPower", "Power"), ("curve", "Curve"), ("longPassing", "Long ball"),
            ("keeperReflexes", "Reflexes"), ("keeperHandling", "Handling"),
        };

        public MatchdayRoster(World world, IReadOnlyDictionary<int, int> lineup, int club)
        {
            foreach (var pair in lineup)
            {
                Player? p = world.Players.Find(x => x.Id == pair.Value);
                if (p == null) continue;
                string name = p.FirstName.Length == 0 ? p.LastName : p.FirstName[0] + ". " + p.LastName;
                _entries.Add(pair.Key, (p.ClubId, p.Id % 3, name, p.ClubId == club ? Specialty(p) : ""));
            }
        }

        public int Look(int id) => _entries.TryGetValue(id, out var e) ? e.Look : 0;
        public string Name(int id) => _entries.TryGetValue(id, out var e) ? e.Name : "";
        public string Trait(int id) => _entries.TryGetValue(id, out var e) ? e.Skill : "";
        public string Credit(int id, int scoringClub) =>
            _entries.TryGetValue(id, out var e) ? e.Name + (e.Club == scoringClub ? "" : " (OG)") : "";

        // A single signature skill from those mapped into play. Never compute an overall.
        private static string Specialty(Player p)
        {
            int best = 0;
            string label = "";
            bool keeper = p.Positions.Count > 0 && p.Positions[0] == Position.Goalkeeper;
            foreach (var skill in Skills)
            {
                if (skill.Id.StartsWith("keeper", System.StringComparison.Ordinal) != keeper) continue;
                int value = p.Attributes[PlayerAttributes.Index(skill.Id)];
                if (value <= best) continue;
                best = value;
                label = skill.Label;
            }
            return label + " " + best;
        }
    }
}
