using System;
using System.Collections.Generic;
using Godot;

namespace Nightwatch.Game;

/// <summary>Every sound is made here from tones and noise, so the game ships no audio files.</summary>
public static class Sound
{
    private const int Rate = 22050;
    private static readonly Dictionary<string, AudioStreamWav> Made = [];
    private static Node? _host;

    /// <summary>Makes a place for the players that outlives scene changes, and gives every button a click.</summary>
    public static void Prepare(SceneTree tree)
    {
        if (_host is not null) return;
        _host = new Node { Name = "Sounds" };
        tree.Root.CallDeferred(Node.MethodName.AddChild, _host);
        tree.NodeAdded += node =>
        {
            if (node is BaseButton button) button.Pressed += () => Play("click");
        };
    }

    public static void Play(string name)
    {
        if (!Settings.Sound || _host is null || !_host.IsInsideTree()) return;
        if (!Made.TryGetValue(name, out var stream)) Made[name] = stream = Make(name);
        var player = new AudioStreamPlayer { Stream = stream, VolumeDb = -8 };
        _host.AddChild(player);
        player.Finished += player.QueueFree;
        player.Play();
    }

    private static AudioStreamWav Make(string name) => name switch
    {
        "click" => Tone(0.04, 900, 900, noise: 0),
        "step" => Tone(0.07, 110, 70, noise: 0.5),
        "shot" => Tone(0.18, 320, 60, noise: 0.8),
        "alien_shot" => Tone(0.28, 1400, 300, noise: 0.1),
        "hit" => Tone(0.15, 200, 90, noise: 0.4),
        "die" => Tone(0.5, 380, 80, noise: 0.15),
        "blast" => Tone(0.9, 90, 30, noise: 0.85),
        "mind" => Tone(0.8, 240, 660, noise: 0),
        "alert" => Tone(0.5, 660, 880, noise: 0),
        "won" => Tone(0.7, 440, 880, noise: 0),
        "lost" => Tone(0.9, 330, 110, noise: 0),
        _ => throw new ArgumentOutOfRangeException(nameof(name), name, "No such sound"),
    };

    /// <summary>A tone sliding between two pitches, mixed with noise, fading out.</summary>
    private static AudioStreamWav Tone(double seconds, double from, double to, double noise)
    {
        var count = (int)(seconds * Rate);
        var data = new byte[count * 2];
        var random = new Random(1);
        double phase = 0, held = 0;
        for (int i = 0; i < count; i++)
        {
            var t = (double)i / count;
            phase += (from + (to - from) * t) / Rate * Math.Tau;
            // Smoothed noise sounds less like a hiss.
            held = held * 0.6 + (random.NextDouble() * 2 - 1) * 0.4;
            var value = Math.Sin(phase) * (1 - noise) + held * 2 * noise;
            var fade = Math.Min(1, i / 100.0) * (1 - t) * (1 - t);
            var sample = (short)(Math.Clamp(value * fade, -1, 1) * 20000);
            data[i * 2] = (byte)sample;
            data[i * 2 + 1] = (byte)(sample >> 8);
        }

        return new AudioStreamWav { Format = AudioStreamWav.FormatEnum.Format16Bits, MixRate = Rate, Data = data };
    }
}
