using System;
using System.Collections.Generic;

namespace Nightwatch.Core;

public enum MusicMode { RepeatOne, InOrder }

/// <summary>Which music track comes next. Tracks are known by name, so a choice survives new files.</summary>
public static class Playlist
{
    /// <summary>The chosen track if it is still there, otherwise the first; null when there is none.</summary>
    public static string? Choose(IReadOnlyList<string> tracks, string? chosen) =>
        tracks.Count == 0 ? null : IndexOf(tracks, chosen) >= 0 ? chosen : tracks[0];

    /// <summary>The track one or more places on or back, going round at either end.</summary>
    public static string? Step(IReadOnlyList<string> tracks, string? current, int by)
    {
        if (tracks.Count == 0) return null;
        var at = IndexOf(tracks, current);
        return at < 0 ? tracks[0] : tracks[((at + by) % tracks.Count + tracks.Count) % tracks.Count];
    }

    /// <summary>What to play when a track ends.</summary>
    public static string? After(IReadOnlyList<string> tracks, string? current, MusicMode mode) =>
        mode == MusicMode.RepeatOne ? Choose(tracks, current) : Step(tracks, current, 1);

    private static int IndexOf(IReadOnlyList<string> tracks, string? name)
    {
        for (int i = 0; i < tracks.Count; i++)
            if (string.Equals(tracks[i], name, StringComparison.Ordinal)) return i;
        return -1;
    }
}
