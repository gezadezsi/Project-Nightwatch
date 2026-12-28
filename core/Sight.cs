using System;
using System.Linq;

namespace Nightwatch.Core;

/// <summary>A point in the battle. X and Y are in tiles, Z is in levels.</summary>
public readonly record struct Point(double X, double Y, double Z)
{
    public static Point At(Position p, double height) => new(p.X, p.Y, p.Level + height);
}

public enum Obstacle { None, Ground, Wall, Floor, Unit, Smoke }

/// <summary>Where a ray ended.</summary>
public readonly record struct TraceHit(Obstacle Obstacle, Point Point, Unit? Unit = null);

/// <summary>Straight lines through the map, used for sight and for bullets.</summary>
public static class Sight
{
    private const double Step = 0.08;

    public static double HeightOf(CombatRules rules, Unit unit) => unit.Kneeling ? rules.KneelHeight : rules.StandHeight;

    public static double EyeOf(CombatRules rules, Unit unit) => unit.Kneeling ? rules.KneelEyeHeight : rules.EyeHeight;

    /// <summary>
    /// Follows a ray from one point through another, up to the given length. With units set to false
    /// bodies are ignored. A solid tile at the goal position counts as reached, not as blocking.
    /// </summary>
    public static TraceHit Trace(Battle battle, Point from, Point through, double length, Unit? self = null,
        bool units = true, Position? goal = null, bool sight = false)
    {
        double dx = through.X - from.X, dy = through.Y - from.Y, dz = through.Z - from.Z;
        var size = Math.Sqrt(dx * dx + dy * dy + dz * dz);
        if (size == 0) return new TraceHit(Obstacle.None, from);

        var map = battle.Map;
        var level = (int)Math.Floor(from.Z);
        var point = from;
        var haze = 0.0;
        var last = new Position((int)Math.Floor(from.X + 0.5), (int)Math.Floor(from.Y + 0.5), level);
        for (double s = Step; s <= length; s += Step)
        {
            point = new Point(from.X + dx / size * s, from.Y + dy / size * s, from.Z + dz / size * s);
            if (point.Z < 0) return new TraceHit(Obstacle.Ground, point);

            var cell = new Position((int)Math.Floor(point.X + 0.5), (int)Math.Floor(point.Y + 0.5), (int)Math.Floor(point.Z));
            if (cell.X < 0 || cell.Y < 0 || cell.X >= map.Width || cell.Y >= map.Depth) break;

            if (cell.Level != level)
            {
                // Crossing between levels: a floor above stops the ray, an opening does not.
                var above = cell with { Level = Math.Max(cell.Level, level) };
                if (map.Contains(above) && map[above].HasFloor) return new TraceHit(Obstacle.Floor, point);
                level = cell.Level;
            }

            // Smoke hides things from the eye but not from bullets.
            if (sight && cell != last)
            {
                haze += battle.Haze(cell);
                last = cell;
                if (haze >= battle.Rules.SmokeSightLimit) return new TraceHit(Obstacle.Smoke, point);
            }

            if (map.Contains(cell) && map[cell].Solid)
                return new TraceHit(cell == goal ? Obstacle.None : Obstacle.Wall, point);

            if (!units) continue;
            foreach (var unit in battle.Units)
            {
                if (unit == self || !unit.Active || unit.Position.Level != cell.Level) continue;
                double ux = point.X - unit.Position.X, uy = point.Y - unit.Position.Y;
                if (ux * ux + uy * uy <= battle.Rules.UnitRadius * battle.Rules.UnitRadius
                    && point.Z - unit.Position.Level <= HeightOf(battle.Rules, unit))
                    return new TraceHit(Obstacle.Unit, point, unit);
            }
        }

        return new TraceHit(Obstacle.None, point);
    }

    /// <summary>Within range and inside the 90 degree cone the observer faces.</summary>
    public static bool InView(Battle battle, Unit observer, Position target)
    {
        var rules = battle.Rules;
        double dx = target.X - observer.Position.X, dy = target.Y - observer.Position.Y;
        var distance = Math.Sqrt(dx * dx + dy * dy);
        if (distance > battle.SightRangeTo(observer, target)) return false;
        if (distance == 0) return true;

        var (fx, fy) = observer.Facing.Offset();
        var cos = (dx * fx + dy * fy) / (distance * Math.Sqrt(fx * fx + fy * fy));
        return cos >= Math.Cos(Math.PI / 4) - 1e-9;
    }

    public static bool CanSee(Battle battle, Unit observer, Unit target)
    {
        if (!observer.Active || !target.Active || !InView(battle, observer, target.Position)) return false;

        var eye = Point.At(observer.Position, EyeOf(battle.Rules, observer));
        var height = HeightOf(battle.Rules, target);
        // The head or the middle of the body is enough.
        return new[] { height * 0.9, height * 0.5 }.Any(z =>
            Trace(battle, eye, Point.At(target.Position, z), 100, observer, sight: true).Unit == target);
    }

    public static bool CanSeeTile(Battle battle, Unit observer, Position tile)
    {
        if (!InView(battle, observer, tile)) return false;

        var eye = Point.At(observer.Position, EyeOf(battle.Rules, observer));
        var aim = Point.At(tile, 0.1);
        double dx = aim.X - eye.X, dy = aim.Y - eye.Y, dz = aim.Z - eye.Z;
        var distance = Math.Sqrt(dx * dx + dy * dy + dz * dz);
        return Trace(battle, eye, aim, distance, observer, units: false, goal: tile, sight: true).Obstacle == Obstacle.None;
    }
}
