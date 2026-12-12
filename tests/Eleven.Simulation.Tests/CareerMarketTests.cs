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
        public void Assignments_learn_over_elapsed_days_and_survive_a_world_save()
        {
            CareerSession s = Start();
            Club buyer = s.World.Clubs.Single(c => c.Id == s.Club);
            Player[] targets = s.World.Players.Where(p => p.ClubId != buyer.Id && p.Positions[0] == Position.Striker).Take(4).ToArray();
            foreach (Player target in targets.Take(3)) Assert.True(Scouting.Assign(buyer, target));
            Assert.False(Scouting.Assign(buyer, targets[3]));
            Scouting.Pass(s.World, 7);
            Assert.Equal(35, buyer.ScoutKnowledge[targets[0].Id]);
            buyer.ScoutAssignments.Remove(targets[0].Id);
            Scouting.Pass(s.World, 21);
            Assert.Equal(35, buyer.ScoutKnowledge[targets[0].Id]);
            Assert.Equal(140, buyer.ScoutKnowledge[targets[1].Id]);
            var row = CareerMarket.Rows(s, Position.Striker, false).Single(r => r.PlayerId == targets[1].Id);
            Assert.Equal(Development.Level(targets[1]), row.Level);
            byte[] saved = WorldCodec.Encode(s.World);
            World loaded = WorldCodec.Decode(saved);
            Club restored = loaded.Clubs.Single(c => c.Id == buyer.Id);
            Assert.Equal(buyer.ScoutKnowledge.ToArray(), restored.ScoutKnowledge.ToArray());
            Assert.Equal(buyer.ScoutAssignments.ToArray(), restored.ScoutAssignments.ToArray());
            Assert.Equal(saved, WorldCodec.Encode(loaded));
        }

        [Fact]
        public void Simulating_a_fixture_builds_knowledge_only_of_opponents_who_appeared()
        {
            CareerSession s = Start();
            Club buyer = s.World.Clubs.Single(c => c.Id == s.Club);
            var fixture = SeasonEngine.Next(s.Season, s.Rules).Single(f => f.Home == buyer.Id || f.Away == buyer.Id);
            int opponent = fixture.Home == buyer.Id ? fixture.Away : fixture.Home;
            s.Simulate();
            Assert.NotEmpty(buyer.ScoutKnowledge);
            Assert.All(buyer.ScoutKnowledge, entry =>
            {
                Assert.Equal(14, entry.Value);
                Assert.Equal(opponent, s.World.Players.Single(p => p.Id == entry.Key).ClubId);
            });
            Assert.Contains(s.World.Players, p => p.ClubId == opponent && !buyer.ScoutKnowledge.ContainsKey(p.Id));
            Assert.All(s.World.Clubs.Where(c => c.Id != buyer.Id), c => Assert.Empty(c.ScoutKnowledge));
        }

        [Fact]
        public void A_played_away_fixture_counts_only_opponents_with_positive_minutes()
        {
            CareerSession s = Start();
            Fixture fixture = s.Next()!;
            while (fixture.Home == s.Club)
            {
                s.Simulate();
                fixture = s.Next()!;
            }
            Club observer = s.World.Clubs.Single(c => c.Id == s.Club);
            Club opponent = s.World.Clubs.Single(c => c.Id == fixture.Home);
            var lineup = s.LineupFor(fixture);
            int[] theirs = lineup.Where(kv => opponent.Squad.Contains(kv.Value)).Select(kv => kv.Key).ToArray();
            int own = lineup.First(kv => observer.Squad.Contains(kv.Value)).Key;
            int[] watched = { lineup[theirs[0]], lineup[theirs[1]], lineup[own] };
            int[] before = watched.Select(id => Scouting.Points(observer, id)).ToArray();
            var result = new MatchResult(1, 2, 0, 0, 180, 360, Array.Empty<ResultGoal>(), 0).WithPlayers(new[]
            {
                new ResultPlayer(theirs[0], 2, 60, 0, false, 0), new ResultPlayer(theirs[1], 2, 0, 0, false, 0),
                new ResultPlayer(own, 1, 360, 0, false, 0)
            });
            s.Finish(fixture, result);
            Assert.Equal(new[] { before[0] + 14, before[1], before[2] }, watched.Select(id => Scouting.Points(observer, id)));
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
