using System;
using System.Collections.Generic;
using System.Linq;
using Eleven.Career;
using Eleven.Simulation.Harness;
using Xunit;

namespace Eleven.Simulation.Tests
{
    public class CareerMarketTests
    {
        private static CareerSession Start(CareerRole role = CareerRole.ManagerOnly)
        {
            World world = WorldGenerator.Generate(210);
            return CareerSession.Start(world, 210, world.Clubs[0].Id, role, SpikeScenario.Config());
        }

        [Theory]
        [InlineData(CareerRole.PlayerManager)]
        [InlineData(CareerRole.ManagerOnly)]
        public void Browse_lists_other_clubs_contracted_players_by_primary_position_without_changing_the_career(CareerRole role)
        {
            CareerSession s = Start(role);
            Player released = s.World.Players.First(p => p.ClubId != s.Club && p.Positions[0] == Position.Striker);
            s.World.Clubs.Single(c => c.Id == released.ClubId).Squad.Remove(released.Id);
            released.ClubId = 0;
            released.ContractYears = 0;
            byte[] before = WorldCodec.Encode(s.World);
            int matchday = s.Season.Matchday;

            List<MarketRow> rows = CareerMarket.Rows(s, Position.Striker, false);
            Club observer = s.World.Clubs.Single(c => c.Id == s.Club);
            Player[] expected = s.World.Players
                .Where(p => p.ClubId != s.Club && p.ClubId != 0 && p.ContractYears > 0 && p.Positions[0] == Position.Striker)
                .OrderByDescending(p => Scouting.Seen(s.World, observer, p, 0).Level).ThenBy(p => p.Id).ToArray();
            Assert.NotEmpty(expected);
            Assert.Equal(expected.Select(p => p.Id), rows.Select(row => row.PlayerId));
            Player first = expected[0];
            MarketRow row = rows[0];
            Club seller = s.World.Clubs.Single(c => c.Id == first.ClubId);
            Assert.Equal(($"{first.FirstName} {first.LastName}", seller.Name, first.Age, first.ContractYears),
                (row.Name, row.Club, row.Age, row.Years));
            var estimate = Scouting.Seen(s.World, observer, first, 0);
            Assert.Equal(estimate.Level, row.Level);
            Assert.Contains($"Estimated level {Math.Floor(estimate.Low)}–{Math.Ceiling(estimate.High)}", row.Details);
            Assert.Equal(Transfers.Value(first, seller.Division), row.Value);
            Assert.Equal(Finance.Wage(first, s.Division), row.Wage);
            Assert.Equal(before, WorldCodec.Encode(s.World));
            Assert.Equal(matchday, s.Season.Matchday);
        }

        [Fact]
        public void A_clubs_repeatable_error_shrinks_with_knowledge_and_scouting_skill()
        {
            CareerSession s = Start();
            Club club = s.World.Clubs.Single(c => c.Id == s.Club);
            Player target = s.World.Players.First(p => p.ClubId != club.Id);
            Array.Fill(target.Attributes, 10);
            Manager manager = s.World.Managers.Single(m => m.Id == club.ManagerId);
            int scouting = ManagerCompetences.Ids.IndexOf("scouting");
            manager.Competences[scouting] = 1;
            var unknown = Scouting.Seen(s.World, club, target, 0);
            Assert.NotEqual(10, unknown.Level);
            Assert.Equal(2.9, unknown.High - unknown.Level, 10);
            Assert.InRange(10d, unknown.Low, unknown.High);
            Assert.Equal(unknown, Scouting.Seen(s.World, club, target, 0));
            var half = Scouting.Seen(s.World, club, target, 0.5);
            Assert.Equal((unknown.Level - 10) / 2, half.Level - 10, 10);
            manager.Competences[scouting] = 20;
            var skilled = Scouting.Seen(s.World, club, target, 0);
            Assert.Equal(1d, skilled.High - skilled.Level, 10);
            Assert.Equal((10d, 10d, 10d), Scouting.Seen(s.World, club, target, 1));
            Player own = s.World.Players.First(p => p.ClubId == club.Id);
            double actual = Development.Level(own);
            Assert.Equal((actual, actual, actual), Scouting.Seen(s.World, club, own, 0));
        }

        [Fact]
        public void The_budget_filter_includes_the_exact_fee_and_weekly_wage_and_excludes_either_shortfall()
        {
            CareerSession s = Start();
            Club mine = s.World.Clubs.Single(c => c.Id == s.Club);
            Club seller = s.World.Clubs[1];
            Player target = s.World.Players.First(p => p.ClubId == seller.Id && p.Positions[0] == Position.Goalkeeper);
            seller.LastSeason.Amounts[(int)LedgerLine.Broadcasting] = 1_000_000;
            List<Player> squad = s.World.Players.Where(p => p.ClubId == mine.Id).ToList();
            foreach (Player p in squad) p.Wage = 0;
            long asked = Transfers.Asking(s.World, seller, target);
            int wage = Finance.Wage(target, mine.Division);
            mine.Balance = asked;
            squad[0].Wage = checked((int)Finance.WageBudget(s.World, mine) - wage);

            List<MarketRow> Filter() => CareerMarket.Rows(s, Position.Goalkeeper, true);
            Assert.Contains(Filter(), row => row.PlayerId == target.Id && row.Asking == asked);
            mine.Balance--;
            Assert.DoesNotContain(Filter(), row => row.PlayerId == target.Id);
            mine.Balance++;
            squad[0].Wage++;
            Assert.DoesNotContain(Filter(), row => row.PlayerId == target.Id);
            Assert.Contains(CareerMarket.Rows(s, Position.Goalkeeper, false), row => row.PlayerId == target.Id);
            mine.Balance = 0;
            Assert.Empty(Filter());
        }

        [Fact]
        public void An_over_budget_sellers_listed_player_is_quoted_at_value_then_at_the_markup_when_unlisted()
        {
            CareerSession s = Start();
            Club seller = s.World.Clubs[1];
            List<Player> keepers = s.World.Players.Where(p => p.ClubId == seller.Id && p.Positions[0] == Position.Goalkeeper).ToList();
            foreach (Player p in keepers) Array.Fill(p.Attributes, 18);
            Player target = keepers[1];
            Array.Fill(target.Attributes, 15);
            target.Age = 20;
            target.Potential = 20;
            target.Wage = 500;
            seller.LastSeason.Amounts[(int)LedgerLine.Broadcasting] = 1;

            MarketRow Quote() => Assert.Single(CareerMarket.Rows(s, Position.Goalkeeper, false), r => r.PlayerId == target.Id);
            MarketRow listed = Quote();
            Assert.Equal(Transfers.Value(target, seller.Division), listed.Asking);
            Assert.True(Transfers.Asking(s.World, seller, target) > listed.Asking);
            seller.LastSeason.Amounts[(int)LedgerLine.Broadcasting] = 1_000_000;
            Assert.Equal(Transfers.Asking(s.World, seller, target), Quote().Asking);
        }
    }
}
