using System;
using System.Collections.Generic;
using System.Linq;

namespace Nightwatch.Core;

// Plain data for a save file.

public sealed record SavedItem(string Id, int Rounds, int Timer, int Heals, int Stimulants, int Painkillers, Slot Slot = Slot.Ground, int X = 0, int Y = 0);

public sealed record SavedUnit(int Number, UnitType Type, Faction Faction, Position Position, Facing Facing, bool Kneeling, int Tu, int Energy,
    int Health, int Stun, int Morale, List<BodyPart> Wounds, int Soothed, Armour Armour, List<SavedItem> Items, bool Dazed = false, string Name = "",
    bool HoldFire = false, int Kills = 0, bool Wounded = false, int? LastHitBy = null);

public sealed record SavedPile(Position At, List<SavedItem> Items);

public sealed record SavedCloud(Position At, int Turns);

public sealed record SavedNote(int Number, Position At);

public sealed record SavedBattle(int Version, List<List<string>> Map, List<SavedUnit> Units, List<SavedItem> Supply, List<SavedPile> Ground,
    List<SavedCloud> Smoke, List<SavedCloud> Fire, List<Position> Explored, int Turn, bool Aborted, bool Night, bool Eased, string? Mission,
    List<string> Locked, ulong Random, List<SavedNote> Known, List<SavedNote> Patrol, string TerrainJson, string? Craft, List<int>? Moved = null);

public sealed partial class Battle
{
    public SavedBattle Save()
    {
        static SavedItem Write(Item item, Slot slot = Slot.Ground, int x = 0, int y = 0) =>
            new(item.Def.Id, item.Rounds, item.Timer, item.Heals, item.Stimulants, item.Painkillers, slot, x, y);

        var map = Enumerable.Range(0, Map.Levels).Select(level => Enumerable.Range(0, Map.Depth)
            .Select(y => string.Concat(Enumerable.Range(0, Map.Width).Select(x => Map[new Position(x, y, level)].Symbol))).ToList()).ToList();

        return new SavedBattle(1, map,
            Units.Select(u => new SavedUnit(u.Number, u.Type, u.Faction, u.Position, u.Facing, u.Kneeling, u.Tu, u.Energy, u.Health, u.Stun,
                u.Morale, u.Wounds.ToList(), u.Soothed, u.Armour, u.Inventory.Items.Select(p => Write(p.Item, p.Slot, p.X, p.Y)).ToList(), u.Dazed, u.Name, u.HoldFire, u.Kills,
                u.Wounded, u.LastHitBy is { } by ? Units.ToList().IndexOf(by) : null)).ToList(),
            _supply.Select(i => Write(i)).ToList(),
            _ground.Select(g => new SavedPile(g.Key, g.Value.Select(i => Write(i)).ToList())).ToList(),
            _smoke.Select(c => new SavedCloud(c.Key, c.Value)).ToList(),
            _fire.Select(c => new SavedCloud(c.Key, c.Value)).ToList(),
            _explored.ToList(), Turn, Aborted, Night, Eased, Mission, Locked.ToList(), Random.State,
            _ai.Known.Select(n => new SavedNote(n.Key, n.Value)).ToList(),
            _ai.Patrols.Select(n => new SavedNote(n.Key, n.Value)).ToList(),
            TerrainJson ?? throw new InvalidOperationException("Only generated missions can be saved."), Craft, _moved.ToList());
    }

    public static Battle Restore(SavedBattle save, CombatRules rules, Armory armory)
    {
        if (save.Version != 1) throw new DataException("This saved battle is from another version of the game.");

        var map = BattleMap.Load(save.TerrainJson,
            System.Text.Json.JsonSerializer.Serialize(new { version = 1, levels = save.Map }), "saved map");

        Item Read(SavedItem saved)
        {
            var item = armory.Items.Create(saved.Id);
            (item.Rounds, item.Timer, item.Heals, item.Stimulants, item.Painkillers) =
                (saved.Rounds, saved.Timer, saved.Heals, saved.Stimulants, saved.Painkillers);
            return item;
        }

        // No units yet, so that nothing is issued to them.
        var units = new List<Unit>();
        var battle = new Battle(map, units, rules, armory, new GameRandom(save.Random), new Dictionary<string, int>())
        {
            TerrainJson = save.TerrainJson,
            Craft = save.Craft,
            Mission = save.Mission,
            Eased = save.Eased,
            Locked = save.Locked.ToHashSet(),
            Turn = save.Turn,
            Aborted = save.Aborted,
        };

        foreach (var saved in save.Units)
        {
            var unit = new Unit(saved.Number, saved.Type, saved.Position, saved.Faction)
            {
                Facing = saved.Facing,
                Kneeling = saved.Kneeling,
                Tu = saved.Tu,
                Energy = saved.Energy,
                Health = saved.Health,
                Stun = saved.Stun,
                Morale = saved.Morale,
                Soothed = saved.Soothed,
                Armour = saved.Armour,
                Dazed = saved.Dazed,
                Name = saved.Name,
                HoldFire = saved.HoldFire,
                Kills = saved.Kills,
                Wounded = saved.Wounded,
            };
            foreach (var part in saved.Wounds) unit.AddWound(part);
            foreach (var item in saved.Items) unit.Inventory.Put(Read(item), item.Slot, item.X, item.Y);
            units.Add(unit);
        }

        for (int i = 0; i < save.Units.Count; i++)
            if (save.Units[i].LastHitBy is { } by)
                units[i].LastHitBy = units[by];

        battle._moved.UnionWith(save.Moved ?? []);
        battle._supply.AddRange(save.Supply.Select(Read));
        foreach (var pile in save.Ground) battle._ground[pile.At] = pile.Items.Select(Read).ToList();
        foreach (var cloud in save.Smoke) battle._smoke[cloud.At] = cloud.Turns;
        foreach (var cloud in save.Fire) battle._fire[cloud.At] = cloud.Turns;
        foreach (var note in save.Known) battle._ai.Known[note.Number] = note.At;
        foreach (var note in save.Patrol) battle._ai.Patrols[note.Number] = note.At;
        battle._night = save.Night;
        battle._sightStamp++;
        battle.UpdateSight();
        battle._explored.UnionWith(save.Explored);
        return battle;
    }
}

/// <summary>One save file: a campaign, a battle, or a campaign in the middle of a battle.</summary>
public sealed record SaveGame(int Version, CampaignState? Campaign, SavedBattle? Battle)
{
    private static readonly System.Text.Json.JsonSerializerOptions Options = new()
    {
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() },
    };

    public string Write() => System.Text.Json.JsonSerializer.Serialize(this, Options);

    public static SaveGame Read(string json)
    {
        try
        {
            var save = System.Text.Json.JsonSerializer.Deserialize<SaveGame>(json, Options);
            return save is { Version: 2 } ? save : throw new DataException("This save is from another version of the game.");
        }
        catch (System.Text.Json.JsonException e)
        {
            throw new DataException($"The save file is damaged: {e.Message}", e);
        }
    }
}
