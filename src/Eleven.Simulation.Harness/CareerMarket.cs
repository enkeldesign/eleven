using System.Collections.Generic;
using Eleven.Career;

namespace Eleven.Simulation.Harness
{
    public sealed class MarketRow
    {
        public int PlayerId, Age, Years, Wage;
        public long Value, Asking;
        public double Level;
        public string Name = "", Club = "";
    }

    public static class CareerMarket
    {
        public static List<MarketRow> Rows(CareerSession session, Position position, bool withinBudget) =>
            new List<MarketRow>();
    }
}
