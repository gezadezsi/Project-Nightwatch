using System.Collections.Generic;
using System.IO;
using System.Linq;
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
        // Chance picks only among the everyday missions.
        var usual = book.Missions.Where(m => !m.Special).ToList();
        var battle = Battle.Start(
        book,
        mission ?? usual[new GameRandom(seed).Range(0, usual.Count - 1)].Id,
        Read("data/terrain.json"),
        UnitRoster.Load(Read("data/units.json"), "data/units.json"),
        CombatRules.Load(Read("data/combat.json"), "data/combat.json"),
        new Armory(LoadWeapons(), ItemCatalog.Load(Read("data/items.json"), "data/items.json")),
        seed);
        LoadNames().NameSquad(battle, seed);
        return battle;
    }

    public static UnitRoster LoadRoster() => UnitRoster.Load(Read("data/units.json"), "data/units.json");

    public static CombatRules LoadCombat() => CombatRules.Load(Read("data/combat.json"), "data/combat.json");

    public static Armory LoadArmory() =>
        new(LoadWeapons(), ItemCatalog.Load(Read("data/items.json"), "data/items.json"));

    public static CampaignRules LoadCampaignRules() =>
        CampaignRules.Load(Read("data/campaign.json"), "data/campaign.json");

    public static WorldRules LoadWorld() => WorldRules.Load(Read("data/world.json"), "data/world.json");

    public static WorldMap LoadCoast() => WorldMap.Load(Read("data/coast.json"), "data/coast.json");

    public static NameList LoadNames() => NameList.Load(Read("data/names.json"), "data/names.json");

    public static Campaign NewCampaign(ulong seed, bool eased, int difficulty)
    {
        var campaign = Campaign.New(LoadCampaignRules(), LoadRoster().Recruit, LoadWorld(), LoadCoast(), seed, eased, difficulty);
        campaign.Names = LoadNames();
        return campaign;
    }

    public static Campaign ResumeCampaign(CampaignState state) =>
        new(LoadCampaignRules(), LoadRoster().Recruit, LoadWorld(), LoadCoast(), state) { Names = LoadNames() };

    public static Battle? Deploy(Campaign campaign, Offer offer) => campaign.Deploy(offer, campaign.SquadFor(offer), LoadMissions(),
        Read("data/terrain.json"), LoadRoster(), LoadCombat(), LoadArmory());

    private static string Read(string name)
    {
        using var stream = typeof(GameFiles).Assembly.GetManifestResourceStream(name)
            ?? throw new FileNotFoundException($"Missing built-in file: {name}");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
