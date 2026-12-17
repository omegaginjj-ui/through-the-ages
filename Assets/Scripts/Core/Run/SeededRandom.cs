using System;
using System.Collections.Generic;

namespace TTA.Run
{
    /// <summary>Deterministic random numbers (SplitMix64). Same seed, same sequence, on every platform.</summary>
    public sealed class SeededRandom
    {
        ulong state;

        public SeededRandom(ulong seed) { state = seed; }

        public ulong State => state;
        public void Restore(ulong savedState) { state = savedState; }

        public ulong NextULong()
        {
            ulong z = (state += 0x9E3779B97F4A7C15UL);
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            return z ^ (z >> 31);
        }

        /// <summary>Integer in [min, maxExclusive).</summary>
        public int Range(int min, int maxExclusive)
        {
            if (maxExclusive <= min) throw new ArgumentException("maxExclusive must be greater than min");
            ulong span = (ulong)(maxExclusive - min);
            return min + (int)(NextULong() % span);
        }

        /// <summary>Double in [0, 1).</summary>
        public double NextDouble() => (NextULong() >> 11) * (1.0 / (1UL << 53));

        /// <summary>True with the given chance, 0..1.</summary>
        public bool Chance(double probability) => NextDouble() < probability;

        public void Shuffle<T>(IList<T> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = Range(0, i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }
    }

    /// <summary>
    /// One run seed split into named streams (map, rewards, shuffle, combat...).
    /// Using a reward roll never shifts the map, so seeds stay stable while we balance.
    /// </summary>
    public sealed class RunRandom
    {
        public const string Map = "map";
        public const string Rewards = "rewards";
        public const string Shuffle = "shuffle";
        public const string Combat = "combat";
        public const string Eras = "eras";

        readonly ulong seed;
        readonly Dictionary<string, SeededRandom> streams = new Dictionary<string, SeededRandom>();

        public RunRandom(ulong seed) { this.seed = seed; }

        public ulong Seed => seed;

        public SeededRandom Stream(string name)
        {
            if (!streams.TryGetValue(name, out var rng))
            {
                rng = new SeededRandom(seed ^ Fnv1a(name));
                streams[name] = rng;
            }
            return rng;
        }

        /// <summary>Stream states, for saving a run.</summary>
        public Dictionary<string, ulong> Snapshot()
        {
            var result = new Dictionary<string, ulong>();
            foreach (var pair in streams) result[pair.Key] = pair.Value.State;
            return result;
        }

        public void Restore(Dictionary<string, ulong> snapshot)
        {
            foreach (var pair in snapshot) Stream(pair.Key).Restore(pair.Value);
        }

        static ulong Fnv1a(string text)
        {
            ulong hash = 14695981039346656037UL;
            foreach (char c in text) { hash ^= c; hash *= 1099511628211UL; }
            return hash;
        }
    }
}
