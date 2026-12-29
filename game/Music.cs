using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Godot;
using Nightwatch.Core;

namespace Nightwatch.Game;

/// <summary>Plays the player's own MP3 files from the music folder. It carries on across screens.</summary>
public static class Music
{
    private static AudioStreamPlayer? _player;
    private static List<string> _tracks = [];

    public static IReadOnlyList<string> Tracks => _tracks;

    /// <summary>The file name of the track playing, or null.</summary>
    public static string? Current { get; private set; }

    /// <summary>Raised when another track starts, so a screen can show it.</summary>
    public static event Action? Changed;

    /// <summary>Kept with the saves, so a new build finds the same music.</summary>
    public static string Folder => ProjectSettings.GlobalizePath("user://music");

    public static void Prepare(Node host)
    {
        _player = new AudioStreamPlayer { Bus = Sound.MusicBus };
        _player.Finished += () => Start(Playlist.After(_tracks, Current, Settings.MusicMode));
        // The host is only added at the end of the frame, and nothing plays before that.
        _player.Ready += () => Start(Playlist.Choose(_tracks, Settings.MusicTrack));
        host.AddChild(_player);
        Read();
    }

    /// <summary>Looks in the folder again. What is playing carries on if its file is still there.</summary>
    public static void Rescan()
    {
        Read();
        if (Current is null || !_tracks.Contains(Current)) Start(Playlist.Choose(_tracks, Settings.MusicTrack));
        else Changed?.Invoke();
    }

    public static void Select(string track)
    {
        Start(track);
        // A file that cannot be read is not remembered.
        if (Current is not null) Settings.MusicTrack = Current;
    }

    public static void Step(int by)
    {
        if (Playlist.Step(_tracks, Current, by) is { } track) Select(track);
    }

    private static void Read()
    {
        try
        {
            Directory.CreateDirectory(Folder);
            _tracks = Directory.EnumerateFiles(Folder)
                .Where(f => f.EndsWith(".mp3", StringComparison.OrdinalIgnoreCase))
                .Select(f => Path.GetFileName(f)!)
                .OrderBy(f => f, StringComparer.CurrentCultureIgnoreCase)
                .ToList();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            GD.PushWarning($"The music folder could not be read: {e.Message}");
            _tracks = [];
        }
    }

    /// <summary>Plays a track; one that cannot be read is passed over for the next.</summary>
    private static void Start(string? track)
    {
        if (_player is null) return;
        _player.Stop();
        Current = null;
        for (int tried = 0; track is not null && tried < _tracks.Count; tried++, track = Playlist.Step(_tracks, track, 1))
        {
            if (Open(track) is not { } stream) continue;
            _player.Stream = stream;
            _player.Play();
            Current = track;
            break;
        }

        Changed?.Invoke();
    }

    private static AudioStreamMP3? Open(string track)
    {
        try
        {
            var stream = new AudioStreamMP3 { Data = File.ReadAllBytes(Path.Combine(Folder, track)) };
            return stream.GetLength() > 0 ? stream : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            GD.PushWarning($"Could not read {track}: {e.Message}");
            return null;
        }
    }
}
