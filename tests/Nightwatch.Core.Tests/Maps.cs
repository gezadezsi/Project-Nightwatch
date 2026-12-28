using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using Nightwatch.Core;

internal static class Maps
{
    public static string Data(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", name));

    /// <summary>Builds a small map from rows of terrain symbols, one array per level.</summary>
    public static BattleMap From(params string[][] levels) => BattleMap.Load(
        Data("terrain.json"), JsonSerializer.Serialize(new { version = 1, levels }), "test map");

    public static CombatRules Rules() => CombatRules.Load(Data("combat.json"), "combat.json");

    public static UnitRoster Roster() => UnitRoster.Load(Data("units.json"), "units.json");

    public static UnitType Soldier(int reactions = 40, int firing = 60, int health = 30) =>
        new("test", 55, 55, health, reactions, firing, new Armour(12, 8, 5), "rifle");

    public static Armory Armory() => new(
        WeaponCatalog.Load(Data("weapons.json"), "weapons.json"), ItemCatalog.Load(Data("items.json"), "items.json"));
}
