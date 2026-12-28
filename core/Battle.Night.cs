using System;
using System.Linq;

namespace Nightwatch.Core;

public sealed partial class Battle
{
    private bool _night;

    /// <summary>In the dark soldiers see only nearby, unless something lights the target. Aliens see as by day.</summary>
    public bool Night
    {
        get => _night;
        set
        {
            _night = value;
            _sightStamp++;
            // What was seen in daylight does not count.
            if (value) _explored.Clear();
            UpdateSight();
        }
    }

    /// <summary>Lit by a flare on the ground or a fire close by.</summary>
    public bool Lit(Position p) =>
        GroundItems.Any(g => g.Item.Def.Kind == ItemKind.Flare && Near(g.Position, p, Rules.FlareRadius))
        || Fires.Any(f => Near(f, p, Rules.FireLightRadius));

    public int SightRangeTo(Unit observer, Position target) =>
        !Night || observer.Faction == Faction.Alien || Lit(target) ? Rules.SightRange : Rules.NightSightRange;

    private static bool Near(Position a, Position b, int radius) =>
        a.Level == b.Level && (a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y) <= radius * radius;
}
