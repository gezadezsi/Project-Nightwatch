using System.Collections.Generic;
using System.IO;
using Nightwatch.Core;

namespace Nightwatch.Game;

/// <summary>Reads the files from locale/ and data/ that are built into the game.</summary>
public static class GameFiles
{
    public static Localizer LoadText()
    {
        var localizer = new Localizer();
        foreach (var language in new[] { "en", "hu" })
            localizer.Add(language, Read($"locale/{language}.json"));
        return localizer;
    }

    public static IReadOnlyDictionary<string, Weapon> LoadWeapons() =>
        WeaponCatalog.Load(Read("data/weapons.json"), "data/weapons.json");

    public static BattleMap LoadMap(string name) =>
        BattleMap.Load(Read("data/terrain.json"), Read($"data/maps/{name}.json"), $"data/maps/{name}.json");

    public static Battle LoadBattle(string map, int aliens, ulong seed) => Battle.Start(
        LoadMap(map),
        UnitRoster.Load(Read("data/units.json"), "data/units.json"),
        CombatRules.Load(Read("data/combat.json"), "data/combat.json"),
        new Armory(LoadWeapons(), ItemCatalog.Load(Read("data/items.json"), "data/items.json")),
        aliens,
        seed);

    public static MissionBook LoadMissions() =>
        MissionBook.Load(Read("data/blocks.json"), Read("data/missions.json"));

    /// <summary>A generated mission. Without a type given, the seed picks one.</summary>
    public static Battle LoadMission(string? mission, ulong seed)
    {
        var book = LoadMissions();
        return Battle.Start(
        book,
        mission ?? book.Missions[new GameRandom(seed).Range(0, book.Missions.Count - 1)].Id,
        Read("data/terrain.json"),
        UnitRoster.Load(Read("data/units.json"), "data/units.json"),
        CombatRules.Load(Read("data/combat.json"), "data/combat.json"),
        new Armory(LoadWeapons(), ItemCatalog.Load(Read("data/items.json"), "data/items.json")),
        seed);
    }

    private static string Read(string name)
    {
        using var stream = typeof(GameFiles).Assembly.GetManifestResourceStream(name)
            ?? throw new FileNotFoundException($"Missing built-in file: {name}");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
