using System.Collections.Generic;
using Godot;

namespace Nightwatch.Game;

/// <summary>Sound effects from res://assets/sounds (made by tools/audio/sounds.py), and the volume controls.</summary>
public static class Sound
{
    public const string Effects = "Effects";
    public const string MusicBus = "Music";

    private const int Voices = 12;
    private static readonly Dictionary<string, AudioStream> Loaded = [];
    private static Node? _host;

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
        if (!Loaded.TryGetValue(name, out var stream)) Loaded[name] = stream = GD.Load<AudioStream>($"res://assets/sounds/{name}.wav");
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
