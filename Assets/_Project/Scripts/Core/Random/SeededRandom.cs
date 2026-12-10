namespace Match3.Core
{
    /// <summary>Deterministic PCG32 generator. Never use System.Random in game rules.</summary>
    public sealed class SeededRandom
    {
        private const ulong Multiplier = 6364136223846793005UL;
        private const ulong Increment = 1442695040888963407UL;
        private ulong state;

        public SeededRandom(uint seed)
        {
            state = 0;
            NextUInt();
            state += seed;
            NextUInt();
        }

        /// <summary>The whole generator state: restoring it replays the same numbers.</summary>
        internal ulong State
        {
            get => state;
            set => state = value;
        }

        public uint NextUInt()
        {
            var old = state;
            state = old * Multiplier + Increment;
            var xorShifted = (uint)(((old >> 18) ^ old) >> 27);
            var rot = (int)(old >> 59);
            return (xorShifted >> rot) | (xorShifted << ((-rot) & 31));
        }

        /// <summary>Uniform integer in [0, maxExclusive), without modulo bias.</summary>
        public int Next(int maxExclusive)
        {
            if (maxExclusive <= 0) throw new System.ArgumentOutOfRangeException(nameof(maxExclusive));
            var bound = (uint)maxExclusive;
            var threshold = (uint)(-bound) % bound;
            while (true)
            {
                var r = NextUInt();
                if (r >= threshold) return (int)(r % bound);
            }
        }
    }
}
