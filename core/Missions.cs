using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace Nightwatch.Core;

/// <summary>A hand-made square of map. Rows use terrain symbols and the spawn marks a/A (alien), c/C (civilian) and p (soldier).</summary>
public sealed record Block(string Id, string Theme, string Base, List<string> Ground, List<string>? Upper = null, int ExtraAliens = 0);

/// <summary>
/// Damage done by a crash: how much of the hull is torn open, how much debris lies around, how many fires
/// burn and what share of their health the aliens in the craft have lost.
/// </summary>
public sealed record Wreck(int HullBreakPercent, int DebrisPercent, int Fires, Range Wounds);

public sealed record Mission(string Id, int Side, List<string> Themes, List<string> Craft, Range Aliens, Wreck? Wreck = null, Range? Civilians = null,
    string Start = "transport", bool Special = false);

/// <summary>How hard the aliens of a mission are: more of them, ranked leaders, better skills.</summary>
public sealed record Threat(int ExtraAliens = 0, int Leaders = 0, bool Commander = false, int SkillPercent = 100,
    bool Navigator = false, int Arms = 0);

/// <summary>The blocks and mission types, read from data/blocks.json and data/missions.json.</summary>
public sealed class MissionBook
{
    private sealed record BlockFile(int Version, int Size, List<Block> Blocks);
    private sealed record MissionFile(int Version, List<Mission> Missions);

    private MissionBook(int size, List<Block> blocks, List<Mission> missions) =>
        (BlockSize, Blocks, Missions) = (size, blocks, missions);

    public int BlockSize { get; }
    public IReadOnlyList<Block> Blocks { get; }
    public IReadOnlyList<Mission> Missions { get; }

    public static MissionBook Load(string blocksJson, string missionsJson)
    {
        var blocks = Json.Read<BlockFile>(blocksJson, "blocks.json");
        var missions = Json.Read<MissionFile>(missionsJson, "missions.json");
        if (blocks.Version != 1 || missions.Version != 1) throw new DataException("blocks.json and missions.json: version must be 1.");

        foreach (var block in blocks.Blocks)
        {
            // Large blocks cover several cells of the grid.
            var side = block.Ground.Count;
            var layers = block.Upper is null ? [block.Ground] : new[] { block.Ground, block.Upper };
            if (side == 0 || side % blocks.Size != 0 || layers.Any(l => l.Count != side || l.Any(row => row.Length != side)))
                throw new DataException($"blocks.json: '{block.Id}' is not a square of the block size.");
        }

        foreach (var mission in missions.Missions)
        {
            var needed = mission.Themes.Append(mission.Start).All(t => blocks.Blocks.Any(b => b.Theme == t))
                && mission.Craft.All(c => blocks.Blocks.Any(b => b.Id == c));
            if (!needed) throw new DataException($"missions.json: '{mission.Id}' names blocks that do not exist.");
        }

        return new MissionBook(blocks.Size, blocks.Blocks, missions.Missions);
    }

    public Mission Find(string id) => Missions.First(m => m.Id == id);
}

/// <summary>A generated map with the places where each side can start.</summary>
public sealed record MapPlan(BattleMap Map, string Theme, Block Craft, IReadOnlyList<Position> CraftSpawns,
    IReadOnlyList<Position> FieldSpawns, IReadOnlyList<Position> CraftGround, IReadOnlyList<Position> CivilianSpawns);

/// <summary>Puts a map together from blocks: the transport at the south edge, a craft in the north half.</summary>
public static class MapGenerator
{
    private const int Levels = 2;

    public static MapPlan Generate(MissionBook book, Mission mission, string terrainJson, GameRandom random)
    {
        var size = book.BlockSize;
        var side = mission.Side;
        var theme = mission.Themes[random.Range(0, mission.Themes.Count - 1)];
        var craftId = mission.Craft[random.Range(0, mission.Craft.Count - 1)];
        var craft = book.Blocks.First(b => b.Id == craftId);
        var rows = new char[Levels][][];
        for (int level = 0; level < Levels; level++)
            rows[level] = Enumerable.Range(0, side * size).Select(_ => new string(' ', side * size).ToCharArray()).ToArray();

        var taken = new bool[side, side];
        var players = new List<Position>();
        var craftSpawns = new List<Position>();
        var fieldSpawns = new List<Position>();
        var civilianSpawns = new List<Position>();

        void Place(Block block, int cellX, int cellY, int turns, List<Position> aliens)
        {
            var span = block.Ground.Count / size;
            for (int x = 0; x < span; x++)
                for (int y = 0; y < span; y++)
                    taken[cellX + x, cellY + y] = true;

            for (int level = 0; level < Levels; level++)
            {
                var source = level == 0 ? block.Ground : block.Upper;
                if (source is null) continue;
                var turned = Turn(source, turns);
                for (int y = 0; y < turned.Length; y++)
                    for (int x = 0; x < turned.Length; x++)
                    {
                        var at = new Position(cellX * size + x, cellY * size + y, level);
                        var symbol = turned[y][x];
                        if (symbol == 'p') players.Add(at);
                        if (symbol is 'a' or 'A') aliens.Add(at);
                        if (symbol is 'c' or 'C') civilianSpawns.Add(at);
                        rows[level][at.Y][at.X] = symbol switch { 'p' or 'a' or 'c' => block.Base[0], 'A' or 'C' => '.', _ => symbol };
                    }
            }
        }

        Place(book.Blocks.First(b => b.Theme == mission.Start), random.Range(0, side - 1), side - 1, 0, fieldSpawns);
        var span = craft.Ground.Count / size;
        var craftX = random.Range(0, side - span);
        var craftY = random.Range(0, Math.Max(0, side / 2 - span));
        Place(craft, craftX, craftY, random.Range(0, 3), craftSpawns);

        var pool = book.Blocks.Where(b => b.Theme == theme).ToList();
        var used = new Dictionary<string, int>();
        for (int y = 0; y < side; y++)
            for (int x = 0; x < side; x++)
            {
                if (taken[x, y]) continue;
                // Prefer the blocks used least, so one map does not repeat itself.
                var least = pool.Min(b => used.GetValueOrDefault(b.Id));
                var fresh = pool.Where(b => used.GetValueOrDefault(b.Id) == least).ToList();
                var block = fresh[random.Range(0, fresh.Count - 1)];
                used[block.Id] = least + 1;
                Place(block, x, y, random.Range(0, 3), fieldSpawns);
            }

        var around = new List<Position>();
        for (int y = craftY * size; y < (craftY + span) * size; y++)
            for (int x = craftX * size; x < (craftX + span) * size; x++)
                around.Add(new Position(x, y, 0));

        if (mission.Wreck is { } wreck)
            foreach (var at in around)
            {
                var symbol = rows[0][at.Y][at.X];
                // The hull tears open, and pieces of it lie around.
                var chance = symbol == 'H' ? wreck.HullBreakPercent : wreck.DebrisPercent;
                if (random.Range(1, 100) <= chance && !players.Contains(at))
                    rows[0][at.Y][at.X] = ':';
            }

        var json = JsonSerializer.Serialize(new
        {
            version = 1,
            levels = rows.Select(l => l.Select(r => new string(r)).ToArray()).ToArray(),
        });
        var map = BattleMap.Load(terrainJson, json, $"{mission.Id} map");
        map.SetSpawns(players, craftSpawns.Concat(fieldSpawns).ToList());
        return new MapPlan(map, theme, craft, craftSpawns, fieldSpawns, around, civilianSpawns);
    }

    /// <summary>Turns a square of rows clockwise by quarter turns.</summary>
    private static char[][] Turn(IReadOnlyList<string> rows, int turns)
    {
        var result = rows.Select(r => r.ToCharArray()).ToArray();
        var n = result.Length;
        for (int t = 0; t < turns; t++)
        {
            var from = result;
            result = Enumerable.Range(0, n)
                .Select(y => Enumerable.Range(0, n).Select(x => from[n - 1 - x][y]).ToArray())
                .ToArray();
        }

        return result;
    }
}

public sealed partial class Battle
{
    /// <summary>A generated mission: recruits in the transport, aliens in and around their craft.</summary>
    public static Battle Start(MissionBook book, string mission, string terrainJson, UnitRoster roster, CombatRules rules,
        Armory armory, ulong seed, IReadOnlyList<UnitType>? squad = null, IReadOnlyDictionary<string, int>? supply = null, string? craft = null, Threat? threat = null)
    {
        var random = new GameRandom(seed);
        var type = book.Find(mission);
        if (craft is not null) type = type with { Craft = [craft] };
        var plan = MapGenerator.Generate(book, type, terrainJson, random);
        // Without a squad given, fresh recruits fill every place.
        var units = squad is null
            ? plan.Map.Spawns.Select((p, i) => new Unit(i + 1, roster.Recruit.Roll(random), p)).ToList()
            : squad.Zip(plan.Map.Spawns).Select((pair, i) => new Unit(i + 1, pair.First, pair.Second)).ToList();

        // Half the aliens stay with their craft, as far as it has room.
        threat ??= new Threat();
        var count = Math.Max(2, type.Aliens.Roll(random) + plan.Craft.ExtraAliens + threat.ExtraAliens);
        var inside = plan.CraftSpawns.ToList();
        var outside = plan.FieldSpawns.ToList();
        // One species leads each mission, so missions differ.
        var lead = roster.Aliens[random.Range(0, roster.Aliens.Count - 1)];
        for (int i = 0; i < count && inside.Count + outside.Count > 0; i++)
        {
            var from = (i % 2 == 0 && inside.Count > 0) || outside.Count == 0 ? inside : outside;
            var at = from[random.Range(0, from.Count - 1)];
            from.Remove(at);
            var alien = random.Range(1, 100) <= rules.AiLeadSpeciesPercent ? lead : roster.Aliens[random.Range(0, roster.Aliens.Count - 1)];
            // The first aliens placed carry the ranks; the first place is in the craft.
            if (i == 0 && threat.Commander && roster.Commanders is { Count: > 0 } commanders) alien = commanders[0];
            else if (i < threat.Leaders + (threat.Commander ? 1 : 0) && roster.Leaders is { Count: > 0 } leaders)
                alien = leaders[random.Range(0, leaders.Count - 1)];
            else if (threat.Navigator && i == threat.Leaders + (threat.Commander ? 1 : 0) && roster.Navigators is { Count: > 0 } navigators)
                alien = navigators[random.Range(0, navigators.Count - 1)];
            alien = Armed(alien, threat.Arms);
            if (threat.SkillPercent != 100)
                alien = alien with { Firing = alien.Firing * threat.SkillPercent / 100, Reactions = alien.Reactions * threat.SkillPercent / 100 };
            units.Add(new Unit(units.Count + 1, alien, at, Faction.Alien));
        }

        var homes = plan.CivilianSpawns.ToList();
        for (int i = type.Civilians?.Roll(random) ?? 0; i > 0 && homes.Count > 0 && roster.Civilian is { } civilian; i--)
        {
            var at = homes[random.Range(0, homes.Count - 1)];
            homes.Remove(at);
            units.Add(new Unit(units.Count + 1, civilian, at, Faction.Civilian));
        }

        if (type.Wreck is not null)
            foreach (var unit in units.Where(u => plan.CraftSpawns.Contains(u.Position)))
                unit.Health -= unit.Health * type.Wreck.Wounds.Roll(random) / 100;

        var battle = new Battle(plan.Map, units, rules, armory, random, supply);
        battle.TerrainJson = terrainJson;
        battle.Craft = plan.Craft.Id;
        battle.Mission = type.Id;
        if (type.Wreck is not null) battle.SetAlight(plan.CraftGround, type.Wreck.Fires);
        return battle;
    }

    /// <summary>
    /// As the war goes on the aliens bring heavier guns: first rifles for the strong, then heavy guns for
    /// their leaders and rifles for all.
    /// </summary>
    private static UnitType Armed(UnitType alien, int arms)
    {
        if (arms <= 0 || alien.Weapon != "plasma_pistol") return alien;
        var ranked = alien.Id.EndsWith("_leader") || alien.Id.EndsWith("_commander");
        var weapon = arms >= 2 && ranked ? "heavy_plasma" : arms >= 2 || alien.Id.StartsWith("carapace") ? "plasma_rifle" : alien.Weapon;
        return alien with
        {
            Weapon = weapon,
            Kit = alien.Kit?.Select(id => id == "plasma_pistol_clip" ? weapon + "_clip" : id).ToList(),
        };
    }

    /// <summary>Starts fires on some of the flammable tiles given.</summary>
    private void SetAlight(IReadOnlyList<Position> area, int count)
    {
        var fuel = area.Where(p => Map[p].Flammable && UnitAt(p) is null).ToList();
        for (int i = 0; i < count && fuel.Count > 0; i++)
        {
            var at = fuel[Random.Range(0, fuel.Count - 1)];
            fuel.Remove(at);
            Ignite(at);
        }

        UpdateSight();
    }
}
