using System;
using System.Collections.Generic;
using System.Linq;

namespace Nightwatch.Core;

/// <summary>
/// Alien behaviour: get out of fire, throw at soldiers who bunch up, shoot what it sees and duck out of
/// sight, else walk to where a soldier was last seen or heard, else patrol. The hurt hold back.
/// It only uses what the aliens have seen or heard.
/// </summary>
internal sealed class AlienAi(Battle battle)
{
    private readonly Dictionary<int, Position> _known = new();
    private readonly Dictionary<int, Position> _patrol = new();

    /// <summary>What the aliens know and where they are heading, for saving.</summary>
    public Dictionary<int, Position> Known => _known;
    public Dictionary<int, Position> Patrols => _patrol;

    /// <summary>Records where a soldier was seen or heard.</summary>
    public void Notice(Unit soldier) => _known[soldier.Number] = soldier.Position;

    public void Act(Unit alien, List<BattleEvent> events)
    {
        MindAttack(alien, events);

        // The limit only guards against a loop that makes no progress.
        for (int action = 0; action < 60 && alien.Active; action++)
        {
            if (battle.AmmoOf(alien) == 0) battle.Reload(alien);

            if (battle.Burning(alien.Position) && LeaveFire(alien, events)) continue;

            var hurt = alien.Health * 100 <= alien.Type.Health * battle.Rules.AiRetreatHealthPercent
                && battle.Turn < battle.Rules.AiHuntTurn;
            var seen = Seen(alien);
            if (alien.Type.Melee > 0)
            {
                if (!Charge(alien, seen, events)) break;
                continue;
            }

            if (seen.Count > 0)
            {
                if (ThrowGrenade(alien, seen, events)) continue;
                // Close in from far away first, then shoot with the TU kept back.
                if (!hurt && Distance(alien.Position, seen[0].Position) > battle.Rules.AiEngageRange && Advance(alien, events)) continue;
                if (ShootAt(alien, seen[0], events)) continue;
                TakeCover(alien, seen, events);
                break;
            }

            if (hurt || !Advance(alien, events)) break;
        }

        FaceThreat(alien, events);
    }

    /// <summary>A leader reaches for the weakest mind among the soldiers the aliens know of, once a turn.</summary>
    private void MindAttack(Unit alien, List<BattleEvent> events)
    {
        if (alien.Type.PsiSkill <= 0 || !alien.Active) return;
        var target = battle.Units.Where(u => u.Faction == Faction.Player && battle.CanPsi(alien, u) && _known.ContainsKey(u.Number))
            .OrderBy(u => u.Type.PsiStrength + u.Type.PsiSkill / 5)
            .FirstOrDefault();
        if (target is null) return;

        var kind = target.Morale <= 60 ? PsiAttackKind.Control : PsiAttackKind.Panic;
        events.AddRange(battle.PsiAttack(alien, target, kind));
    }

    /// <summary>Whom this alien sees: soldiers first, nearest first.</summary>
    private List<Unit> Seen(Unit alien)
    {
        var seen = battle.Units.Where(u => Battle.Hostile(alien, u) && Sight.CanSee(battle, alien, u)).ToList();
        foreach (var victim in seen) Notice(victim);
        // Armed soldiers come first, civilians when there are none.
        return seen.OrderBy(u => u.Faction == Faction.Civilian).ThenBy(u => Distance(alien.Position, u.Position)).ToList();
    }

    /// <summary>Claws first: strike whoever is in reach, else run at them.</summary>
    private bool Charge(Unit alien, List<Unit> seen, List<BattleEvent> events)
    {
        var prey = battle.Units.FirstOrDefault(u => u.Faction != alien.Faction && u.Active
            && u.Position.Level == alien.Position.Level && Distance(alien.Position, u.Position) == 1);
        if (prey is null) return Advance(alien, events, reserve: false);

        Notice(prey);
        var struck = battle.Strike(alien, prey);
        events.AddRange(struck);
        return struck.Count > 0;
    }

    /// <summary>Throws at a bunch of soldiers, if no alien stands near them.</summary>
    private bool ThrowGrenade(Unit alien, List<Unit> seen, List<BattleEvent> events)
    {
        var rules = battle.Rules;
        if (battle.Turn < rules.AiGrenadeTurn) return false;
        var grenade = alien.Inventory.Items.Select(p => p.Item).FirstOrDefault(i => i.Def.Kind == ItemKind.Grenade);
        if (grenade is null) return false;

        var radius = (grenade.Def.Power - 1) / rules.BlastFalloff;
        foreach (var soldier in seen)
        {
            var at = soldier.Position;
            var bunch = seen.Count(u => u.Faction == Faction.Player && Distance(u.Position, at) <= rules.AiClusterRange);
            if (bunch < rules.AiClusterSize
                || battle.Units.Any(u => u.Faction == Faction.Alien && u.Active && Distance(u.Position, at) <= radius)
                || Distance(alien.Position, at) > battle.ThrowRange(alien, grenade)
                || Distance(battle.Land(alien.Position, at), at) > 1)
                continue;

            // Enough TU to draw, prime, turn and throw, or the grenade stays where it is.
            var turns = Facings.Turns(alien.Facing, Facings.Towards(alien.Position, at, alien.Facing));
            var needed = rules.AiDrawTu + battle.PrimeCost(alien) + battle.ThrowCost(alien) + turns * rules.TurnTu;
            if (alien.Tu < needed) return false;
            if (battle.HeldThrowable(alien) != grenade && !battle.MoveItem(alien, grenade, Slot.LeftHand)) return false;
            if (grenade.Timer < 0 && !battle.Prime(alien, 0)) return false;

            var thrown = battle.Throw(alien, at);
            events.AddRange(thrown);
            return thrown.Count > 0;
        }

        return false;
    }

    private bool LeaveFire(Unit alien, List<BattleEvent> events) =>
        MoveToNearest(alien, events, tile => !battle.Burning(tile));

    /// <summary>Ducks behind something after shooting.</summary>
    private void TakeCover(Unit alien, List<Unit> seen, List<BattleEvent> events)
    {
        bool Hidden(Position tile) => !battle.Burning(tile) && seen.All(soldier =>
        {
            var eye = Point.At(soldier.Position, Sight.EyeOf(battle.Rules, soldier));
            return Sight.Trace(battle, eye, Point.At(tile, 0.5), 100, soldier, units: false, goal: tile, sight: true)
                .Obstacle is Obstacle.Wall or Obstacle.Floor or Obstacle.Smoke;
        });

        if (!Hidden(alien.Position)) MoveToNearest(alien, events, Hidden);
    }

    /// <summary>Goes to the cheapest tile nearby that fits and can be reached this turn.</summary>
    private bool MoveToNearest(Unit alien, List<BattleEvent> events, Func<Position, bool> fits)
    {
        var range = battle.Rules.AiCoverRange;
        var here = alien.Position;
        var reach = Pathfinder.Reach(battle, alien, here, alien.Tu);
        var best = reach.Keys
            .Where(t => t != here && Math.Abs(t.X - here.X) <= range && Math.Abs(t.Y - here.Y) <= range)
            .OrderBy(t => reach[t]).ThenBy(t => t.Level).ThenBy(t => t.Y).ThenBy(t => t.X)
            .Where(fits)
            .Select(t => (Position?)t)
            .FirstOrDefault();
        if (best is not { } goal) return false;

        var moved = battle.Move(alien, goal);
        events.AddRange(moved);
        return moved.Count > 0;
    }

    /// <summary>Ends the turn looking towards the nearest soldier it knows of.</summary>
    private void FaceThreat(Unit alien, List<BattleEvent> events)
    {
        if (!alien.Active || _known.Count == 0) return;
        events.AddRange(battle.Face(alien, _known.Values.OrderBy(p => Distance(alien.Position, p)).First()));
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
    private bool Advance(Unit alien, List<BattleEvent> events, bool reserve = true)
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
        var kept = reserve && battle.WeaponOf(alien)?.Snap is { } snap ? Shooting.Cost(alien, snap) : 0;
        var step = path[0];
        if (alien.Tu - step.Tu < kept || alien.Energy < step.Energy) return false;

        var moved = battle.Move(alien, step.To);
        events.AddRange(moved);
        return moved.Count > 0;
    }

    /// <summary>A path to the tile, or to the free tile closest to it.</summary>
    private IReadOnlyList<Step>? PathNear(Unit alien, Position goal)
    {
        // Under a soldier who hangs in the air.
        if (!battle.Map.Walkable(goal)) goal = goal with { Level = 0 };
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
