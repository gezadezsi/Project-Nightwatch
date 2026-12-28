using Godot;

namespace Nightwatch.Game;

/// <summary>Choices kept while the game runs.</summary>
public static class Settings
{
    public static string Language { get; set; } = OS.GetLocaleLanguage();
}
