// SPDX-License-Identifier: CC0-1.0
using System;
using System.Buffers.Binary;
using System.Security.Cryptography;

namespace GP.Domain
{
    /// <summary>An immutable position in the authority's private random stream.</summary>
    public sealed class DeterministicRandom
    {
        public const string AlgorithmVersion = "hmac256-counter-v1";
        private const int SeedLength = 32;
        private const long WordRange = 1L << 32;
        private readonly byte[] seed;

        public DeterministicRandom(byte[] seed, ulong counter = 0)
        {
            if (seed == null)
                throw new ArgumentNullException(nameof(seed));
            if (seed.Length != SeedLength)
                throw new ArgumentException("The seed must be exactly 32 bytes.", nameof(seed));

            this.seed = (byte[])seed.Clone();
            Counter = counter;
        }

        private DeterministicRandom(DeterministicRandom previous, ulong counter)
        {
            seed = previous.seed;
            Counter = counter;
        }

        /// <summary>The next counter to sample. MaxValue marks exhaustion.</summary>
        public ulong Counter { get; }

        /// <summary>Returns a copy for private state restoration.</summary>
        public byte[] GetSeedCopy() => (byte[])seed.Clone();

        public Draw DrawRaw()
        {
            ulong counter = Counter;
            uint word = ReadWord(ref counter);
            return new Draw(word, new DeterministicRandom(this, counter));
        }

        /// <summary>Draws a zero-based value below bound. Each rejected word advances the successor counter.</summary>
        public Draw DrawBounded(long bound) => DrawWithin(bound, 0);

        public Draw DrawD6() => DrawWithin(6, 1);

        private Draw DrawWithin(long bound, uint offset)
        {
            if (bound < 1 || bound > WordRange)
                throw new ArgumentOutOfRangeException(nameof(bound), "The bound must be in [1, 2^32].");

            long limit = (WordRange / bound) * bound;
            ulong counter = Counter;
            uint word;
            do
            {
                word = ReadWord(ref counter);
            }
            while (word >= limit);

            return new Draw((uint)(word % bound) + offset, new DeterministicRandom(this, counter));
        }

        private uint ReadWord(ref ulong counter)
        {
            if (counter == ulong.MaxValue)
                throw new InvalidOperationException("The random counter is exhausted.");

            var message = new byte[sizeof(ulong)];
            BinaryPrimitives.WriteUInt64BigEndian(message, counter);
            using var hmac = new HMACSHA256(seed);
            uint word = BinaryPrimitives.ReadUInt32BigEndian(hmac.ComputeHash(message));
            counter++;
            return word;
        }

        public sealed class Draw
        {
            internal Draw(uint value, DeterministicRandom next)
            {
                Value = value;
                Next = next;
            }

            public uint Value { get; }
            public DeterministicRandom Next { get; }
        }
    }
}
