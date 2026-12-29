using System;
using System.Collections.Generic;
using System.Linq;

namespace Nightwatch.Core;

public sealed partial class Battle
{
    private readonly Dictionary<Position, int> _smoke = new();
    private readonly Dictionary<Position, int> _fire = new();

    /// <summary>Tiles with smoke.</summary>
    public IEnumerable<Position> Smoke => _smoke.Keys;

    /// <summary>Burning tiles.</summary>
    public IEnumerable<Position> Fires => _fire.Keys;

    public bool Burning(Position p) => _fire.ContainsKey(p);

    /// <summary>How much a tile hides what is behind it: smoke fully, fire half as much.</summary>
    internal double Haze(Position p) => _smoke.ContainsKey(p) ? 1 : _fire.ContainsKey(p) ? 0.5 : 0;

    /// <summary>A smoke cloud. It also puts out burning ground.</summary>
    private void SpreadSmoke(Position centre)
    {
        _sightStamp++;
        foreach (var (tile, _) in BlastTiles(centre, Rules.SmokeRadius))
        {
            _fire.Remove(tile);
            _smoke[tile] = Rules.SmokeTurns.Roll(Random);
        }
    }

    internal void Ignite(Position p)
    {
        if (Map.Contains(p) && Map[p].Flammable && !_smoke.ContainsKey(p) && _fire.TryAdd(p, Rules.FireTurns.Roll(Random))) _sightStamp++;
    }

    /// <summary>Once a round: fire burns those standing in it and may spread, and smoke and fire die down.</summary>
    private void AgeHazards(List<BattleEvent> events)
    {
        foreach (var tile in _fire.Keys.ToList())
        {
            if (UnitAt(tile) is { Armour.Fireproof: false } unit)
            {
                var damage = Math.Min(unit.Health, Rules.FireDamage.Roll(Random));
                unit.Health -= damage;
                Suffer(unit, damage);
                if (!unit.Alive) Fall(unit, null);
                Emit(events, new Burned(unit, damage, !unit.Alive));
            }

            foreach (var (dx, dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                if (Random.Range(1, 100) <= Rules.FireSpreadPercent)
                    Ignite(tile with { X = tile.X + dx, Y = tile.Y + dy });
        }

        // Smoke slowly chokes soldiers without sealed armour. Aliens are unharmed.
        foreach (var unit in Units.Where(u => u.Faction == Faction.Player && u.Active && !u.Machine && _smoke.ContainsKey(u.Position) && !u.Type.Armour.Sealed).ToList())
            AddStun(unit, Rules.SmokeStun.Roll(Random), null);

        foreach (var cloud in new[] { _smoke, _fire })
            foreach (var tile in cloud.Keys.ToList())
                if (--cloud[tile] <= 0)
                    cloud.Remove(tile);

        _sightStamp++;
        UpdateSight();
    }
}
