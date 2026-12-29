using System;
using System.Collections.Generic;
using System.Linq;

namespace Nightwatch.Core;

/// <summary>The motion scanner and the mind probe.</summary>
public sealed partial class Battle
{
    private readonly HashSet<int> _moved = new();

    public int ScanCost(Unit unit) => unit.Type.Tu * Rules.ScannerTuPercent / 100;

    public bool CanScan(Unit unit) => unit.Active && Held(unit, ItemKind.Scanner) is not null && unit.Tu >= ScanCost(unit);

    /// <summary>Where the aliens nearby that have moved since the last turn are now. Walls hide nothing from it.</summary>
    public IReadOnlyList<Position>? Scan(Unit unit)
    {
        if (!CanScan(unit)) return null;
        unit.Tu -= ScanCost(unit);
        return Units.Where(u => u.Faction == Faction.Alien && u.Active && _moved.Contains(u.Number)
                && Math.Max(Math.Abs(u.Position.X - unit.Position.X), Math.Abs(u.Position.Y - unit.Position.Y)) <= Rules.ScannerRange)
            .Select(u => u.Position).ToList();
    }

    public int ProbeCost(Unit unit) => unit.Type.Tu * Rules.ProbeTuPercent / 100;

    /// <summary>Reads an alien the squad can see. True if its condition may now be shown.</summary>
    public bool Probe(Unit unit, Unit target)
    {
        if (!unit.Active || Held(unit, ItemKind.Probe) is not { } probe || !Usable(unit, probe) || unit.Tu < ProbeCost(unit)
            || target.Faction != Faction.Alien || !target.Active || !_seenAliens.Contains(target.Number))
            return false;

        unit.Tu -= ProbeCost(unit);
        return true;
    }
}
