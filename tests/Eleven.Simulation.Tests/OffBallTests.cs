using System;
using System.Collections.Generic;
using Eleven.Simulation.AI;
using Eleven.Simulation.Harness;
using Xunit;

namespace Eleven.Simulation.Tests
{
    public class OffBallTests
    {
        private static readonly SimConfig Config = SpikeScenario.Config();

        private static SimState Scene(int size = 5)
        {
            var skill = CpuSkill.Pro;
            skill.PerceptionError = 0;
            var s = Squads.Match(Config, 17, size, bothCpu: true, homeCpu: skill);
            s.Ball.Position = new Vec3(0, 0, Config.BallRadius);
            for (int i = 0; i < s.Players.Length; i++)
                s.Players[i].Position = new Vec2(i <= size ? -35 : 35, i % (size + 1) * 2 - 10);
            return s;
        }

        private static CpuPlan Plan(SimState s, int id)
        {
            var seen = Perception.OfOutfielder(s, Array.FindIndex(s.Cpus, c => c.PlayerId == id), OffBall.Angles);
            return OutfieldBrain.Decide(seen, Config);
        }

        [Fact]
        public void A_runner_ahead_of_a_dribbler_opens_out_instead_of_chasing_the_touch()
        {
            var s = Scene();
            s.Players[0].Position = new Vec2(-.8, 0);
            s.Players[1].Position = new Vec2(3, -1);
            s.Ball.Velocity = new Vec3(6, 0, 0);
            var p = Plan(s, 2);
            Assert.Equal(CpuMode.Support, p.Mode);
            Assert.True(p.Move.Y < -.4);
            s.Players[0].Position = new Vec2(-15, 0);
            Assert.NotEqual(CpuMode.Support, Plan(s, 2).Mode);
        }

        [Fact]
        public void Cover_shades_the_passing_lane_on_either_side_of_the_first_presser()
        {
            var s = Scene();
            s.Players[0].Position = new Vec2(-2, 0);
            s.Players[1].Position = new Vec2(-6, 0);
            s.Players[6].Position = new Vec2(.5, 0);
            foreach (int side in new[] { -1, 1 })
            {
                s.Players[7].Position = new Vec2(-9, 6 * side);
                var cover = Plan(s, 2);
                Assert.Equal(CpuMode.Defend, cover.Mode);
                Assert.True(cover.Move.Y * side > .2);
                Assert.True(Plan(s, 1).Move.X > 0);
            }
        }

        [Fact]
        public void With_a_keeper_holding_the_ball_the_two_backs_split_by_slot()
        {
            var s = Scene();
            s.Players[1].Position = s.Players[2].Position = new Vec2(-25, 0);
            foreach (int keeper in new[] { 6, 12 })
            {
                s.Ball.HeldBy = keeper;
                Assert.True(Plan(s, 2).Move.Y * Plan(s, 3).Move.Y < 0);
            }
        }

        [Fact]
        public void Eleven_a_side_checks_the_visible_offside_line_before_breaking_forward()
        {
            var s = Scene(10);
            s.Players[0].Position = new Vec2(-.5, 0);
            s.Players[1].Position = new Vec2(3, -2);
            Assert.True(Plan(s, 2).Move.X > 0);
            // The last outfielder and keeper hold at x=3 and x=35.
            for (int i = 11; i < 21; i++) s.Players[i].Position = new Vec2(3, 10 + i);
            var held = Plan(s, 2);
            Assert.True(held.Move.X < 0 && held.Move.Y < 0);
        }

        [Fact]
        public void A_screened_runner_offers_a_cutback_and_a_low_block_still_holds()
        {
            var s = Scene(10);
            s.Players[0].Position = new Vec2(-.5, 0);
            s.Players[1].Position = new Vec2(2, 3);
            s.Players[11].Position = new Vec2(3, 5);
            Assert.True(Plan(s, 2).Move.X < 0);
            s.Players[0].Position = new Vec2(-2, 0);
            s.Players[11].Position = new Vec2(.5, 0);
            s.Tactics[0].Press = -10;
            Assert.Equal(CpuMode.Support, Plan(s, 1).Mode);
            Assert.Equal(CpuMode.Support, Plan(s, 2).Mode);
        }

        [Fact]
        public void Outlet_samples_require_a_free_lane_and_ignore_the_keeper_and_absent_players()
        {
            var s = Scene(10);
            var r = new SquadTrial();
            s.Players[0].Position = new Vec2(-.2, 0);
            s.Players[1].Position = new Vec2(10, 0);
            s.Players[2].Position = new Vec2(0, 3);
            s.Players[11].Position = new Vec2(5, 0);
            r.SampleSpace(s);
            Assert.Equal(1, r.Crowded);
            Assert.Equal(0, r.ClearOutlet);
            s.Players[11].SentOff = true;
            s.Players[2].SentOff = true;
            r.SampleSpace(s);
            s.Ball.HeldBy = 11;
            r.SampleSpace(s);
            Assert.Equal(2, r.CarrierSamples);
            Assert.Equal(1, r.Crowded);
            Assert.Equal(1, r.ClearOutlet);
        }

        [Fact]
        public void Recorded_plans_replay_without_reconsulting_the_brain()
        {
            var sim = new Simulator(Config, SceneForPlay());
            var replay = new Simulator(Config, SceneForPlay());
            var commands = new List<Command>();
            var events = new List<SimEvent>();
            for (int t = 0; t < 300; t++)
            {
                commands.Clear();
                events.Clear();
                KeeperControllers.Append(sim, commands);
                CpuControllers.Append(sim, commands, OffBall.Angles);
                RestartControllers.Append(sim, commands);
                sim.Step(commands, events);
                replay.Step(commands, events);
            }
            Assert.Equal(sim.StateHash(), replay.StateHash());

            static SimState SceneForPlay() => Squads.Match(Config, 17, 10, bothCpu: true);
        }
    }
}
