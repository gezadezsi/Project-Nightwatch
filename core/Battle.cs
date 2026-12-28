using System;
using System.Collections.Generic;
using System.Linq;

namespace Nightwatch.Core;

/// <summary>Something that happened, for the game to show in order.</summary>
public abstract record BattleEvent(Unit Unit);

public sealed record Moved(Unit Unit, Position To, Facing Facing) : BattleEvent(Unit);

/// <summary>The state of one tactical battle.</summary>
public sealed class Battle
{
    public Battle(BattleMap map, IReadOnlyList<Unit> units, CombatRules rules, GameRandom? random = null)
    {
        Map = map;
        Units = units;
        Rules = rules;
        Random = random ?? new GameRandom(1);
    }

    public BattleMap Map { get; }
    public IReadOnlyList<Unit> Units { get; }
    public CombatRules Rules { get; }
    public GameRandom Random { get; }
    public int Turn { get; private set; } = 1;

    /// <summary>Random recruits on the player spawns and random aliens on some of the alien spawns.</summary>
    public static Battle Start(BattleMap map, UnitRoster roster, CombatRules rules, int aliens, ulong seed)
    {
        var random = new GameRandom(seed);
        var units = map.Spawns.Select((p, i) => new Unit(i + 1, roster.Recruit.Roll(random), p)).ToList();

        var free = map.AlienSpawns.ToList();
        for (int i = 0; i < aliens && free.Count > 0; i++)
        {
            var at = free[random.Range(0, free.Count - 1)];
            free.Remove(at);
            var type = roster.Aliens[random.Range(0, roster.Aliens.Count - 1)];
            units.Add(new Unit(units.Count + 1, type, at, Faction.Alien));
        }

        return new Battle(map, units, rules, random);
    }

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

    /// <summary>Moves as far towards the goal as TU and energy allow. A kneeling unit stands up first.</summary>
    public IReadOnlyList<BattleEvent> Move(Unit unit, Position goal)
    {
        var events = new List<BattleEvent>();
        var path = PlanMove(unit, goal);
        if (path is null || (unit.Kneeling && !ToggleKneel(unit))) return events;

        foreach (var step in path.Take(Affordable(unit, path)))
        {
            unit.Facing = Facings.Towards(unit.Position, step.To, unit.Facing);
            unit.Position = step.To;
            unit.Tu -= step.Tu;
            unit.Energy -= step.Energy;
            events.Add(new Moved(unit, step.To, unit.Facing));
        }

        return events;
    }

    /// <summary>Kneels or stands up. False if the unit lacks the TU.</summary>
    public bool ToggleKneel(Unit unit)
    {
        var cost = unit.Kneeling ? Rules.StandTu : Rules.KneelTu;
        if (unit.Tu < cost) return false;
        unit.Tu -= cost;
        unit.Kneeling = !unit.Kneeling;
        return true;
    }

    /// <summary>Turns towards a tile, as far as the TU allow.</summary>
    public void TurnTo(Unit unit, Position target)
    {
        var wanted = Facings.Towards(unit.Position, target, unit.Facing);
        while (unit.Facing != wanted && unit.Tu >= Rules.TurnTu)
        {
            var clockwise = ((int)wanted - (int)unit.Facing + 8) % 8 <= 4;
            unit.Facing = (Facing)(((int)unit.Facing + (clockwise ? 1 : 7)) % 8);
            unit.Tu -= Rules.TurnTu;
        }
    }

    /// <summary>Ends the player's turn. The aliens then act and the player's next turn starts.</summary>
    public IReadOnlyList<BattleEvent> EndTurn()
    {
        var events = new List<BattleEvent>();
        Refill(Faction.Alien);
        Refill(Faction.Player);
        Turn++;
        return events;
    }

    /// <summary>Refills TU and returns a third of the starting TU as energy.</summary>
    private void Refill(Faction faction)
    {
        foreach (var unit in Units.Where(u => u.Faction == faction))
        {
            unit.Tu = unit.Type.Tu;
            unit.Energy = Math.Min(unit.Type.Energy, unit.Energy + unit.Type.Tu / 3);
        }
    }
}
