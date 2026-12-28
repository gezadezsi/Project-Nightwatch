using System;

namespace Nightwatch.Core;

/// <summary>Where a unit looks, clockwise from north. North is towards smaller Y.</summary>
public enum Facing { North, NorthEast, East, SouthEast, South, SouthWest, West, NorthWest }

public static class Facings
{
    private static readonly (int X, int Y)[] Offsets =
        [(0, -1), (1, -1), (1, 0), (1, 1), (0, 1), (-1, 1), (-1, 0), (-1, -1)];

    public static (int X, int Y) Offset(this Facing facing) => Offsets[(int)facing];

    /// <summary>The nearest of the 8 directions, or the current one if both tiles are in the same column.</summary>
    public static Facing Towards(Position from, Position to, Facing current)
    {
        int dx = to.X - from.X, dy = to.Y - from.Y;
        if (dx == 0 && dy == 0) return current;
        var eighths = Math.Atan2(dx, -dy) / (Math.PI / 4);
        return (Facing)(((int)Math.Round(eighths) + 8) % 8);
    }

    /// <summary>Number of 45 degree turns between two directions.</summary>
    public static int Turns(Facing from, Facing to)
    {
        var steps = Math.Abs((int)from - (int)to);
        return Math.Min(steps, 8 - steps);
    }
}
