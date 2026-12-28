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

    public bool IsFree(Position position) => Map.Walkable(position) && UnitAt(position) is null;

    public IReadOnlyList<Step>? PlanMove(Unit unit, Position goal) => Pathfinder.Find(this, unit.Position, goal);

    /// <summary>How many steps of the path the unit can pay for.</summary>
    public static int Affordable(Unit unit, IReadOnlyList<Step> path)
    {
        int tu = 0, energy = 0, count = 0;
        foreach (var step in path)
        {
            tu += step.Tu;
            energy += step.Energy;
            if (tu > unit.Tu || energy > unit.Energy) break;
            count++;
        }

        return count;
    }

    /// <summary>Moves as far towards the goal as TU and energy allow and returns the steps taken.</summary>
    public IReadOnlyList<Step> Move(Unit unit, Position goal)
    {
        var path = PlanMove(unit, goal);
        if (path is null) return [];

        var taken = path.Take(Affordable(unit, path)).ToList();
        foreach (var step in taken)
        {
            unit.Position = step.To;
            unit.Tu -= step.Tu;
            unit.Energy -= step.Energy;
        }

        return taken;
    }

    /// <summary>Refills TU and returns a third of the starting TU as energy.</summary>
    public void EndTurn()
    {
        foreach (var unit in Units)
        {
            unit.Tu = unit.Type.Tu;
            unit.Energy = System.Math.Min(unit.Type.Energy, unit.Energy + unit.Type.Tu / 3);
        }
    }
}
