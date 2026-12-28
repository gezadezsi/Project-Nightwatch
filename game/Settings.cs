using Godot;

namespace Nightwatch.Game;

/// <summary>Choices kept while the game runs.</summary>
public static class Settings
{
    /// <summary>Set NIGHTWATCH_SEED to replay a battle.</summary>
    public static ulong NewSeed() =>
        ulong.TryParse(OS.GetEnvironment("NIGHTWATCH_SEED"), out var seed) ? seed : (ulong)System.DateTime.Now.Ticks;

    /// <summary>Softer firearm damage. The original values are the default.</summary>
    public static bool Eased { get; set; }

    /// <summary>The kind of mission to fight, or null to let chance decide.</summary>
    public static string? Mission { get; set; }

    /// <summary>Fight in the dark.</summary>
    public static bool Night { get; set; }

    /// <summary>The battle the equip screen has prepared.</summary>
    public static Nightwatch.Core.Battle? Battle { get; set; }

    public static string Language { get; set; } = OS.GetLocaleLanguage();
}
