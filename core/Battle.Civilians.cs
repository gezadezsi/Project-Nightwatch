using System;
using System.Collections.Generic;
using System.Linq;

namespace Nightwatch.Core;

public sealed partial class Battle
{
    /// <summary>Soldiers and civilians are on one side, the aliens on the other.</summary>
    public static bool Hostile(Unit a, Unit b) => (a.Faction == Faction.Alien) != (b.Faction == Faction.Alien);

    /// <summary>Civilians run from aliens that come near and otherwise drift about.</summary>
    private void CivilianTurn(List<BattleEvent> events)
    {
        Refill(Faction.Civilian);
        Recover(Faction.Civilian, events);
        foreach (var civilian in Units.Where(u => u.Faction == Faction.Civilian && u.Active).ToList())
        {
            if (Winner is not null || !civilian.Active) continue;

            var threats = Units.Where(u => u.Faction == Faction.Alien && u.Active
                && Math.Max(Math.Abs(u.Position.X - civilian.Position.X), Math.Abs(u.Position.Y - civilian.Position.Y)) <= Rules.CivilianFearRange)
                .Select(u => u.Position).ToList();
            if (threats.Count == 0 && Random.Range(1, 100) > Rules.CivilianWanderPercent) continue;

            var reach = Pathfinder.Reach(this, civilian, civilian.Position, civilian.Tu).Keys
                .OrderBy(p => p.Level).ThenBy(p => p.Y).ThenBy(p => p.X).ToList();
            var goal = threats.Count > 0
                // As far from the nearest alien as this turn allows.
                ? reach.OrderByDescending(p => threats.Min(t => (p.X - t.X) * (p.X - t.X) + (p.Y - t.Y) * (p.Y - t.Y))).First()
                : reach[Random.Range(0, reach.Count - 1)];
            if (goal != civilian.Position) events.AddRange(Move(civilian, goal));
        }
    }
}
