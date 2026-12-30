// SPDX-License-Identifier: CC0-1.0
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using GP.Domain;

internal static class Program
{
    private static int assertions;

    private static int Main()
    {
        using var fixture = JsonDocument.Parse(File.ReadAllText(
            Path.Combine(AppContext.BaseDirectory, "random-v1.json")));
        (string Name, Action<JsonElement> Run)[] cases =
        {
            (nameof(RawWords), RawWords),
            (nameof(CounterEncoding), CounterEncoding),
            (nameof(Dice), Dice),
            (nameof(Bounded), Bounded),
            (nameof(InvalidInputs), InvalidInputs),
            (nameof(CounterExhaustion), CounterExhaustion),
            (nameof(SeedIsolation), SeedIsolation),
            (nameof(RepeatAndRestore), RepeatAndRestore)
        };

        int passed = 0;
        foreach (var test in cases)
        {
            try
            {
                test.Run(fixture.RootElement);
                passed++;
                Console.WriteLine($"PASS {test.Name}");
            }
            catch (Exception exception)
            {
                Console.Error.WriteLine($"FAIL {test.Name}: {exception.GetType().Name}: {exception.Message}");
            }
        }

        Console.WriteLine($"{passed}/{cases.Length} cases passed; {assertions} assertions executed.");
        return passed == cases.Length ? 0 : 1;
    }

    private static void RawWords(JsonElement fixture)
    {
        Equal(fixture.GetProperty("algorithm").GetString(), DeterministicRandom.AlgorithmVersion);
        var state = new DeterministicRandom(ReadSeed(fixture));
        foreach (var sample in fixture.GetProperty("raw").EnumerateArray().Take(4))
        {
            ulong counter = sample.GetProperty("counter").GetUInt64();
            Equal(counter, state.Counter);
            var draw = state.DrawRaw();
            Equal(sample.GetProperty("word").GetUInt32(), draw.Value);
            Equal(counter, state.Counter);
            Equal(counter + 1, draw.Next.Counter);
            state = draw.Next;
        }
    }

    private static void CounterEncoding(JsonElement fixture)
    {
        foreach (var sample in fixture.GetProperty("raw").EnumerateArray().Skip(4))
        {
            ulong counter = sample.GetProperty("counter").GetUInt64();
            var draw = new DeterministicRandom(ReadSeed(fixture), counter).DrawRaw();
            Equal(sample.GetProperty("word").GetUInt32(), draw.Value);
            Equal(counter + 1, draw.Next.Counter);
        }
    }

    private static void Dice(JsonElement fixture)
    {
        var state = new DeterministicRandom(ReadSeed(fixture));
        foreach (var sample in fixture.GetProperty("dice").EnumerateArray())
        {
            var draw = state.DrawD6();
            Equal(sample.GetProperty("value").GetUInt32(), draw.Value);
            Equal(sample.GetProperty("nextCounter").GetUInt64(), draw.Next.Counter);
            state = draw.Next;
        }
    }

    private static void Bounded(JsonElement fixture)
    {
        foreach (var sample in fixture.GetProperty("bounded").EnumerateArray())
        {
            ulong counter = sample.GetProperty("counter").GetUInt64();
            long bound = sample.GetProperty("bound").GetInt64();
            var state = new DeterministicRandom(ReadSeed(fixture), counter);
            var draw = state.DrawBounded(bound);
            Equal(sample.GetProperty("value").GetUInt32(), draw.Value);
            Equal(sample.GetProperty("nextCounter").GetUInt64(), draw.Next.Counter);
            Equal(counter, state.Counter);
        }
    }

    private static void InvalidInputs(JsonElement fixture)
    {
        Throws<ArgumentNullException>(() => new DeterministicRandom(null!));
        foreach (int length in new[] { 0, 31, 33 })
            Throws<ArgumentException>(() => new DeterministicRandom(new byte[length]));

        var state = new DeterministicRandom(ReadSeed(fixture));
        foreach (long bound in new[] { long.MinValue, -1L, 0L, (1L << 32) + 1, long.MaxValue })
        {
            Throws<ArgumentOutOfRangeException>(() => state.DrawBounded(bound));
            Equal(0UL, state.Counter);
        }
        Equal(fixture.GetProperty("raw")[0].GetProperty("word").GetUInt32(), state.DrawRaw().Value);
    }

    private static void CounterExhaustion(JsonElement fixture)
    {
        var last = new DeterministicRandom(ReadSeed(fixture), ulong.MaxValue - 1);
        var finalDraw = last.DrawRaw();
        Equal(ulong.MaxValue, finalDraw.Next.Counter);
        Throws<InvalidOperationException>(() => finalDraw.Next.DrawRaw());
        Throws<InvalidOperationException>(() => finalDraw.Next.DrawD6());
        Throws<ArgumentOutOfRangeException>(() => finalDraw.Next.DrawBounded(0));
        Equal(ulong.MaxValue, finalDraw.Next.Counter);
        Equal(ulong.MaxValue - 1, last.Counter);
        Equal(finalDraw.Value, last.DrawRaw().Value);

        var overflow = fixture.GetProperty("rejectionAtExhaustion");
        var sample = overflow.GetProperty("sample");
        var state = new DeterministicRandom(ReadSeed(overflow), sample.GetProperty("counter").GetUInt64());
        Equal(sample.GetProperty("word").GetUInt32(), state.DrawRaw().Value);
        Throws<InvalidOperationException>(() => state.DrawBounded(overflow.GetProperty("bound").GetInt64()));
        Equal(ulong.MaxValue - 1, state.Counter);
        Equal(sample.GetProperty("word").GetUInt32(), state.DrawRaw().Value);
    }

    private static void SeedIsolation(JsonElement fixture)
    {
        var seed = ReadSeed(fixture);
        var state = new DeterministicRandom(seed);
        seed[0] = 50;

        var exported = state.GetSeedCopy();
        Equal((byte)0, exported[0]);
        exported[1] = 60;
        var first = state.DrawRaw();
        Equal(fixture.GetProperty("raw")[0].GetProperty("word").GetUInt32(), first.Value);
        Equal(fixture.GetProperty("raw")[1].GetProperty("word").GetUInt32(), first.Next.DrawRaw().Value);
        Equal((byte)1, first.Next.GetSeedCopy()[1]);
    }

    private static void RepeatAndRestore(JsonElement fixture)
    {
        var original = new DeterministicRandom(ReadSeed(fixture));
        var first = original.DrawD6();
        var repeated = original.DrawD6();
        Equal(first.Value, repeated.Value);
        Equal(first.Next.Counter, repeated.Next.Counter);
        Equal(0UL, original.Counter);

        var continuous = first.Next.DrawD6().Next;
        var restored = new DeterministicRandom(continuous.GetSeedCopy(), continuous.Counter);
        foreach (var sample in fixture.GetProperty("dice").EnumerateArray().Skip(2))
        {
            var next = continuous.DrawD6();
            var resumed = restored.DrawD6();
            Equal(sample.GetProperty("value").GetUInt32(), resumed.Value);
            Equal(next.Value, resumed.Value);
            Equal(sample.GetProperty("nextCounter").GetUInt64(), resumed.Next.Counter);
            Equal(next.Next.Counter, resumed.Next.Counter);
            continuous = next.Next;
            restored = resumed.Next;
        }
    }

    private static byte[] ReadSeed(JsonElement fixture) =>
        Convert.FromHexString(fixture.GetProperty("seed").GetString()!);

    private static void Equal<T>(T expected, T actual)
    {
        assertions++;
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
            throw new InvalidOperationException($"Expected '{expected}'; actual '{actual}'.");
    }

    private static void Throws<TException>(Action action) where TException : Exception
    {
        assertions++;
        try
        {
            action();
        }
        catch (TException)
        {
            return;
        }
        throw new InvalidOperationException($"Expected {typeof(TException).Name}.");
    }
}
