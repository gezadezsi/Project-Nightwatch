using System;
using System.Collections.Generic;
using System.Linq;

namespace Nightwatch.Core;

public sealed partial class Battle
{
    /// <summary>The grenade or other throwable in hand, right hand first.</summary>
    public Item? HeldThrowable(Unit unit) =>
        new[] { unit.Inventory.In(Slot.RightHand), unit.Inventory.In(Slot.LeftHand) }
            .FirstOrDefault(i => i?.Def.Throwable == true);

    public int PrimeCost(Unit unit) => unit.Type.Tu * Rules.PrimeTuPercent / 100;

    public int ThrowCost(Unit unit) => unit.Type.Tu * Rules.ThrowTuPercent / 100;

    /// <summary>
    /// Sets the fuse of the grenade in hand: 0 goes off at the end of this turn, 1 at the end of the next
    /// side's turn. It only goes off once it is on the ground.
    /// </summary>
    public bool Prime(Unit unit, int timer)
    {
        var item = HeldThrowable(unit);
        if (!unit.Active || item is null || !item.Def.Primed || !Usable(unit, item) || item.Timer >= 0 || unit.Tu < PrimeCost(unit)) return false;
        unit.Tu -= PrimeCost(unit);
        item.Timer = timer;
        return true;
    }

    /// <summary>How far this unit can throw this item, in tiles.</summary>
    public int ThrowRange(Unit unit, Item item) =>
        Math.Min(Rules.MaxThrow, unit.Type.Strength * Rules.ThrowPerStrength / Math.Max(1, item.Def.Weight));

    public bool CanThrow(Unit unit, Position target)
    {
        var item = HeldThrowable(unit);
        if (!unit.Active || item is null || !Map.Contains(target)) return false;

        var turns = Facings.Turns(unit.Facing, Facings.Towards(unit.Position, target, unit.Facing));
        double dx = target.X - unit.Position.X, dy = target.Y - unit.Position.Y;
        return unit.Tu >= ThrowCost(unit) + turns * Rules.TurnTu
            && Math.Sqrt(dx * dx + dy * dy) <= ThrowRange(unit, item);
    }

    /// <summary>Throws the item in hand towards a tile. It may stray, and walls in the way stop it.</summary>
    public IReadOnlyList<BattleEvent> Throw(Unit unit, Position target)
    {
        var events = new List<BattleEvent>();
        if (!CanThrow(unit, target)) return events;

        var item = HeldThrowable(unit)!;
        var facing = unit.Facing;
        TurnTo(unit, target);
        if (unit.Facing != facing) Emit(events, new Turned(unit, unit.Facing));
        unit.Tu -= ThrowCost(unit);

        var aim = Scatter(unit, target);
        var landed = Land(unit.Position, aim);
        unit.Inventory.Remove(item);
        AddToGround(landed, item);
        if (unit.Faction == Faction.Player) _ai.Notice(unit);
        Emit(events, new Thrown(unit, unit.Position, landed, item.Def.Id));
        React(unit, events);
        return events;
    }

    /// <summary>Less skilled throwers miss the tile by more, and more so at long range.</summary>
    private Position Scatter(Unit unit, Position target)
    {
        double dx = target.X - unit.Position.X, dy = target.Y - unit.Position.Y;
        var distance = Math.Sqrt(dx * dx + dy * dy);
        var miss = Math.Max(0, 1 - unit.Type.Throwing / 100.0) * distance * Rules.ThrowScatter;
        double Error() => (Random.Range(0, 1000) - Random.Range(0, 1000)) / 1000.0 * miss;

        return target with
        {
            X = Math.Clamp((int)Math.Round(target.X + Error()), 0, Map.Width - 1),
            Y = Math.Clamp((int)Math.Round(target.Y + Error()), 0, Map.Depth - 1),
        };
    }

    /// <summary>
    /// Follows the arc from thrower to target and returns where the item comes to rest: before the first
    /// wall or floor in the way, then down to the first floor below.
    /// </summary>
    internal Position Land(Position from, Position to)
    {
        double dx = to.X - from.X, dy = to.Y - from.Y, dz = to.Level - from.Level;
        var distance = Math.Sqrt(dx * dx + dy * dy);
        var peak = Math.Min(Rules.MaxArc, distance * Rules.ArcPerTile);
        var rest = from;
        var steps = (int)(distance * 8) + 1;

        for (int i = 1; i <= steps; i++)
        {
            var t = i / (double)steps;
            var z = from.Level + 0.7 + (dz - 0.6) * t + peak * 4 * t * (1 - t);
            var cell = new Position((int)Math.Floor(from.X + dx * t + 0.5), (int)Math.Floor(from.Y + dy * t + 0.5),
                (int)Math.Floor(Math.Max(0, z)));
            if (!Map.Contains(cell)) continue;
            if (Map[cell].Solid) break;
            // A floor stops the arc, whether it is coming up from below or down from above.
            if (cell.Level > rest.Level && Map[cell].HasFloor) break;
            if (cell.Level < rest.Level && Map[rest].HasFloor) break;
            rest = cell;
        }

        while (rest.Level > 0 && Map[rest].Id == "air") rest = rest with { Level = rest.Level - 1 };
        return rest;
    }

    /// <summary>Sets off every primed item whose fuse has run out, and counts the others down.</summary>
    private void BurnFuses(Unit actor, List<BattleEvent> events)
    {
        var primed = GroundItems.Where(g => g.Item.Timer >= 0).ToList();
        foreach (var (position, item) in primed)
        {
            if (item.Timer > 0)
            {
                item.Timer--;
                continue;
            }

            RemoveFromGround(position, item);
            Detonate(actor, position, item.Def, events);
        }
    }

    /// <summary>Blast damage falls with distance and does not pass walls or floors.</summary>
    private void Detonate(Unit actor, Position centre, ItemDef def, List<BattleEvent> events)
    {
        if (def.Kind == ItemKind.Smoke)
        {
            SpreadSmoke(centre);
            Emit(events, new Exploded(actor, centre, 0, []));
            return;
        }

        var radius = (def.Power - 1) / Rules.BlastFalloff;
        var reached = BlastTiles(centre, radius);
        var hits = new List<Hit>();

        foreach (var (tile, distance) in reached)
        {
            var power = def.Power - (int)Math.Round(distance) * Rules.BlastFalloff;
            if (power <= 0) continue;

            // The unconscious lie there too.
            foreach (var unit in Units.Where(u => u.Alive && u.Position == tile).ToList())
            {
                var damage = Hurt(unit, power, tile == centre ? BehindOf(unit) : centre, Rules.BlastDamage, actor);
                hits.Add(new Hit(unit, damage, !unit.Alive));
            }
        }

        Emit(events, new Exploded(actor, centre, radius, hits));

        // Walls break after the damage is dealt, so they still shield what stood behind them.
        foreach (var (tile, distance) in reached)
        {
            Damage(actor, tile, (def.Power - (int)Math.Round(distance) * Rules.BlastFalloff) * Rules.BlastTerrainPercent / 100, events);
            if (Random.Range(1, 100) <= Rules.FireChancePercent) Ignite(tile);
        }

        UpdateSight();
    }

    /// <summary>The tiles on the centre's level that a blast reaches, with their distance from it.</summary>
    private List<(Position Tile, double Distance)> BlastTiles(Position centre, int radius)
    {
        var result = new List<(Position, double)>();
        var from = Point.At(centre, 0.3);
        for (int x = centre.X - radius; x <= centre.X + radius; x++)
            for (int y = centre.Y - radius; y <= centre.Y + radius; y++)
            {
                var tile = new Position(x, y, centre.Level);
                double dx = x - centre.X, dy = y - centre.Y;
                var distance = Math.Sqrt(dx * dx + dy * dy);
                if (distance > radius || !Map.Contains(tile) || Map[tile].Id == "air") continue;
                if (distance == 0 || Sight.Trace(this, from, Point.At(tile, 0.3), distance, units: false, goal: tile).Obstacle == Obstacle.None)
                    result.Add((tile, distance));
            }

        return result;
    }

    private static Position BehindOf(Unit unit)
    {
        var (x, y) = unit.Facing.Offset();
        return unit.Position with { X = unit.Position.X - x, Y = unit.Position.Y - y };
    }

    /// <summary>Breaks the tile if the force is enough for what stands there.</summary>
    private void Damage(Unit actor, Position tile, int force, List<BattleEvent> events)
    {
        var terrain = Map[tile];
        if (terrain.BreaksTo is null || force < terrain.Armour) return;
        Map.Replace(tile, terrain.BreaksTo);
        _sightStamp++;
        Emit(events, new Destroyed(actor, tile, terrain.BreaksTo));
    }
}
