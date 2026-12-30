using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Godot;
using Nightwatch.Core;

namespace Nightwatch.Game;

/// <summary>Sound effects, the player's own where there is one and else res://assets/sounds, and the volume controls.</summary>
public static class Sound
{
    public const string Effects = "Effects";
    public const string MusicBus = "Music";

    private const int Voices = 12;
    private static readonly Dictionary<string, AudioStream> Loaded = [];
    private static Node? _host;

    /// <summary>Every effect the game plays; a file of the same name in <see cref="Folder"/> replaces it.</summary>
    public static readonly string[] Names =
    [
        "rifle", "pistol", "cannon", "rocket", "laser", "plasma", "blast", "hit", "die", "reload", "throw",
        "step", "hover", "engine", "door", "kneel", "mind", "click", "focus", "back", "tick", "denied",
        "end_turn", "alert", "won", "lost",
    ];

    private static readonly string[] Kinds = [".wav", ".ogg", ".mp3"];

    /// <summary>Kept with the saves, like the music.</summary>
    public static string Folder => ProjectSettings.GlobalizePath("user://sounds");

    /// <summary>How many effects have a file of the player's own.</summary>
    public static int Custom => Names.Count(n => Own(n) is not null);

    /// <summary>Forgets what was loaded, so changed files are read again.</summary>
    public static void Rescan() => Loaded.Clear();

    /// <summary>Makes the folder and leaves in it a list of the names to use.</summary>
    public static void WriteList(Localizer text)
    {
        try
        {
            Directory.CreateDirectory(Folder);
            File.WriteAllLines(Path.Combine(Folder, "sounds.txt"),
                new[] { text.Text("sounds.how"), "" }.Concat(Names.Select(n => $"{n,-10} {text.Text("sounds." + n)}")));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            GD.PushWarning($"The sound folder could not be written: {e.Message}");
        }
    }

    private static string? Own(string name) =>
        Kinds.Select(kind => Path.Combine(Folder, name + kind)).FirstOrDefault(File.Exists);

    // Many downloaded WAV files, 24-bit ones above all, use the "extensible" header, which the engine refuses.
    // The real format is named further into the same header, so it only needs copying to the front.
    private static byte[] Plain(byte[] wav)
    {
        for (var at = 12; at + 8 <= wav.Length;)
        {
            var size = BitConverter.ToInt32(wav, at + 4);
            if (size < 0) break;
            if (wav.AsSpan(at, 4).SequenceEqual("fmt "u8))
            {
                if (size >= 26 && at + 34 <= wav.Length && BitConverter.ToUInt16(wav, at + 8) == 0xFFFE)
                    (wav[at + 8], wav[at + 9]) = (wav[at + 32], wav[at + 33]);
                break;
            }

            // Chunks are padded to an even length.
            at += 8 + size + (size & 1);
        }

        return wav;
    }

    // A file that cannot be read leaves the built-in sound in place.
    private static AudioStream Load(string name)
    {
        AudioStream? own = Own(name) switch
        {
            null => null,
            var file when file.EndsWith(".wav") => AudioStreamWav.LoadFromBuffer(Plain(File.ReadAllBytes(file))),
            var file when file.EndsWith(".ogg") => AudioStreamOggVorbis.LoadFromFile(file),
            var file => AudioStreamMP3.LoadFromFile(file),
        };
        return own is not null && own.GetLength() > 0 ? own : GD.Load<AudioStream>($"res://assets/sounds/{name}.wav");
    }

    /// <summary>Makes a place for the players that outlives scene changes, and gives every button its sounds.</summary>
    public static void Prepare(SceneTree tree)
    {
        if (_host is not null) return;
        foreach (var bus in new[] { Effects, MusicBus })
        {
            AudioServer.AddBus();
            AudioServer.SetBusName(AudioServer.BusCount - 1, bus);
        }

        ApplyVolumes();
        _host = new Node { Name = "Sounds" };
        tree.Root.CallDeferred(Node.MethodName.AddChild, _host);
        tree.NodeAdded += node =>
        {
            // A node that is moved in the tree is reported again.
            if (node is not BaseButton button || button.HasMeta("sounds")) return;
            button.SetMeta("sounds", true);
            button.Pressed += () => Play("click");
            button.MouseEntered += () =>
            {
                if (!button.Disabled) Play("focus");
            };
        };
        Music.Prepare(_host);
    }

    /// <summary>Puts the settings on the audio buses.</summary>
    public static void ApplyVolumes()
    {
        AudioServer.SetBusMute(0, !Settings.Sound);
        Level(Effects, Settings.EffectsVolume);
        Level(MusicBus, Settings.MusicVolume);
    }

    private static void Level(string bus, int percent)
    {
        var index = AudioServer.GetBusIndex(bus);
        if (index < 0) return;
        AudioServer.SetBusMute(index, percent <= 0);
        AudioServer.SetBusVolumeDb(index, Mathf.LinearToDb(Mathf.Max(percent, 1) / 100f));
    }

    public static void Play(string name)
    {
        if (!Settings.Sound || _host is null || !_host.IsInsideTree() || _host.GetChildCount() > Voices) return;
        if (!Loaded.TryGetValue(name, out var stream)) Loaded[name] = stream = Load(name);
        var player = new AudioStreamPlayer { Stream = stream, Bus = Effects };
        // Repeated footsteps and shots should not sound stamped out.
        if (name is "step" or "rifle" or "pistol" or "cannon" or "hit") player.PitchScale = (float)GD.RandRange(0.92, 1.08);
        _host.AddChild(player);
        player.Finished += player.QueueFree;
        player.Play();
    }

    /// <summary>The sound a weapon makes when fired.</summary>
    public static string Shot(string? weapon) => weapon switch
    {
        null => "rifle",
        _ when weapon.Contains("launcher") || weapon.Contains("rocket") => "rocket",
        _ when weapon.Contains("laser") => "laser",
        _ when weapon.Contains("plasma") || weapon.Contains("sunfire") => "plasma",
        _ when weapon.Contains("pistol") => "pistol",
        _ when weapon.Contains("cannon") => "cannon",
        _ => "rifle",
    };
}
