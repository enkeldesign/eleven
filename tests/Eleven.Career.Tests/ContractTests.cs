using System;
using System.Collections.Generic;
using System.Linq;
using Eleven.Simulation;
using Eleven.Simulation.Encoding;
using Xunit;

namespace Eleven.Career.Tests
{
    /// <summary>
    /// #201: contracts. The generator's lengths by age and a youth's first; each turn running
    /// them down, renewing those a club wants within its wage budget and releasing the rest; the
    /// free agents signed by clubs short of a position, or retiring after a season unsigned;
    /// every footballer accounted for; and the world's bytes keeping them, a format-9 world read
    /// by the rules.
    /// </summary>
    public class ContractTests
    {
        private static readonly ContractRules Rules = ContractRules.Reference;
        private static readonly CompetitionRules Competition = CompetitionRules.Reference;

        private static (World World, Season Season) New(ulong seed = 0x201)
        {
            World w = WorldGenerator.Generate(seed);
            Season s = SeasonEngine.Start(w, 1, seed, SeasonEngine.FirstRanking(w), Competition);
            return (w, s);
        }

        private static Dictionary<int, int> Divisions(World w) => w.Clubs.ToDictionary(c => c.Id, c => c.Division);

        private static Player Set(Player p, int age, int level, int contract)
        {
            p.Age = age;
            for (int i = 0; i < p.Attributes.Length; i++) p.Attributes[i] = level;
            p.Potential = Math.Max(p.Potential, level);
            p.ContractYears = contract;
            return p;
        }

        // Every club's budget ample: last season's revenue large.
        private static void Rich(World w)
        {
            foreach (Club c in w.Clubs) c.LastSeason.Amounts[(int)LedgerLine.Broadcasting] = 1_000_000;
        }

        [Fact]
        public void Preview_is_read_only_and_clearing_an_order_leaves_auto_to_the_new_division()
        {
            (World w, _) = New();
            Rich(w);
            Club club = w.Clubs.First(c => c.Division == 2);
            Player veteran = Set(w.Players.First(p => p.ClubId == club.Id), 33, 12, 1);
            byte[] before = WorldCodec.Encode(w);
            Contracts.Decision preview = Contracts.Plan(w, club, club.Division, false).Single(d => d.Player == veteran);
            Assert.True(preview.Renew);
            Assert.Equal(before, WorldCodec.Encode(w));
            Assert.False(Contracts.SetChoice(w.Clubs[0], veteran, ContractChoice.Release));
            Assert.True(Contracts.SetChoice(club, veteran, ContractChoice.Release));
            Assert.True(Contracts.SetChoice(club, veteran, ContractChoice.Renew));
            Assert.True(Contracts.SetChoice(club, veteran, ContractChoice.Auto));
            Assert.Equal(before, WorldCodec.Encode(w));
            var promoted = Divisions(w);
            promoted[club.Id] = 1;
            Assert.Contains(veteran, Contracts.Turn(w, 2, promoted).Released);
        }

        [Fact]
        public void Manual_releases_free_wages_before_manual_renewals_and_each_order_is_consumed()
        {
            (World w, _) = New();
            Club club = w.Clubs.First(c => c.Division == 2);
            List<Player> squad = w.Players.Where(p => p.ClubId == club.Id).ToList();
            foreach (Player p in squad) p.ContractYears = 3;
            Player keep = Set(squad[0], 29, 4, 1), sell = Set(squad[1], 25, 16, 1);
            keep.Wage = 1;
            sell.Wage = Finance.Wage(keep, club.Division) + 10;
            club.LastSeason.Days = 217;
            long bill = Finance.WageBill(w, club);
            club.LastSeason.Amounts[(int)LedgerLine.Broadcasting] = (long)Math.Round(bill * 31 / FinanceRules.Reference.WageShare[1]);
            club.ContractChoices[keep.Id] = ContractChoice.Renew;
            club.ContractChoices[sell.Id] = ContractChoice.Release;

            ContractTurn turn = Contracts.Turn(w, 2, Divisions(w));
            Assert.Contains(keep, turn.Renewed);
            Assert.Contains(sell, turn.Released);
            Assert.Equal((Finance.Wage(keep, club.Division), Contracts.RenewYears(keep.Age)), (keep.Wage, keep.ContractYears));
            Assert.Empty(club.ContractChoices);
        }

        [Fact]
        public void A_requested_raise_outside_the_budget_is_refused_and_the_reason_survives_a_save()
        {
            (World w, _) = New();
            Club club = w.Clubs[1];
            foreach (Player p in w.Players.Where(p => p.ClubId == club.Id)) p.ContractYears = 3;
            Player raise = Set(w.Players.First(p => p.ClubId == club.Id), 28, 17, 1);
            raise.Wage = 1;
            club.LastSeason.Amounts[(int)LedgerLine.Broadcasting] = 1;
            club.ContractChoices[raise.Id] = ContractChoice.Renew;
            Contracts.Turn(w, 2, Divisions(w));

            Assert.Contains(WorldCodec.Decode(WorldCodec.Encode(w)).LastMoves,
                m => m.PlayerId == raise.Id && m.From == club.Id && m.To == 0 && m.RenewalOverBudget);
        }

        [Fact]
        public void Saving_keeps_choices_and_an_older_world_defaults_to_auto()
        {
            (World w, _) = New();
            Club club = w.Clubs[0];
            Player p = w.Players.First(p => p.ClubId == club.Id && p.ContractYears == 1);
            byte[] original = WorldCodec.Encode(w);
            club.ContractChoices[p.Id] = ContractChoice.Release;
            World saved = WorldCodec.Decode(WorldCodec.Encode(w));
            Assert.True(saved.Clubs[0].ContractChoices.TryGetValue(p.Id, out ContractChoice choice));
            Assert.Equal(ContractChoice.Release, choice);

            // The empty format-12 and format-13 sections end with three zero counts.
            var eleven = new CanonicalWriter(original.Length);
            eleven.WriteBytes(original[..4]);
            eleven.WriteInt32(11);
            eleven.WriteBytes(original[8..^12]);
            World migrated = WorldCodec.Decode(eleven.ToArray());
            Assert.All(migrated.Clubs, c => Assert.Empty(c.ContractChoices));
            Assert.Equal(original, WorldCodec.Encode(migrated));
        }

        [Fact]
        public void A_format_12_save_keeps_market_instructions_and_starts_without_scout_reports()
        {
            (World w, _) = New();
            Club buyer = w.Clubs[0];
            Player target = w.Players.First(p => p.ClubId != buyer.Id);
            Assert.True(Transfers.SetBid(buyer, target, 300));
            byte[] current = WorldCodec.Encode(w);
            var prior = new CanonicalWriter(current.Length);
            prior.WriteBytes(current[..4]);
            prior.WriteInt32(12);
            prior.WriteBytes(current[8..^4]); // Format 13 appends an empty scouting count.
            World migrated = WorldCodec.Decode(prior.ToArray());
            Assert.All(migrated.Clubs, c => Assert.Empty(c.ScoutKnowledge));
            Assert.Equal(300, Assert.Single(migrated.Clubs[0].Shortlist).MaximumFee);
            Assert.Equal(current, WorldCodec.Encode(migrated));
        }

        [Fact]
        public void The_generators_contracts_run_one_to_five_seasons_shorter_for_the_older_and_a_youths_is_his_first()
        {
            (World w, _) = New();
            foreach (Player p in w.Players)
            {
                Assert.Equal(Contracts.FirstContract(w.Seed, p.Id, p.Age), p.ContractYears);
                (int low, int high) = p.Age < Rules.PrimeFrom ? (2, Rules.YoungLongest) : p.Age < Rules.OldFrom ? (1, Rules.PrimeLongest) : (1, Rules.OldLongest);
                Assert.InRange(p.ContractYears, low, high);
                Assert.Equal(0, p.FreeSince);
            }

            Assert.Equal(Enumerable.Range(1, 5), w.Players.Select(p => p.ContractYears).Distinct().OrderBy(x => x));
            Assert.Equal(new[] { 4, 3, 2, 1 }, new[] { 20, 25, 30, 33 }.Select(a => Contracts.RenewYears(a)));

            // A youth signs his first contract.
            foreach (Player p in w.Players.Where(p => p.ClubId == w.Clubs[0].Id).Take(3).ToList()) p.Age = 50;
            Development.Rollover(w, 2);
            List<Player> youth = w.Players.Where(p => p.Joined == 2).ToList();
            Assert.NotEmpty(youth);
            Assert.All(youth, y => Assert.Equal(Rules.YouthYears, y.ContractYears));
        }

        [Fact]
        public void At_the_turn_each_contract_runs_down_and_an_ending_one_is_renewed_if_wanted_or_released()
        {
            (World w, _) = New();
            Rich(w);
            Club club = w.Clubs[0];
            List<Player> squad = w.Players.Where(p => p.ClubId == club.Id).ToList();
            Player good = Set(squad[5], 25, 15, 1), poor = Set(squad[6], 29, 5, 1), other = Set(squad[7], 27, 13, 3);
            good.Wage = 1;
            ContractTurn turn = Contracts.Turn(w, 2, Divisions(w));

            Assert.Equal((club.Id, Contracts.RenewYears(25), Finance.Wage(good, 1)), (good.ClubId, good.ContractYears, good.Wage));
            Assert.Contains(good, turn.Renewed);
            Assert.Equal((0, 2), (poor.ClubId, poor.FreeSince));
            Assert.DoesNotContain(poor.Id, club.Squad);
            Assert.Contains(poor, Contracts.FreeAgents(w));
            Assert.Contains(poor, turn.Released);
            Assert.Contains(w.LastMoves, m => m.PlayerId == poor.Id && m.From == club.Id && m.To == 0 && m.LastName == poor.LastName);
            Assert.Equal(2, other.ContractYears);
            Assert.All(w.Players.Where(p => p.ClubId != 0), p => Assert.InRange(p.ContractYears, 1, 5));
        }

        [Fact]
        public void A_club_wants_its_prospects_and_those_above_their_replacement_and_its_veterans_only_at_its_level()
        {
            (World w, _) = New();
            Club club = w.Clubs[0];
            Manager m = w.Managers.Single(x => x.Id == club.ManagerId);
            double development = (m.Competences[ManagerCompetences.Ids.IndexOf("development")] - 10.5) / 9.5;
            double replacement = WorldGenerator.DivisionLevel[0] - DevelopmentRules.Reference.YouthBelow + development;
            Assert.Equal(replacement, Contracts.ReplacementLevel(w, club, 1), 12);
            Assert.True(Contracts.ReplacementLevel(w, club, 3) < replacement);

            Player p = w.Players.First(x => x.ClubId == club.Id && x.Positions[0] != Position.Goalkeeper);
            Assert.True(Contracts.Wanted(w, club, Set(p, 26, (int)Math.Ceiling(replacement + Rules.KeepMargin + 0.01), 1), 1));
            Assert.False(Contracts.Wanted(w, club, Set(p, 26, (int)Math.Floor(replacement + Rules.KeepMargin - 0.01), 1), 1));
            Assert.True(Contracts.Wanted(w, club, Set(p, 26, (int)Math.Floor(replacement + Rules.KeepMargin - 0.01), 1), 3), "the same footballer, for a lower division");

            // A prospect: young, with room to his potential.
            Set(p, 19, 6, 1);
            p.Potential = 6 + Rules.ProspectRoom;
            Assert.True(Contracts.Wanted(w, club, p, 1));
            p.Potential = 6 + Rules.ProspectRoom - 1;
            Assert.False(Contracts.Wanted(w, club, p, 1));

            // A veteran: only at his division's level.
            Assert.False(Contracts.Wanted(w, club, Set(p, Rules.VeteranFrom, 12, 1), 1));
            Assert.True(Contracts.Wanted(w, club, Set(p, Rules.VeteranFrom, 13, 1), 1));
        }

        [Fact]
        public void The_wage_budget_holds_a_renewal_over_it_releases_him_and_one_for_less_is_kept()
        {
            (World w, _) = New();
            Rich(w);
            Club club = w.Clubs[1];
            club.LastSeason.Amounts[(int)LedgerLine.Broadcasting] = 1;
            Assert.True(Finance.WageBill(w, club) > Finance.WageBudget(w, club));
            List<Player> squad = w.Players.Where(p => p.ClubId == club.Id).ToList();
            Player raise = Set(squad[8], 25, 15, 1), cut = Set(squad[9], 25, 15, 1);
            raise.Wage = 1;
            cut.Wage = 999;
            Contracts.Turn(w, 2, Divisions(w));

            Assert.NotEqual(club.Id, raise.ClubId);
            Assert.Contains(w.LastMoves, m => m.PlayerId == raise.Id && m.From == club.Id && m.To == 0);
            Assert.Equal((club.Id, Finance.Wage(cut, 1)), (cut.ClubId, cut.Wage));
        }

        [Fact]
        public void Free_agents_are_signed_by_clubs_short_of_a_position_within_budget_and_retire_after_a_season_unsigned()
        {
            (World w, _) = New();
            Rich(w);

            // No contract ends at this turn: only these three are free.
            foreach (Player p in w.Players) p.ContractYears = Math.Max(p.ContractYears, 2);
            Club club = w.Clubs.First(c => c.Division == 2);
            List<Player> backs = w.Players.Where(p => p.ClubId == club.Id && p.Positions[0] == Position.CentreBack).Take(2).ToList();
            Player good = Set(backs[0], 26, 14, 0), poor = Set(backs[1], 26, 4, 0);
            Player old = Set(w.Players.First(p => p.ClubId == w.Clubs[30].Id && p.Positions[0] == Position.Striker), 27, 4, 0);
            foreach ((Player p, int since) in new[] { (good, 2), (poor, 2), (old, 1) })
            {
                w.Clubs.Single(c => c.Id == p.ClubId).Squad.Remove(p.Id);
                p.ClubId = 0;
                p.FreeSince = since;
            }

            ContractTurn turn = Contracts.Turn(w, 2, Divisions(w));
            Assert.Equal((club.Id, Finance.Wage(good, 2), Contracts.RenewYears(26), 0), (good.ClubId, good.Wage, good.ContractYears, good.FreeSince));
            Assert.Contains(good.Id, club.Squad);
            Assert.Contains(good, turn.Signed);
            Assert.Contains(w.LastMoves, m => m.PlayerId == good.Id && m.From == 0 && m.To == club.Id);
            Assert.Equal(0, poor.ClubId);

            // At the turn's development, the one unsigned since an earlier season retires; this season's stays free.
            Development.Rollover(w, 2);
            Assert.DoesNotContain(w.Players, p => p.Id == old.Id);
            Assert.Contains(w.LastRetired, r => r.Id == old.Id && r.ClubId == 0);
            Assert.Contains(w.Players, p => p.Id == poor.Id && p.ClubId == 0);
            Assert.All(w.Clubs, c => Assert.Equal(WorldGenerator.SquadSize, w.Players.Count(p => p.ClubId == c.Id)));
        }

        [Fact]
        public void A_promoted_clubs_renewals_are_held_to_its_new_divisions_budget()
        {
            (World w, _) = New();
            Club club = w.Clubs.First(c => c.Division == 2);
            List<Player> squad = w.Players.Where(p => p.ClubId == club.Id).ToList();
            foreach (Player p in squad) p.ContractYears = 3;
            Player raise = Set(squad[8], 25, 15, 1);
            raise.Wage = 1;

            // Last season's revenue puts the raise within the second division's share, not the first's (Codex on #204).
            long bill = Finance.WageBill(w, club) - raise.Wage + Finance.Wage(raise, 1);
            club.LastSeason.Amounts[(int)LedgerLine.Broadcasting] = (long)Math.Round(bill * 31 / ((FinanceRules.Reference.WageShare[0] + FinanceRules.Reference.WageShare[1]) / 2));
            club.LastSeason.Days = 217;
            Assert.True(bill <= Finance.WageBudget(w, club));
            Dictionary<int, int> next = Divisions(w);
            next[club.Id] = 1;
            Contracts.Turn(w, 2, next);
            Assert.NotEqual(club.Id, raise.ClubId);
            Assert.Contains(w.LastMoves, m => m.PlayerId == raise.Id && m.From == club.Id && m.To == 0);
        }

        [Fact]
        public void A_club_releases_its_unwanted_before_it_budgets_its_renewals()
        {
            (World w, _) = New();
            Club club = w.Clubs.First(c => c.Division == 2);
            List<Player> squad = w.Players.Where(p => p.ClubId == club.Id).ToList();
            foreach (Player p in squad) p.ContractYears = 3;
            Player good = Set(squad[8], 25, 15, 1), poor = Set(squad[9], 29, 4, 1);
            good.Wage = 1;
            int raise = Finance.Wage(good, 2);
            poor.Wage = raise + 50;

            // The budget holds the bill as it is: the raise fits once the unwanted's wage is gone, not before (Codex on #204).
            long bill = Finance.WageBill(w, club);
            club.LastSeason.Amounts[(int)LedgerLine.Broadcasting] = (long)Math.Round(bill * 31 / FinanceRules.Reference.WageShare[1]);
            club.LastSeason.Days = 217;
            Assert.InRange(Finance.WageBudget(w, club), bill - 1, bill + 1);
            Contracts.Turn(w, 2, Divisions(w));
            Assert.Equal((club.Id, raise), (good.ClubId, good.Wage));
            Assert.Equal(0, poor.ClubId);
        }

        [Fact]
        public void A_club_short_of_two_places_signs_for_the_second_when_the_first_has_nobody()
        {
            (World w, _) = New();
            Rich(w);
            foreach (Player p in w.Players) p.ContractYears = Math.Max(p.ContractYears, 2);
            Club club = w.Clubs.First(c => c.Division == 2);

            // Short of a keeper, whom no free agent is, and of a striker, whom one is (Codex on #204).
            Player keeper = w.Players.First(p => p.ClubId == club.Id && p.Positions[0] == Position.Goalkeeper);
            w.Players.Remove(keeper);
            club.Squad.Remove(keeper.Id);
            Player striker = Set(w.Players.First(p => p.ClubId == club.Id && p.Positions[0] == Position.Striker), 26, 14, 0);
            club.Squad.Remove(striker.Id);
            striker.ClubId = 0;
            striker.FreeSince = 2;
            // The template lists its keepers first, so the keeper is the place it lacks most.
            Assert.Equal(Position.Goalkeeper, WorldGenerator.SquadTemplate[0]);

            Contracts.Turn(w, 2, Divisions(w));
            Assert.Equal(club.Id, striker.ClubId);
        }

        [Fact]
        public void Every_footballer_is_at_one_club_a_free_agent_or_retired_and_every_squad_stays_whole()
        {
            (World w, Season s) = New();
            while (!SeasonEngine.Finished(s, Competition))
            {
                foreach (Fixture f in SeasonEngine.Next(s, Competition))
                {
                    (int home, int away) = f.Competition == CompetitionId.Cup ? (f.Home < f.Away ? (1, 0) : (0, 1)) : (f.Home % 3, f.Away % 2);
                    SeasonEngine.Record(s, Competition, f.Id, new MatchResult(1, 2, home, away, 180, 360, Array.Empty<ResultGoal>(), 0));
                }

                SeasonEngine.Advance(s, Competition);
            }

            HashSet<int> before = w.Players.Select(p => p.Id).ToHashSet();
            SeasonEngine.Rollover(w, s, 0x201, Competition);
            HashSet<int> after = w.Players.Select(p => p.Id).ToHashSet(), retired = w.LastRetired.Select(r => r.Id).ToHashSet();
            HashSet<int> youth = w.Players.Where(p => p.Joined == 2).Select(p => p.Id).ToHashSet();
            Assert.Equal(before.OrderBy(x => x), after.Except(youth).Concat(retired).OrderBy(x => x));
            Assert.Empty(after.Intersect(retired));

            HashSet<int> clubs = w.Clubs.Select(c => c.Id).ToHashSet();
            Assert.All(w.Players, p => Assert.True(p.ClubId == 0 || clubs.Contains(p.ClubId)));
            foreach (Club c in w.Clubs)
            {
                Assert.Equal(WorldGenerator.SquadSize, w.Players.Count(p => p.ClubId == c.Id));
                Assert.Equal(c.Squad.OrderBy(x => x), w.Players.Where(p => p.ClubId == c.Id).Select(p => p.Id).OrderBy(x => x));
            }

            Assert.All(Contracts.FreeAgents(w), p => Assert.Equal(2, p.FreeSince));
            Assert.Contains(w.LastMoves, m => m.To == 0);
        }

        [Fact]
        public void A_world_from_before_the_ledgers_days_marks_a_ledger_with_money_unknown_and_budgets_it_as_a_whole_season()
        {
            (World w, _) = New();
            Club c = w.Clubs[4];
            Finance.Pass(w, 30);
            c.LastSeason.Amounts[(int)LedgerLine.Broadcasting] = 3650;
            c.LastSeason.Days = 120;

            // A format-9 world, mid-season: its ledgers' days aren't in it (Codex on #204).
            byte[] plain = WorldCodec.Encode(w);
            var nine = new CanonicalWriter(plain.Length);
            nine.WriteBytes(plain[..4]);
            nine.WriteInt32(9);
            nine.WriteBytes(plain[8..^Formats.From10(w)]);
            World old = WorldCodec.Decode(nine.ToArray());
            Club o = old.Clubs[4];
            Assert.Equal((Ledger.UnknownDays, Ledger.UnknownDays), (o.Season.Days, o.LastSeason.Days));

            // Unknown, it stays so as days pass, and the budget takes a whole season's weeks.
            Finance.Pass(old, 7);
            Assert.Equal(Ledger.UnknownDays, o.Season.Days);
            int days = Finance.SeasonDays(Competition, SquadRules.Reference);
            Assert.Equal((long)Math.Round(FinanceRules.Reference.WageShare[o.Division - 1] * o.LastSeason.Revenue / (days / 7.0)), Finance.WageBudget(old, o));
            Assert.Equal(Ledger.UnknownDays, WorldCodec.Decode(WorldCodec.Encode(old)).Clubs[4].Season.Days);

            // A world with no money booked yet counts from 0.
            (World fresh, _) = New();
            plain = WorldCodec.Encode(fresh);
            nine = new CanonicalWriter(plain.Length);
            nine.WriteBytes(plain[..4]);
            nine.WriteInt32(9);
            nine.WriteBytes(plain[8..^Formats.From10(fresh)]);
            Assert.All(WorldCodec.Decode(nine.ToArray()).Clubs, x => Assert.Equal((0, 0), (x.Season.Days, x.LastSeason.Days)));
        }

        [Fact]
        public void The_worlds_bytes_keep_contracts_free_agents_and_the_turns_moves_and_a_format_9_world_reads_them_by_the_rules()
        {
            (World w, _) = New();
            Assert.Equal(13, WorldCodec.FormatVersion);
            byte[] plain = WorldCodec.Encode(w);

            // Format 9 is format 10 less its section: each footballer's contract and free season, and the turn's moves.
            var nine = new CanonicalWriter(plain.Length);
            nine.WriteBytes(plain[..4]);
            nine.WriteInt32(9);
            nine.WriteBytes(plain[8..^Formats.From10(w)]);
            World old = WorldCodec.Decode(nine.ToArray());
            Assert.Equal(w.Players.Select(p => (p.ContractYears, p.FreeSince)), old.Players.Select(p => (p.ContractYears, p.FreeSince)));
            Assert.Empty(old.LastMoves);
            Assert.Equal(plain, WorldCodec.Encode(old));

            Player free = w.Players[40];
            w.Clubs.Single(c => c.Id == free.ClubId).Squad.Remove(free.Id);
            w.LastMoves.Add(new ContractMove { PlayerId = free.Id, From = free.ClubId, To = 0, FirstName = free.FirstName, LastName = free.LastName });
            free.ClubId = 0;
            free.FreeSince = 3;
            w.Players[41].ContractYears = 4;
            World back = WorldCodec.Decode(WorldCodec.Encode(w));
            Assert.Equal(w.Players.Select(p => (p.Id, p.ClubId, p.ContractYears, p.FreeSince)), back.Players.Select(p => (p.Id, p.ClubId, p.ContractYears, p.FreeSince)));
            Assert.Equal(w.LastMoves.Select(m => (m.PlayerId, m.From, m.To, m.FirstName, m.LastName)), back.LastMoves.Select(m => (m.PlayerId, m.From, m.To, m.FirstName, m.LastName)));
            Assert.Equal(WorldCodec.Encode(w), WorldCodec.Encode(back));
        }
    }
}
