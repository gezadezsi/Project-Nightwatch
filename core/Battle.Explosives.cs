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

    /// <summary>What a throw would use: the one in hand, else one carried elsewhere, grenades before smoke and flares.</summary>
    public Item? ThrowableToUse(Unit unit) => HeldThrowable(unit)
        ?? unit.Inventory.Items.Select(p => p.Item).Where(i => i.Def.Throwable).OrderBy(i => i.Def.Kind).FirstOrDefault();

    /// <summary>The hand a carried item would be drawn into: its own if it is already in one, else an empty one.</summary>
    public Slot? HandFor(Unit unit, Item item)
    {
        if (unit.Inventory.Find(item)?.Slot is Slot.RightHand or Slot.LeftHand) return unit.Inventory.Find(item)!.Slot;
        if (unit.Inventory.In(Slot.RightHand) is null) return Slot.RightHand;
        return unit.Inventory.In(Slot.LeftHand) is null ? Slot.LeftHand : null;
    }

    private static bool NeedsPriming(Item item) => item.Def.Primed && item.Timer < 0;

    /// <summary>Drawing, priming and throwing in one go: the same TU as doing each by hand.</summary>
    public int QuickThrowCost(Unit unit, Item item) =>
        ThrowCost(unit)
        + (NeedsPriming(item) ? PrimeCost(unit) : 0)
        + (unit.Inventory.Find(item) is { } at && HandFor(unit, item) is { } hand ? Armory.Items.MoveCost(at.Slot, hand) : 0);

    public bool CanQuickThrow(Unit unit, Item item, Position target) =>
        unit.Active && !unit.Machine && item.Def.Throwable && unit.Inventory.Find(item) is not null
        && HandFor(unit, item) is not null && (!NeedsPriming(item) || Usable(unit, item))
        && Reaches(unit, item, target, QuickThrowCost(unit, item));

    /// <summary>Throws a carried item, drawing and priming it first if need be. A fresh fuse is set for this turn.</summary>
    public IReadOnlyList<BattleEvent> QuickThrow(Unit unit, Item item, Position target)
    {
        if (!CanQuickThrow(unit, item, target)) return [];
        var hand = HandFor(unit, item)!.Value;
        if (unit.Inventory.Find(item)!.Slot != hand) MoveItem(unit, item, hand);
        if (NeedsPriming(item))
        {
            unit.Tu -= PrimeCost(unit);
            item.Timer = 0;
        }

        return Release(unit, item, target);
    }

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
        return unit.Active && item is not null && Reaches(unit, item, target, ThrowCost(unit));
    }

    private bool Reaches(Unit unit, Item item, Position target, int cost)
    {
        if (!Map.Contains(target)) return false;

        var turns = Facings.Turns(unit.Facing, Facings.Towards(unit.Position, target, unit.Facing));
        double dx = target.X - unit.Position.X, dy = target.Y - unit.Position.Y;
        return unit.Tu >= cost + turns * Rules.TurnTu
            && Math.Sqrt(dx * dx + dy * dy) <= ThrowRange(unit, item);
    }

    /// <summary>Throws the item in hand towards a tile. It may stray, and walls in the way stop it.</summary>
    public IReadOnlyList<BattleEvent> Throw(Unit unit, Position target)
    {
        return CanThrow(unit, target) ? Release(unit, HeldThrowable(unit)!, target) : [];
    }

    private List<BattleEvent> Release(Unit unit, Item item, Position target)
    {
        var events = new List<BattleEvent>();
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

        var falloff = def.Falloff > 0 ? def.Falloff : Rules.BlastFalloff;
        var radius = (def.Power - 1) / falloff;
        var reached = BlastTiles(centre, radius);
        var hits = new List<Hit>();

        foreach (var (tile, distance) in reached)
        {
            var power = def.Power - (int)Math.Round(distance) * falloff;
            if (power <= 0) continue;

            // The unconscious lie there too.
            foreach (var unit in Units.Where(u => u.Alive && u.Position == tile).ToList())
            {
                // A stun charge knocks out whatever armour is worn; machines do not care.
                if (def.Stun)
                {
                    if (!unit.Machine) AddStun(unit, power * Rules.BlastDamage.Roll(Random) / 100, actor);
                    hits.Add(new Hit(unit, 0, false));
                    continue;
                }

                var damage = Hurt(unit, power, tile == centre ? BehindOf(unit) : centre, Rules.BlastDamage, actor);
                hits.Add(new Hit(unit, damage, !unit.Alive));
            }
        }

        Emit(events, new Exploded(actor, centre, radius, hits));

        // Walls break after the damage is dealt, so they still shield what stood behind them.
        foreach (var (tile, distance) in def.Stun ? [] : reached)
        {
            Damage(actor, tile, (def.Power - (int)Math.Round(distance) * falloff) * Rules.BlastTerrainPercent / 100, events);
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
                if (distance > radius || !Map.Contains(tile) || (Map[tile].Id == "air" && UnitAt(tile) is null)) continue;
                if (distance == 0 || Sight.Trace(this, from, Point.At(tile, 0.3), distance, units: false, goal: tile).Obstacle == Obstacle.None)
                    result.Add((tile, distance));
            }

        return result;
    }

    private static ItemDef Warhead(Weapon weapon) =>
        new(weapon.Id, ItemKind.Grenade, 0, 1, 1, Power: weapon.Power, Falloff: weapon.Falloff, Stun: weapon.Stun);

    /// <summary>Where an explosive shot goes off: at the one it hits, else just short of what stopped it.</summary>
    private Position BurstAt(Point from, TraceHit hit)
    {
        if (hit.Unit is { } struck) return struck.Position;

        double dx = hit.Point.X - from.X, dy = hit.Point.Y - from.Y, dz = hit.Point.Z - from.Z;
        var size = Math.Max(1e-6, Math.Sqrt(dx * dx + dy * dy + dz * dz));
        const double back = 0.2;
        var at = new Position(
            Math.Clamp((int)Math.Floor(hit.Point.X - dx / size * back + 0.5), 0, Map.Width - 1),
            Math.Clamp((int)Math.Floor(hit.Point.Y - dy / size * back + 0.5), 0, Map.Depth - 1),
            Math.Clamp((int)Math.Floor(hit.Point.Z - dz / size * back), 0, Map.Levels - 1));
        while (at.Level > 0 && Map[at].Id == "air" && UnitAt(at) is null) at = at with { Level = at.Level - 1 };
        return at;
    }

    /// <summary>
    /// The way a guided missile would take, round walls and through openings, or null if there is none
    /// within its range.
    /// </summary>
    public IReadOnlyList<Position>? Steer(Position from, Position to)
    {
        var came = new Dictionary<Position, Position>();
        var length = new Dictionary<Position, int> { [from] = 0 };
        var queue = new Queue<Position>();
        queue.Enqueue(from);
        bool Open(Position p) => Map.Contains(p) && !Map[p].Solid;

        while (queue.TryDequeue(out var at))
        {
            if (at == to)
            {
                var path = new List<Position> { to };
                while (path[^1] != from) path.Add(came[path[^1]]);
                path.Reverse();
                return path;
            }

            if (length[at] >= Rules.GuidedRange) continue;
            var next = new List<Position>();
            for (int dx = -1; dx <= 1; dx++)
                for (int dy = -1; dy <= 1; dy++)
                {
                    var side = at with { X = at.X + dx, Y = at.Y + dy };
                    if ((dx != 0 || dy != 0) && Open(side) && Open(at with { X = side.X }) && Open(at with { Y = side.Y })) next.Add(side);
                }

            foreach (var step in new[] { -1, 1 })
            {
                var other = at with { Level = at.Level + step };
                var upper = step == 1 ? other : at;
                if (Open(other) && !Map[upper].HasFloor) next.Add(other);
            }

            foreach (var p in next)
                if (length.TryAdd(p, length[at] + 1))
                {
                    came[p] = at;
                    queue.Enqueue(p);
                }
        }

        return null;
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
