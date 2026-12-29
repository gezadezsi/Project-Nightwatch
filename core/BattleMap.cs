using System.Collections.Generic;
using System.Linq;

namespace Nightwatch.Core;

/// <summary>A tile position. X runs east, Y runs south, Level runs up.</summary>
public readonly record struct Position(int X, int Y, int Level);

/// <summary>TU is the cost to enter the tile; 0 means it cannot be entered.</summary>
public sealed record Terrain(string Id, string Symbol, int Tu, string? Link = null, bool Solid = false, int Armour = 0, string? BreaksTo = null, bool Flammable = false)
{
    public bool Walkable => Tu > 0;

    /// <summary>On an upper level, whether it blocks sight and bullets from below. Stair and lift openings do not.</summary>
    public bool HasFloor => Id != "air" && Link is null;
}

public sealed class BattleMap
{
    private sealed record TerrainFile(int Version, List<Terrain> Terrain);
    private sealed record MapFile(int Version, List<List<string>> Levels, List<Position>? Spawns = null, List<Position>? AlienSpawns = null);

    private readonly Terrain[,,] _tiles;

    private readonly Dictionary<string, Terrain> _kinds;

    private BattleMap(Terrain[,,] tiles, Dictionary<string, Terrain> kinds)
    {
        _tiles = tiles;
        _kinds = kinds;
    }

    internal void Replace(Position p, string id) => _tiles[p.X, p.Y, p.Level] = _kinds[id];

    /// <summary>Where the player's soldiers start.</summary>
    public IReadOnlyList<Position> Spawns { get; private set; } = [];

    /// <summary>Places where aliens may start.</summary>
    public IReadOnlyList<Position> AlienSpawns { get; private set; } = [];

    internal void SetSpawns(IReadOnlyList<Position> soldiers, IReadOnlyList<Position> aliens) =>
        (Spawns, AlienSpawns) = (soldiers, aliens);

    public int Width => _tiles.GetLength(0);
    public int Depth => _tiles.GetLength(1);
    public int Levels => _tiles.GetLength(2);

    public Terrain this[Position p] => _tiles[p.X, p.Y, p.Level];

    public bool Contains(Position p) =>
        p.X >= 0 && p.X < Width && p.Y >= 0 && p.Y < Depth && p.Level >= 0 && p.Level < Levels;

    public bool Walkable(Position p) => Contains(p) && this[p].Walkable;

    /// <summary>Somewhere a unit can be: ground to stand on, or for a flyer the open air above.</summary>
    public bool Passable(Position p, bool flies) => Walkable(p) || (flies && Contains(p) && p.Level > 0 && this[p].Id == "air");

    public static BattleMap Load(string terrainJson, string mapJson, string source)
    {
        var terrain = Json.Read<TerrainFile>(terrainJson, "terrain.json");
        var map = Json.Read<MapFile>(mapJson, source);
        if (terrain.Version != 1 || map.Version != 1) throw new DataException($"{source}: version must be 1.");

        var bySymbol = new Dictionary<char, Terrain>();
        foreach (var t in terrain.Terrain)
            if (t.Symbol.Length != 1 || t.Tu < 0 || !bySymbol.TryAdd(t.Symbol[0], t))
                throw new DataException($"terrain.json: bad or repeated entry '{t.Id}'.");

        if (map.Levels.Count == 0 || map.Levels[0].Count == 0 || map.Levels[0][0].Length == 0)
            throw new DataException($"{source}: the map is empty.");

        int depth = map.Levels[0].Count, width = map.Levels[0][0].Length;
        if (map.Levels.Any(l => l.Count != depth || l.Any(row => row.Length != width)))
            throw new DataException($"{source}: all levels and rows must have the same size.");

        var tiles = new Terrain[width, depth, map.Levels.Count];
        for (int level = 0; level < map.Levels.Count; level++)
            for (int y = 0; y < depth; y++)
                for (int x = 0; x < width; x++)
                    tiles[x, y, level] = bySymbol.TryGetValue(map.Levels[level][y][x], out var t)
                        ? t
                        : throw new DataException($"{source}: unknown symbol '{map.Levels[level][y][x]}'.");

        var kinds = terrain.Terrain.ToDictionary(t => t.Id);
        if (terrain.Terrain.Any(t => t.BreaksTo is not null && !kinds.ContainsKey(t.BreaksTo)))
            throw new DataException("terrain.json: breaksTo names an unknown terrain.");

        var result = new BattleMap(tiles, kinds);
        result.Spawns = map.Spawns ?? [];
        result.AlienSpawns = map.AlienSpawns ?? [];
        var all = result.Spawns.Concat(result.AlienSpawns).ToList();
        if (all.Any(p => !result.Walkable(p)) || all.Distinct().Count() != all.Count)
            throw new DataException($"{source}: every spawn must be its own walkable tile.");

        return result;
    }
}
