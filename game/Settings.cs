using Godot;

namespace Nightwatch.Game;

/// <summary>Choices kept while the game runs.</summary>
public static class Settings
{
    /// <summary>Set NIGHTWATCH_SEED to replay a battle.</summary>
    public static ulong NewSeed() =>
        ulong.TryParse(OS.GetEnvironment("NIGHTWATCH_SEED"), out var seed) ? seed : (ulong)System.DateTime.Now.Ticks;

    public static string Language { get; set; } = OS.GetLocaleLanguage();
}
