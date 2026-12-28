using System;
using System.Collections.Generic;
using System.Linq;

namespace Nightwatch.Core;

/// <summary>
/// Simple alien behaviour: shoot what it sees, else walk to where a soldier was last seen or heard,
/// else patrol. It only uses what the aliens have seen or heard.
/// </summary>
internal sealed class AlienAi(Battle battle)
{
    private readonly Dictionary<int, Position> _known = new();
    private readonly Dictionary<int, Position> _patrol = new();

    /// <summary>Records where a soldier was seen or heard.</summary>
    public void Notice(Unit soldier) => _known[soldier.Number] = soldier.Position;

    public void Act(Unit alien, List<BattleEvent> events)
    {
        // The limit only guards against a loop that makes no progress.
        for (int action = 0; action < 60 && alien.Active; action++)
        {
            if (battle.AmmoOf(alien) == 0) battle.Reload(alien);

            if (Target(alien) is { } target)
            {
                // Close in from far away first, then shoot with the TU kept back.
                if (Distance(alien.Position, target.Position) > battle.Rules.AiEngageRange && Advance(alien, events)) continue;
                if (!ShootAt(alien, target, events)) return;
            }
            else if (!Advance(alien, events))
            {
                return;
            }
        }
    }

    private Unit? Target(Unit alien)
    {
        var seen = battle.Units.Where(u => u.Faction == Faction.Player && Sight.CanSee(battle, alien, u)).ToList();
        foreach (var soldier in seen) Notice(soldier);
        return seen.OrderBy(u => Distance(alien.Position, u.Position)).FirstOrDefault();
    }

    private bool ShootAt(Unit alien, Unit target, List<BattleEvent> events)
    {
        var distance = Distance(alien.Position, target.Position);
        // Spray when close, take care when far, and otherwise snap.
        FireModeKind[] wanted = distance <= battle.Rules.AiAutoRange
            ? [FireModeKind.Auto, FireModeKind.Snap]
            : distance >= battle.Rules.AiAimedRange
                ? [FireModeKind.Aimed, FireModeKind.Snap]
                : [FireModeKind.Snap];

        foreach (var mode in wanted)
        {
            if (!battle.CanFire(alien, target.Position, mode)) continue;
            events.AddRange(battle.Fire(alien, target, mode));
            return true;
        }

        return false;
    }

    /// <summary>One step towards something of interest. False when the alien is done.</summary>
    private bool Advance(Unit alien, List<BattleEvent> events)
    {
        // After a long battle the aliens go looking, so it always ends.
        if (battle.Turn >= battle.Rules.AiHuntTurn && _known.Count == 0)
            foreach (var soldier in battle.Units.Where(u => u.Faction == Faction.Player && u.Alive))
                Notice(soldier);

        foreach (var (number, at) in _known.ToList())
            if (Distance(alien.Position, at) <= 1)
            {
                events.AddRange(battle.Face(alien, at));
                _known.Remove(number);
            }

        var interests = _known.Values.OrderBy(p => Distance(alien.Position, p)).ToList();
        var path = interests.Select(p => PathNear(alien, p)).FirstOrDefault(p => p is not null) ?? Patrol(alien);
        if (path is null) return false;

        // Keep enough TU for a reaction shot.
        var reserve = battle.WeaponOf(alien)?.Snap is { } snap ? Shooting.Cost(alien, snap) : 0;
        var step = path[0];
        if (alien.Tu - step.Tu < reserve || alien.Energy < step.Energy) return false;

        var moved = battle.Move(alien, step.To);
        events.AddRange(moved);
        return moved.Count > 0;
    }

    /// <summary>A path to the tile, or to the free tile closest to it.</summary>
    private IReadOnlyList<Step>? PathNear(Unit alien, Position goal)
    {
        for (int ring = 0; ring <= 2; ring++)
            for (int dx = -ring; dx <= ring; dx++)
                for (int dy = -ring; dy <= ring; dy++)
                    if (battle.PlanMove(alien, goal with { X = goal.X + dx, Y = goal.Y + dy }) is { } path)
                        return path;
        return null;
    }

    private IReadOnlyList<Step>? Patrol(Unit alien)
    {
        if (_patrol.TryGetValue(alien.Number, out var goal) && battle.PlanMove(alien, goal) is { } current)
            return current;

        var map = battle.Map;
        for (int attempt = 0; attempt < 20; attempt++)
        {
            goal = new Position(battle.Random.Range(0, map.Width - 1), battle.Random.Range(0, map.Depth - 1),
                battle.Random.Range(0, map.Levels - 1));
            if (battle.PlanMove(alien, goal) is not { } path) continue;
            _patrol[alien.Number] = goal;
            return path;
        }

        return null;
    }

    private static int Distance(Position a, Position b) => Math.Max(Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y)) + Math.Abs(a.Level - b.Level);
}
