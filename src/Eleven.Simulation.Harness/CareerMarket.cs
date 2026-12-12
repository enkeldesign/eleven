using System;
using System.Collections.Generic;
using System.Linq;
using Eleven.Career;

namespace Eleven.Simulation.Harness
{
    /// <summary>A current transfer quote from the career world. Money is in thousands.</summary>
    public sealed class MarketRow
    {
        public int PlayerId, Age, Years, Wage, LowLevel, HighLevel;
        public long Value, Asking;
        public double Level;
        public bool Assigned, Known;
        public string Name = "", Club = "";

        public string Summary => FormattableString.Invariant($"{Name} · {Club} · {Asking:N0}k{(Assigned ? " · Scouting" : "")}");
        public string Details => FormattableString.Invariant(
            $"Age {Age} · {(Known ? FormattableString.Invariant($"Known level {Level:F1}") : $"Estimated level {LowLevel}–{HighLevel}")} · {Years} season{(Years == 1 ? "" : "s")} left\nValue {Value:N0}k · Asking {Asking:N0}k · Wage here {Wage:N0}k/week");
    }

    public static class CareerMarket
    {
        /// <summary>Other clubs' contracted players at a primary position, best level first and stable by id.</summary>
        public static List<MarketRow> Rows(CareerSession session, Position position, bool withinBudget)
        {
            World world = session.World;
            var clubs = world.Clubs.ToDictionary(c => c.Id);
            Club buyer = clubs[session.Club];
            long wageRoom = Finance.WageBudget(world, buyer) - Finance.WageBill(world, buyer);
            TransferRules rules = TransferRules.Reference;
            HashSet<int> listed = Transfers.Listings(world, rules: rules);
            var rows = new List<MarketRow>();
            var scouting = new ScoutingRules();
            foreach (Player p in world.Players)
            {
                if (p.ClubId == buyer.Id || p.ContractYears <= 0 || p.Positions.Count == 0 || p.Positions[0] != position) continue;
                if (!clubs.TryGetValue(p.ClubId, out Club? seller)) continue;
                (long value, long asking) = Transfers.Quote(world, seller, p, seller.Division, listed.Contains(p.Id), rules);
                int wage = Finance.Wage(p, buyer.Division);
                if (withinBudget && (asking > buyer.Balance || wage > wageRoom)) continue;
                int points = Scouting.Points(buyer, p.Id);
                var estimate = Scouting.Seen(world, buyer, p, (double)points / Scouting.FullKnowledge, scouting);
                rows.Add(new MarketRow
                {
                    PlayerId = p.Id, Name = $"{p.FirstName} {p.LastName}", Club = seller.Name,
                    Age = p.Age, Years = p.ContractYears, Level = estimate.Level,
                    Assigned = buyer.ScoutAssignments.Contains(p.Id), Known = points == Scouting.FullKnowledge,
                    LowLevel = (int)Math.Floor(estimate.Low), HighLevel = (int)Math.Ceiling(estimate.High),
                    Value = value, Asking = asking, Wage = wage,
                });
            }

            rows.Sort((a, b) => a.Level != b.Level ? b.Level.CompareTo(a.Level) : a.PlayerId.CompareTo(b.PlayerId));
            return rows;
        }
    }
}
