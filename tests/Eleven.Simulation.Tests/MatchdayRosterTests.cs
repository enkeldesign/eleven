using Eleven.Career;
using Eleven.Simulation.Harness;
using Xunit;

namespace Eleven.Simulation.Tests
{
    public class MatchdayRosterTests
    {
        [Theory]
        [InlineData(5)]
        [InlineData(10)]
        public void Identity_follows_both_teams_and_benches_without_exposing_rivals(int side)
        {
            World w = QuickMatch.World;
            int home = w.Clubs[1].Id, away = w.Clubs[3].Id;
            var ids = CareerSquads.Lineup(w, home, away, side);
            var sheet = new MatchdayRoster(w, ids, home);
            Assert.True(ids.Count >= (side + 1) * 2);
            if (side == 10) Assert.True(ids.Count > 22);
            foreach (var pair in ids)
            {
                Player p = w.Players.Find(x => x.Id == pair.Value)!;
                Assert.Contains(p.LastName, sheet.Name(pair.Key));
                Assert.Equal(p.ClubId == home, sheet.Trait(pair.Key).Length > 0);
                Assert.Contains(p.LastName, sheet.Credit(pair.Key, home));
                Assert.Equal(p.ClubId != home, sheet.Credit(pair.Key, home).Contains("(OG)"));
            }
            Assert.Empty(sheet.Credit(0, home));
            Assert.Empty(sheet.Name(-1));
        }
    }
}
