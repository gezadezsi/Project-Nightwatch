using System.Collections.Generic;

namespace Nightwatch.Core;

public sealed record UnitType(string Id, int Tu, int Energy)
{
    private sealed record UnitFile(int Version, List<UnitType> Units);

    public static IReadOnlyDictionary<string, UnitType> Load(string json, string source)
    {
        var file = Json.Read<UnitFile>(json, source);
        var result = new Dictionary<string, UnitType>();
        foreach (var unit in file.Units)
            if (file.Version != 1 || unit.Tu <= 0 || unit.Energy <= 0 || !result.TryAdd(unit.Id, unit))
                throw new DataException($"{source}: bad or repeated unit '{unit.Id}'.");
        return result;
    }
}

public sealed class Unit(int number, UnitType type, Position position)
{
    public int Number { get; } = number;
    public UnitType Type { get; } = type;
    public Position Position { get; internal set; } = position;
    public int Tu { get; internal set; } = type.Tu;
    public int Energy { get; internal set; } = type.Energy;
}
