using System.Collections.Generic;

namespace Eleven.Simulation.Harness
{
    /// <summary>Manager-only requests in a watched match. Both sides' footballers remain CPU-owned.</summary>
    public static class Touchline
    {
        public static void Direct(SimState state, List<Command> commands, Command request)
        {
            if (request.TacticTo == 0 && request.SubOff == 0) return;

            // Match ManagerControllers.Append's carrier, including its fallback if there is no keeper.
            int controller = 0;
            foreach (PlayerState p in state.Players)
            {
                if (p.TeamId != OneVOne.HomeTeam || p.Off || p.OwnerControllerId == 0) continue;
                bool keeper = System.Array.Exists(state.Keepers, k => k.PlayerId == p.Id);
                if (controller == 0 || keeper) controller = p.OwnerControllerId;
                if (keeper) break;
            }
            if (controller == 0) return;

            int at = commands.FindIndex(c => c.ControllerId == controller);
            Command c = at >= 0 ? commands[at] : new Command(controller, state.Tick, Vec2.Zero);
            if (request.SubOff != 0) c = c.WithSubstitution(request.SubOff, request.SubOn);
            if (request.TacticTo != 0) c = c.WithTactic(request.TacticTo);
            if (at >= 0) commands[at] = c;
            else commands.Add(c);
        }
    }
}
