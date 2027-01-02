using System;
using System.Collections.Generic;
using System.Linq;

namespace Nightwatch.Core;

/// <summary>Something that happened, for the game to show in order.</summary>
public abstract record BattleEvent(Unit Unit)
{
    /// <summary>Numbers of the aliens the player could see once this had happened.</summary>
    public IReadOnlySet<int> SeenAliens { get; internal set; } = new HashSet<int>();

    /// <summary>Numbers of the units dead or out cold once this had happened. A whole turn is decided before
    /// it is shown, so the units themselves already tell how it ended.</summary>
    public IReadOnlySet<int> Down { get; internal set; } = new HashSet<int>();

    /// <summary>The tiles the player could see once this had happened.</summary>
    public IReadOnlySet<Position> VisibleTiles { get; internal set; } = new HashSet<Position>();
}

public sealed record Moved(Unit Unit, Position To, Facing Facing) : BattleEvent(Unit);

/// <summary>One bullet. Hit is the unit it struck, if any, and Damage the health it took.</summary>
public sealed record Fired(Unit Unit, Point From, Point To, Unit? Hit, int Damage, bool Killed) : BattleEvent(Unit);

/// <summary>A blast and what it did to the units it reached.</summary>
public sealed record Exploded(Unit Unit, Position At, int Radius, IReadOnlyList<Hit> Hits) : BattleEvent(Unit);

public sealed record Hit(Unit Unit, int Damage, bool Killed);

public sealed record Thrown(Unit Unit, Position From, Position To, string Item) : BattleEvent(Unit);

public sealed record Destroyed(Unit Unit, Position At, string Terrain) : BattleEvent(Unit);

public sealed record Burned(Unit Unit, int Damage, bool Killed) : BattleEvent(Unit);

public sealed record Bled(Unit Unit, int Damage, bool Killed) : BattleEvent(Unit);

public sealed record Panicked(Unit Unit, PanicKind Kind) : BattleEvent(Unit);

public sealed record Stunned(Unit Unit, Unit Target, int Stun, bool Out) : BattleEvent(Unit);

public sealed record Struck(Unit Unit, Unit Target, int Damage, bool Killed) : BattleEvent(Unit);

public sealed record Turned(Unit Unit, Facing Facing) : BattleEvent(Unit);

/// <summary>The state of one tactical battle.</summary>
public sealed partial class Battle
{
    public Battle(BattleMap map, IReadOnlyList<Unit> units, CombatRules rules,
        Armory armory, GameRandom? random = null, IReadOnlyDictionary<string, int>? supply = null)
    {
        Armory = armory;
        _ai = new AlienAi(this);
        Map = map;
        Units = units;
        Rules = rules;
        Random = random ?? new GameRandom(1);
        foreach (var (id, count) in supply ?? armory.Items.Supply)
            for (int i = 0; i < count; i++)
            {
                var item = armory.Items.Create(id);
                if (item.Def.Kind == ItemKind.Weapon) item.Rounds = armory.Weapons[id].Ammo;
                _supply.Add(item);
            }
        foreach (var unit in units)
        {
            if (unit.Inventory.Items.Count == 0) Issue(unit);
            unit.Tu = unit.Active ? unit.MaxTu : 0;
        }

        UpdateSight();
    }

    private readonly AlienAi _ai;

    /// <summary>Items the soldiers cannot use yet, for want of research.</summary>
    public IReadOnlySet<string> Locked { get; set; } = new HashSet<string>();

    /// <summary>The terrain definitions a generated map was built with.</summary>
    public string? TerrainJson { get; private set; }

    /// <summary>The id of the alien craft on a generated map.</summary>
    public string? Craft { get; private set; }

    public bool Usable(Unit unit, Item item) => Usable(unit, item.Def.Id);

    private bool Usable(Unit unit, string? id) => unit.Faction != Faction.Player || id is null || !Locked.Contains(id);
    private readonly HashSet<Position> _explored = new();
    private HashSet<Position> _visible = new();
    private HashSet<int> _seenAliens = new();

    /// <summary>Tiles a soldier can see now.</summary>
    public IReadOnlySet<Position> VisibleTiles => _visible;

    /// <summary>Tiles that have been seen at some point.</summary>
    public IReadOnlySet<Position> ExploredTiles => _explored;

    /// <summary>Numbers of the aliens a soldier can see now.</summary>
    public IReadOnlySet<int> SeenAliens => _seenAliens;

    private readonly Dictionary<int, (Position At, Facing Facing, bool Kneeling, int Stamp, HashSet<Position> Tiles)> _views = new();

    /// <summary>Counts changes to anything that affects which tiles can be seen.</summary>
    private int _sightStamp;

    /// <summary>The tiles one soldier sees. Worked out again only when something has changed.</summary>
    private HashSet<Position> TilesSeenBy(Unit soldier)
    {
        if (_views.TryGetValue(soldier.Number, out var view) && view.At == soldier.Position && view.Facing == soldier.Facing
            && view.Kneeling == soldier.Kneeling && view.Stamp == _sightStamp)
            return view.Tiles;

        var tiles = new HashSet<Position>();
        for (int level = 0; level < Map.Levels; level++)
            for (int y = 0; y < Map.Depth; y++)
                for (int x = 0; x < Map.Width; x++)
                {
                    var tile = new Position(x, y, level);
                    if (Map[tile].Id != "air" && Sight.CanSeeTile(this, soldier, tile)) tiles.Add(tile);
                }

        _views[soldier.Number] = (soldier.Position, soldier.Facing, soldier.Kneeling, _sightStamp, tiles);
        return tiles;
    }

    /// <summary>Recomputes what the player can see.</summary>
    private void UpdateSight()
    {
        // New sets each time, so events keep their own picture.
        var visible = new HashSet<Position>();
        var soldiers = Units.Where(u => u.Active && u.Faction == Faction.Player).ToList();
        foreach (var soldier in soldiers) visible.UnionWith(TilesSeenBy(soldier));

        _visible = visible;
        _explored.UnionWith(visible);
        _seenAliens = Units
            .Where(a => a.Faction == Faction.Alien && soldiers.Any(s => Sight.CanSee(this, s, a)))
            .Select(a => a.Number)
            .ToHashSet();
    }

    private void Emit(List<BattleEvent> events, BattleEvent e)
    {
        UpdateSight();
        e.SeenAliens = _seenAliens;
        e.VisibleTiles = _visible;
        e.Down = Units.Where(u => !u.Active).Select(u => u.Number).ToHashSet();
        events.Add(e);
    }

    public BattleMap Map { get; }
    public IReadOnlyList<Unit> Units { get; }
    public CombatRules Rules { get; }
    public Armory Armory { get; }

    /// <summary>Narrows the firearm damage roll. Off means the original harsh values.</summary>
    public bool Eased { get; set; }
    public GameRandom Random { get; }
    public int Turn { get; private set; } = 1;

    /// <summary>The squad gave up and left.</summary>
    public bool Aborted { get; private set; }

    /// <summary>The kind of generated mission, or null on a fixed map.</summary>
    public string? Mission { get; internal set; }

    public void Abort() => Aborted = true;

    /// <summary>The faction left standing, or null while the battle goes on.</summary>
    public Faction? Winner =>
        Aborted ? Faction.Alien
        : !Units.Any(u => u.Active && u.Faction == Faction.Player) ? Faction.Alien
        : !Units.Any(u => u.Active && u.Faction == Faction.Alien) ? Faction.Player
        : null;

    /// <summary>Random recruits on the player spawns and random aliens on some of the alien spawns.</summary>
    public static Battle Start(BattleMap map, UnitRoster roster, CombatRules rules,
        Armory armory, int aliens, ulong seed)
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

        return new Battle(map, units, rules, armory, random);
    }

    public Unit? UnitAt(Position position) => Units.FirstOrDefault(u => u.Active && u.Position == position);

    public bool IsFree(Position position, bool flies = false) => Map.Passable(position, flies) && UnitAt(position) is null;

    public IReadOnlyList<Step>? PlanMove(Unit unit, Position goal) => Pathfinder.Find(this, unit, unit.Position, goal);

    /// <summary>How many steps of the path the unit can pay for.</summary>
    public static int Affordable(Unit unit, IReadOnlyList<Step> path)
    {
        int tu = 0, energy = 0, count = 0;
        foreach (var step in path)
        {
            tu += step.Tu;
            energy += unit.Machine ? 0 : step.Energy;
            if (tu > unit.Tu || energy > unit.Energy) break;
            count++;
        }

        return count;
    }

    /// <summary>Moves as far towards the goal as TU and energy allow. A kneeling unit stands up first.
    /// A soldier stops when an alien comes into sight.</summary>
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
            unit.Energy -= unit.Machine ? 0 : step.Energy;
            _moved.Add(unit.Number);
            var before = _seenAliens;
            Emit(events, new Moved(unit, step.To, unit.Facing));
            React(unit, events);
            if (!unit.Active) break;
            if (unit.Faction == Faction.Player && !_seenAliens.IsSubsetOf(before)) break;
        }

        return events;
    }

    /// <summary>Kneels or stands up, and lets enemies react. False if the unit lacks the TU.</summary>
    public IReadOnlyList<BattleEvent> Kneel(Unit unit)
    {
        var events = new List<BattleEvent>();
        if (ToggleKneel(unit)) React(unit, events);
        return events;
    }

    /// <summary>Turns towards a tile and lets enemies react.</summary>
    public IReadOnlyList<BattleEvent> Face(Unit unit, Position target)
    {
        var events = new List<BattleEvent>();
        var facing = unit.Facing;
        TurnTo(unit, target);
        if (unit.Facing == facing) return events;

        Emit(events, new Turned(unit, unit.Facing));
        React(unit, events);
        return events;
    }

    /// <summary>Kneels or stands up. False if the unit lacks the TU.</summary>
    public bool ToggleKneel(Unit unit)
    {
        var cost = unit.Kneeling ? Rules.StandTu : Rules.KneelTu;
        if (unit.Machine || unit.Tu < cost) return false;
        unit.Tu -= cost;
        unit.Kneeling = !unit.Kneeling;
        UpdateSight();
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
            UpdateSight();
        }
    }

    /// <summary>TU to turn towards the target and fire, or null if the weapon lacks that mode.</summary>
    public int? FireCost(Unit unit, Position target, FireModeKind kind)
    {
        var mode = WeaponOf(unit) is { } weapon ? Shooting.ModeOf(weapon, kind) : null;
        if (mode is null) return null;
        var turns = Facings.Turns(unit.Facing, Facings.Towards(unit.Position, target, unit.Facing));
        return turns * Rules.TurnTu + Shooting.Cost(unit, mode);
    }

    public bool CanFire(Unit unit, Position target, FireModeKind kind) =>
        unit.Active && ReadyWeapon(unit) is { } held && Usable(unit, held) && Usable(unit, held.Def.Clip) && AmmoOf(unit) > 0
        && FireCost(unit, target, kind) is { } cost && unit.Tu >= cost
        && (!Armory.Weapons[held.Def.Id].Guided || Steer(unit.Position, target) is not null);

    public bool OneHanded(Unit unit) =>
        WeaponOf(unit) is { TwoHanded: true }
        && unit.Inventory.In(Slot.RightHand) is not null && unit.Inventory.In(Slot.LeftHand) is not null;

    /// <summary>Accuracy of the weapon in hand in this mode, or null if it lacks the mode.</summary>
    public double? AccuracyOf(Unit unit, FireModeKind kind) =>
        WeaponOf(unit) is { } weapon && Shooting.ModeOf(weapon, kind) is { } mode
            ? Shooting.Accuracy(Rules, unit, mode, OneHanded(unit))
            : null;

    /// <summary>Fires at a unit, turning towards it first. Nothing happens without the TU or ammunition.</summary>
    public IReadOnlyList<BattleEvent> Fire(Unit shooter, Unit target, FireModeKind kind)
    {
        var events = new List<BattleEvent>();
        if (!target.Active || target == shooter || !CanFire(shooter, target.Position, kind)) return events;

        var facing = shooter.Facing;
        TurnTo(shooter, target.Position);
        if (shooter.Facing != facing) Emit(events, new Turned(shooter, shooter.Facing));
        Shoot(shooter, target, kind, events);
        React(shooter, events);
        return events;
    }

    private void Shoot(Unit shooter, Unit target, FireModeKind kind, List<BattleEvent> events)
    {
        var item = ReadyWeapon(shooter)!;
        var weapon = Armory.Weapons[item.Def.Id];
        var mode = Shooting.ModeOf(weapon, kind)!;
        shooter.Tu -= Shooting.Cost(shooter, mode);
        // The aliens hear a soldier shoot.
        if (shooter.Faction == Faction.Player) _ai.Notice(shooter);
        var bullets = kind == FireModeKind.Auto ? Rules.AutoShots : 1;
        var aim = Point.At(target.Position, Sight.HeightOf(Rules, target) / 2);

        for (int i = 0; i < bullets && item.Rounds > 0 && shooter.Active; i++)
            FireBullet(shooter, item, mode, aim, events);
    }

    private void FireBullet(Unit shooter, Item item, FireMode mode, Point aim, List<BattleEvent> events)
    {
        var weapon = Armory.Weapons[item.Def.Id];
        if (!weapon.Unlimited) item.Rounds--;
        var from = Point.At(shooter.Position, Sight.EyeOf(Rules, shooter));
        if (weapon.Guided)
        {
            // A guided missile finds its own way, so it needs no aim.
            var goal = new Position((int)Math.Round(aim.X), (int)Math.Round(aim.Y), (int)Math.Floor(aim.Z));
            Emit(events, new Fired(shooter, from, aim, null, 0, false));
            Detonate(shooter, goal, Warhead(weapon), events);
            return;
        }

        var heading = Shooting.Stray(Rules, Shooting.Accuracy(Rules, shooter, mode, OneHanded(shooter)), from, aim, Random);
        var hit = Sight.Trace(this, from, heading, Rules.ShotRange, shooter);
        if (weapon.Explosive)
        {
            Emit(events, new Fired(shooter, from, hit.Point, null, 0, false));
            Detonate(shooter, BurstAt(from, hit), Warhead(weapon), events);
            return;
        }

        var damage = hit.Unit is null ? 0 : Hurt(hit.Unit, weapon.Power, shooter.Position, Eased ? Rules.EasedDamage : Rules.Damage, shooter);
        Emit(events, new Fired(shooter, from, hit.Point, hit.Unit, damage, hit.Unit is { Alive: false }));
        if (hit.Obstacle == Obstacle.Wall)
        {
            var wall = new Position((int)Math.Floor(hit.Point.X + 0.5), (int)Math.Floor(hit.Point.Y + 0.5), (int)Math.Floor(hit.Point.Z));
            Damage(shooter, wall, weapon.Power * Rules.BulletTerrainPercent.Roll(Random) / 100, events);
        }
    }

    private int Hurt(Unit target, int power, Position from, Range roll, Unit? by, bool melee = false)
    {
        var was = target.Active;
        var impact = power * roll.Roll(Random) / 100;
        var side = Shooting.SideHit(target, from);
        var armour = side switch
        {
            ArmourSide.Front => target.Armour.Front,
            ArmourSide.Sides => target.Armour.Sides,
            _ => target.Armour.Rear,
        };

        var loss = Math.Max(0, impact - armour);
        // Claws and teeth find the joints: a little of a melee blow gets through any suit.
        if (melee && target.Armour.MeleeThroughPercent > 0)
            loss = Math.Max(loss, Math.Max(1, impact * Random.Range(1, target.Armour.MeleeThroughPercent) / 100));
        // Armour wears down by a tenth of the health lost, rounded up.
        var left = Math.Max(0, armour - (loss + 9) / 10);
        target.Armour = side switch
        {
            ArmourSide.Front => target.Armour with { Front = left },
            ArmourSide.Sides => target.Armour with { Sides = left },
            _ => target.Armour with { Rear = left },
        };
        var alive = target.Alive;
        target.Health = Math.Max(0, target.Health - loss);
        if (loss > 0 && by is not null) target.LastHitBy = by;
        Suffer(target, loss);
        if ((alive && !target.Alive) || (was && !target.Active)) Fall(target, by);
        return loss;
    }

    /// <summary>How quickly a unit responds: reactions scaled by the TU it has left.</summary>
    public static int ReactionScore(Unit unit) => unit.Type.Reactions * unit.Tu / unit.Type.Tu;

    /// <summary>
    /// After an action, enemies that see the actor and are at least as quick take snap shots,
    /// quickest first, until none qualifies.
    /// </summary>
    private void React(Unit actor, List<BattleEvent> events)
    {
        while (actor.Active)
        {
            var watcher = Units
                .Where(w => w.Active && !w.HoldFire && Hostile(w, actor)
                    && ReactionScore(w) >= ReactionScore(actor)
                    && AmmoOf(w) > 0 && Usable(w, ReadyWeapon(w)!) && WeaponOf(w)?.Snap is { } snap && w.Tu >= Shooting.Cost(w, snap)
                    && Sight.CanSee(this, w, actor))
                .OrderByDescending(ReactionScore)
                .FirstOrDefault();
            if (watcher is null) return;

            Shoot(watcher, actor, FireModeKind.Snap, events);
        }
    }

    /// <summary>Ends the player's turn. The aliens then act and the player's next turn starts.</summary>
    public IReadOnlyList<BattleEvent> EndTurn()
    {
        var events = new List<BattleEvent>();
        // The scanner shows what moves from here until the squad acts again.
        _moved.Clear();
        BurnFuses(Units[0], events);
        Refill(Faction.Alien);
        Recover(Faction.Alien, events);
        CheckPanic(Faction.Alien, events);
        foreach (var alien in Units.Where(u => u.Faction == Faction.Alien).ToList())
            if (Winner is null && alien.Active) _ai.Act(alien, events);
        CivilianTurn(events);
        BurnFuses(Units[0], events);
        AgeHazards(events);
        Refill(Faction.Player);
        Recover(Faction.Player, events);
        CheckPanic(Faction.Player, events);
        Turn++;
        return events;
    }

    /// <summary>Refills TU and returns a third of the starting TU as energy.</summary>
    private void Refill(Faction faction)
    {
        foreach (var unit in Units.Where(u => u.Faction == faction))
        {
            unit.Tu = unit.Active && !unit.Dazed ? unit.MaxTu : 0;
            unit.Dazed = false;
            unit.Energy = Math.Min(unit.Type.Energy, unit.Energy + unit.Type.Tu / 3);
        }
    }
}
