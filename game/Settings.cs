using Godot;

namespace Nightwatch.Game;

/// <summary>Choices kept while the game runs.</summary>
public static class Settings
{
    /// <summary>Set NIGHTWATCH_SEED to replay a battle.</summary>
    public static ulong NewSeed() =>
        ulong.TryParse(OS.GetEnvironment("NIGHTWATCH_SEED"), out var seed) ? seed : (ulong)System.DateTime.Now.Ticks;

    private const string File = "user://settings.cfg";
    private static readonly ConfigFile Stored = Load();

    private static ConfigFile Load()
    {
        var file = new ConfigFile();
        file.Load(File); // A missing file leaves the defaults.
        return file;
    }

    private static T Get<[MustBeVariant] T>(string key, T fallback) =>
        Stored.GetValue("choices", key, Variant.From(fallback)).As<T>();

    private static void Set<[MustBeVariant] T>(string key, T value)
    {
        Stored.SetValue("choices", key, Variant.From(value));
        Stored.Save(File);
    }

    /// <summary>Softer firearm damage. The original values are the default.</summary>
    public static bool Eased { get => Get("eased", false); set => Set("eased", value); }

    public static bool Sound { get => Get("sound", true); set => Set("sound", value); }

    public static int EffectsVolume { get => Get("effects_volume", 80); set => Set("effects_volume", value); }

    public static int MusicVolume { get => Get("music_volume", 60); set => Set("music_volume", value); }

    public static Nightwatch.Core.MusicMode MusicMode
    {
        get => (Nightwatch.Core.MusicMode)Get("music_mode", 0);
        set => Set("music_mode", (int)value);
    }

    /// <summary>The file name of the chosen track.</summary>
    public static string MusicTrack { get => Get("music_track", ""); set => Set("music_track", value); }

    /// <summary>Show short hints the first time each screen is opened.</summary>
    public static bool Hints { get => Get("hints", true); set => Set("hints", value); }

    /// <summary>The squad list in battle folded down to its total.</summary>
    public static bool SquadFolded { get => Get("squad_folded", false); set => Set("squad_folded", value); }

    /// <summary>The battle's little map, shut until asked for.</summary>
    public static bool MapOpen { get => Get("map_open", false); set => Set("map_open", value); }

    public static bool HintSeen(string id) => Get("seen_" + id, false);

    public static void SeeHint(string id, bool seen = true) => Set("seen_" + id, seen);

    /// <summary>The kind of mission to fight, or null to let chance decide.</summary>
    public static string? Mission { get; set; }

    /// <summary>Fight in the dark.</summary>
    public static bool Night { get; set; }

    /// <summary>The battle the equip screen has prepared.</summary>
    public static Nightwatch.Core.Battle? Battle { get; set; }

    /// <summary>The campaign being played, or null in a quick battle.</summary>
    public static Nightwatch.Core.Campaign? Campaign { get; set; }

    /// <summary>What the last mission brought home, for the base to report.</summary>
    public static Nightwatch.Core.Outcome? Outcome { get; set; }

    /// <summary>Chosen for a new campaign: 0 is the easiest.</summary>
    public static int Difficulty { get => Get("difficulty", 1); set => Set("difficulty", value); }

    public static string Language { get => Get("language", OS.GetLocaleLanguage()); set => Set("language", value); }
}
