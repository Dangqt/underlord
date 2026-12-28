using System;

namespace Underlord.Core
{
    /// <summary>
    /// Deterministic 64-bit PRNG (SplitMix64) seeded from (key, tick, salt). Engine-free and
    /// platform-independent: only integer arithmetic, never a runtime random source.
    /// Same (key, tick, salt) always yields the same stream.
    /// </summary>
    public struct DeterministicRng
    {
        private const ulong Gamma = 0x9E3779B97F4A7C15UL;
        private ulong _state;

        private DeterministicRng(ulong state)
        {
            _state = state;
        }

        /// <summary>Creates a generator seeded from a string key (e.g. cityId), a tick and a domain salt.</summary>
        public static DeterministicRng Create(string key, long tick, int salt)
        {
            unchecked
            {
                ulong h = 14695981039346656037UL; // FNV-1a 64 offset basis
                if (key != null)
                {
                    for (int i = 0; i < key.Length; i++)
                    {
                        h ^= key[i];
                        h *= 1099511628211UL;
                    }
                }

                h = Mix(h ^ (ulong)tick);
                h = Mix(h ^ (ulong)(uint)salt);
                if (h == 0UL) h = Gamma;
                return new DeterministicRng(h);
            }
        }

        /// <summary>Convenience overload seeding from a numeric key (e.g. a city index).</summary>
        public static DeterministicRng Create(long key, long tick, int salt)
        {
            return Create(key.ToString(System.Globalization.CultureInfo.InvariantCulture), tick, salt);
        }

        private static ulong Mix(ulong z)
        {
            unchecked
            {
                z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
                z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
                return z ^ (z >> 31);
            }
        }

        /// <summary>Next raw 32-bit unsigned value.</summary>
        public uint NextUInt()
        {
            unchecked
            {
                _state += Gamma;
                return (uint)(Mix(_state) >> 32);
            }
        }

        /// <summary>Uniform integer in [0, maxExclusive). Returns 0 when maxExclusive &lt;= 1.</summary>
        public int NextInt(int maxExclusive)
        {
            if (maxExclusive <= 1) return 0;
            unchecked
            {
                // Multiply-high (Lemire-style); deterministic across platforms.
                return (int)(((ulong)NextUInt() * (ulong)maxExclusive) >> 32);
            }
        }

        /// <summary>Uniform integer in [minInclusive, maxInclusive]. Safe when max &lt;= min (returns min).</summary>
        public int NextRange(int minInclusive, int maxInclusive)
        {
            if (maxInclusive <= minInclusive) return minInclusive;
            unchecked
            {
                ulong range = (ulong)((long)maxInclusive - minInclusive + 1L);
                return (int)(minInclusive + (long)(((ulong)NextUInt() * range) >> 32));
            }
        }
    }
}
