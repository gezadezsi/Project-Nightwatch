using System;

namespace Nightwatch.Core;

/// <summary>Seeded generator (SplitMix64). Its sequence does not depend on the .NET version, so replays stay valid.</summary>
public sealed class GameRandom
{
    private ulong _state;

    public GameRandom(ulong seed) => _state = seed;

    /// <summary>Where the sequence is; a generator made from it carries on from here.</summary>
    public ulong State => _state;

    public ulong NextUInt64()
    {
        ulong z = _state += 0x9E3779B97F4A7C15UL;
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
        return z ^ (z >> 31);
    }

    /// <summary>Returns a value from min to max, both included.</summary>
    public int Range(int min, int max)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThan(min, max);
        ulong span = (ulong)((long)max - min) + 1;
        ulong limit = ulong.MaxValue - ulong.MaxValue % span;
        ulong value;
        do value = NextUInt64();
        while (value >= limit);
        return (int)(min + (long)(value % span));
    }
}
