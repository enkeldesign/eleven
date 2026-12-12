using System;
using System.Linq;
using System.Text;
using Eleven.Career;
using Eleven.Simulation.Maths;

namespace Eleven.Simulation.Harness
{
    /// <summary>Measures the actual recruitment decisions and the spread of independent reports on the generated world.</summary>
    public static class CareerScouting
    {
        public static string Report(ulong seed, int seasons)
        {
            World sample = CareerSession.NewWorld(seed);
            Club observer = sample.Clubs[0];
            Manager manager = sample.Managers.Single(m => m.Id == observer.ManagerId);
            int skill = ManagerCompetences.Ids.IndexOf("scouting");
            var rules = new ScoutingRules();
            var text = new StringBuilder();
            text.AppendLine("Scouting error in levels across all contracted players outside the first club:");
            text.AppendLine("| Competence | Knowledge | Mean error | RMS error |");
            text.AppendLine("| --- | --- | --- | --- |");
            foreach (int competence in new[] { 1, 10, 20 })
            {
                manager.Competences[skill] = competence;
                foreach (double knowledge in new[] { 0d, 0.5, 1d })
                {
                    double[] errors = sample.Players.Where(p => p.ClubId != observer.Id && p.ContractYears > 0)
                        .Select(p => Scouting.Seen(sample, observer, p, knowledge, rules).Level - Development.Level(p)).ToArray();
                    double rms = SimMath.Sqrt(errors.Average(error => error * error));
                    text.AppendLine(FormattableString.Invariant($"| {competence} | {knowledge:F1} | {errors.Average():F3} | {rms:F3} |"));
                }
            }

            int purchases = 0;
            double estimates = 0, actual = 0;
            var market = CareerTransfers.Measure(seed, seasons, (estimate, level) =>
            {
                purchases++;
                estimates += estimate;
                actual += level;
            });
            text.AppendLine();
            if (purchases > 0)
                text.AppendLine(FormattableString.Invariant($"AI purchases: {purchases}. Mean estimated level {estimates / purchases:F3}, actual {actual / purchases:F3}, signed error {(estimates - actual) / purchases:F3}."));
            else text.AppendLine("No AI purchases in the measured windows.");
            text.AppendLine();
            text.Append(CareerTransfers.Report(seed, seasons, market));
            return text.ToString().Replace("\r\n", "\n");
        }
    }
}
