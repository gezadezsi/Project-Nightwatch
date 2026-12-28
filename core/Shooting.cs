using System;
using System.Linq;

namespace Nightwatch.Core;

public enum FireModeKind { Snap, Aimed, Auto }

public static class Shooting
{
    public static FireMode? ModeOf(Weapon weapon, FireModeKind kind) => kind switch
    {
        FireModeKind.Snap => weapon.Snap,
        FireModeKind.Aimed => weapon.Aimed,
        _ => weapon.Auto,
    };

    /// <summary>TU to fire once in this mode: a share of the unit's full TU.</summary>
    public static int Cost(Unit unit, FireMode mode) => unit.Type.Tu * mode.TuPercent / 100;

    /// <summary>Accuracy as a fraction: skill x mode x kneeling x health, less if a two-handed weapon is held in one.</summary>
    public static double Accuracy(CombatRules rules, Unit unit, FireMode mode, bool oneHanded = false) =>
        unit.Type.Firing / 100.0
        * (mode.Accuracy / 100.0)
        * (unit.Kneeling ? rules.KneelAccuracy : 1)
        * (oneHanded ? rules.OneHandAccuracy : 1)
        * Math.Max(rules.MinConditionAccuracy,
            rules.HealthAccuracyBase + rules.HealthAccuracyScale * unit.Health / unit.Type.Health
            - rules.WoundAccuracy * unit.Wounds.Count(Unit.SpoilsAim));

    /// <summary>The widest a shot can stray, in degrees.</summary>
    public static double Spread(CombatRules rules, double accuracy) => accuracy >= 1
        ? rules.SpreadAtFull / accuracy
        : rules.SpreadAtZero + (rules.SpreadAtFull - rules.SpreadAtZero) * Math.Max(0, accuracy);

    /// <summary>
    /// The point a shot heads for after straying from the target. Small errors are likelier than large ones,
    /// and height strays half as much as direction.
    /// </summary>
    public static Point Stray(CombatRules rules, double accuracy, Point from, Point target, GameRandom random)
    {
        var spread = Spread(rules, accuracy) * Math.PI / 180;
        double Error() => (random.Range(0, 1000) - random.Range(0, 1000)) / 1000.0 * spread;

        double dx = target.X - from.X, dy = target.Y - from.Y, dz = target.Z - from.Z;
        var flat = Math.Sqrt(dx * dx + dy * dy);
        var yaw = Math.Atan2(dy, dx) + Error();
        // One level is about as high as one tile is wide.
        var pitch = Math.Atan2(dz, flat) + Error() / 2;
        return new Point(from.X + Math.Cos(yaw) * Math.Cos(pitch), from.Y + Math.Sin(yaw) * Math.Cos(pitch), from.Z + Math.Sin(pitch));
    }

    /// <summary>The armour that faces a shot coming from the given tile.</summary>
    public static ArmourSide SideHit(Unit target, Position from)
    {
        var towards = Facings.Towards(target.Position, from, target.Facing);
        return Facings.Turns(target.Facing, towards) switch
        {
            0 or 1 => ArmourSide.Front,
            2 => ArmourSide.Sides,
            _ => ArmourSide.Rear,
        };
    }
}
