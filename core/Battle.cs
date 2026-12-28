using System.Collections.Generic;
using System.Linq;

namespace Nightwatch.Core;

/// <summary>The state of one tactical battle.</summary>
public sealed class Battle(BattleMap map, IReadOnlyList<Unit> units)
{
    public BattleMap Map { get; } = map;
    public IReadOnlyList<Unit> Units { get; } = units;

    public static Battle Start(BattleMap map, UnitType type) =>
        new(map, map.Spawns.Select((p, i) => new Unit(i + 1, type, p)).ToList());

    public Unit? UnitAt(Position position) => Units.FirstOrDefault(u => u.Position == position);
}
