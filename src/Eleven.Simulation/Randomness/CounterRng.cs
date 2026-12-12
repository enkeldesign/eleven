namespace Eleven.Simulation.Randomness
{
    /// <summary>
    /// What a random draw is for. Each purpose is its own stream (INV-6). The numeric values are
    /// part of the random function's key and must not change.
    /// </summary>
    public enum RandomStream
    {
        /// <summary>A kick's execution error, within ± the kicker's <see cref="PlayerCapabilities.KickError"/>.</summary>
        KickDirection = 1,

        /// <summary>Reserved: the spike's random kick sidespin, no longer drawn since #37. Not reused.</summary>
        KickSpin = 2,

        /// <summary>A ball-control touch's direction error (#59), bounded by the toucher's ball control and the touch's difficulty.</summary>
        Touch = 3,

        /// <summary>A keeper's parry (#69): its direction error, within ± the config's parry error, scaled by his handling.</summary>
        Keeper = 4,

        /// <summary>A CPU outfielder's perception (#83): where he places the ball and each footballer he looks at, within his skill's error.</summary>
        Perception = 5,

        /// <summary>A won challenge's knock-away (#84): its direction error, smaller the better the challenger's tackling.</summary>
        Challenge = 6,

        /// <summary>Whether a shield holds off a challenge through the carrier (#97).</summary>
        Shield = 7,

        /// <summary>The referee's reading of a foul's severity (#108).</summary>
        Card = 8,

        /// <summary>Whether a foul injures, and how badly (#109).</summary>
        Injury = 9,

        /// <summary>A CPU manager's own spread (#127): one draw a side a match, at tick 0.</summary>
        Manager = 10,

        /// <summary>The quick-sim's result for a match nobody plays (#129): its scoreline, goal times and cards, at tick 0.</summary>
        QuickSim = 11,
        /// <summary>The career's fictional world (#157): every club, footballer and manager the generator draws.</summary>
        World = 12,

        /// <summary>The career's competitions (#162): a league schedule's places and a cup round's draw, per season and round.</summary>
        Competition = 13,

        /// <summary>The career's squads (#176): an injury's layoff, per fixture and footballer.</summary>
        Squad = 14,

        /// <summary>The career's development and ageing (#194): which attribute a point goes to, decline, retirement and youth.</summary>
        Development = 15,

        /// <summary>The career's training (#196): an injury in training, per footballer and day.</summary>
        Training = 16,

        /// <summary>A club's scouting error for one footballer (#207), independent of matches and visits.</summary>
        Scouting = 17,

        /// <summary>A club assistant's fixed profile, keyed by career seed and club (#219).</summary>
        Assistant = 18,
    }

    /// <summary>
    /// Counter-based randomness (INV-6): every draw is a pure function
    /// <c>f(seed, tick, stream, entity, draw)</c>, with no generator state carried between draws
    /// or ticks. A consumer that draws more or less can't shift any other consumer's values.
    ///
    /// Algorithm (documented in docs/simulation/determinism.md): the key parts are folded in one
    /// at a time through the SplitMix64 finaliser, and the top 53 bits of the result give a
    /// double in [0, 1).
    /// </summary>
    public static class CounterRng
    {
        public static ulong Hash(ulong seed, long tick, RandomStream stream, int entity, int draw)
        {
            unchecked
            {
                ulong h = Mix(seed ^ 0x9E3779B97F4A7C15UL);
                h = Mix(h ^ (ulong)tick);
                h = Mix(h ^ (((ulong)(uint)stream << 32) | (uint)entity));
                return Mix(h ^ (uint)draw);
            }
        }

        /// <summary>A uniform double in [0, 1).</summary>
        public static double Uniform(ulong seed, long tick, RandomStream stream, int entity, int draw) =>
            (Hash(seed, tick, stream, entity, draw) >> 11) * (1.0 / (1UL << 53));

        private static ulong Mix(ulong z)
        {
            unchecked
            {
                z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
                z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
                return z ^ (z >> 31);
            }
        }
    }

    /// <summary>
    /// Sequential draws from one stream for one entity within one tick. A local helper only: the
    /// draw counter starts at 0 every tick and is never stored, so it is not simulation state.
    /// </summary>
    public struct StreamDraws
    {
        private readonly ulong _seed;
        private readonly long _tick;
        private readonly RandomStream _stream;
        private readonly int _entity;
        private int _draw;

        public StreamDraws(ulong seed, long tick, RandomStream stream, int entity)
        {
            _seed = seed;
            _tick = tick;
            _stream = stream;
            _entity = entity;
            _draw = 0;
        }

        public double NextUniform() => CounterRng.Uniform(_seed, _tick, _stream, _entity, _draw++);
    }
}
