using System.Collections.Generic;
using System.Linq;
using Eleven.Simulation.Harness;
using Xunit;

namespace Eleven.Simulation.Tests
{
    public sealed class TouchlineTests
    {
        [Fact]
        public void A_manager_directs_the_watched_team_without_playing_a_footballer()
        {
            var cfg = SpikeScenario.Config().With("halfLength", 60);
            var world = QuickMatch.World;
            var sim = new Simulator(cfg, CareerSquads.Match(cfg, world, world.Clubs[0].Id, world.Clubs[1].Id, 10, 222));
            var recording = CommandRecording.StartFrom(sim);
            var s = sim.PeekState();
            int keeper = s.Players.Single(p => p.Id == Squads.HomeKeeper(10)).OwnerControllerId;
            var commands = new List<Command>();
            KeeperControllers.Append(sim, commands);
            CpuControllers.Append(sim, commands);
            RestartControllers.Append(sim, commands);
            ManagerControllers.Append(sim, commands);
            var original = commands.ToArray();
            Command request = new Command(OneVOne.HomeController, s.Tick, new Vec2(1, 0), quickPass: true);
            Touchline.Direct(s, commands, request);
            Assert.Equal(original, commands);
            Touchline.Direct(s, commands, request.WithTactic(2));
            Assert.Equal(2, commands.Single(c => c.ControllerId == keeper).TacticTo);
            Assert.Equal(original.Where(c => c.ControllerId != keeper), commands.Where(c => c.ControllerId != keeper));
            var events = new List<SimEvent>();
            recording.Record(commands);
            sim.Step(commands, events);
            Assert.DoesNotContain(events, e => e.Kind == SimEventKind.CommandRejected && e.Rejection == CommandRejection.Duplicate);
            var team = sim.PeekState().Teams.Single(t => t.Id == OneVOne.HomeTeam);
            Assert.True(team.Tactic == 1 || team.TacticPending == 2);
            Assert.Equal(sim.StateHash(), recording.Replay(cfg).StateHash());
        }

        [Fact]
        public void A_direct_request_overrides_only_the_requested_duty()
        {
            var cfg = SpikeScenario.Config();
            var world = QuickMatch.World;
            var state = CareerSquads.Match(cfg, world, world.Clubs[0].Id, world.Clubs[1].Id, 10, 223);
            int keeper = state.Players.Single(p => p.Id == Squads.HomeKeeper(10)).OwnerControllerId;
            var keeperCommand = new Command(keeper, state.Tick, new Vec2(0, 1), tacticTo: 2, subOff: 7, subOn: 25);
            var commands = new List<Command> { keeperCommand };
            var request = new Command(1, state.Tick, new Vec2(1, 0), quickPass: true);
            Touchline.Direct(state, commands, request.WithTactic(3));
            Assert.Equal(keeperCommand.WithTactic(3), Assert.Single(commands));
            Touchline.Direct(state, commands, request.WithSubstitution(8, 24));
            Assert.Equal(keeperCommand.WithTactic(3).WithSubstitution(8, 24), Assert.Single(commands));
        }
    }
}
