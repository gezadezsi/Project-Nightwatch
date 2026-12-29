using System.Collections.Generic;

namespace Nightwatch.Core;

/// <summary>One step of a path, with what it costs.</summary>
public readonly record struct Step(Position To, int Tu, int Energy);

public static class Pathfinder
{
    /// <summary>Cheapest path in TU from start to goal, or null if the goal cannot be reached.</summary>
    public static IReadOnlyList<Step>? Find(Battle battle, Unit unit, Position start, Position goal)
    {
        if (start == goal || !battle.IsFree(goal, unit.Flies)) return null;

        var best = new Dictionary<Position, int> { [start] = 0 };
        var from = new Dictionary<Position, (Position Previous, Step Step)>();
        var queue = new PriorityQueue<Position, int>();
        queue.Enqueue(start, 0);

        while (queue.TryDequeue(out var current, out var cost))
        {
            if (cost > best[current]) continue;
            if (current == goal) break;

            foreach (var step in Neighbours(battle, unit, current))
            {
                // Fire is walked around unless there is no other way.
                var total = cost + step.Tu + (battle.Burning(step.To) ? battle.Rules.FirePathPenalty : 0);
                if (best.TryGetValue(step.To, out var known) && known <= total) continue;
                best[step.To] = total;
                from[step.To] = (current, step);
                queue.Enqueue(step.To, total);
            }
        }

        if (!from.ContainsKey(goal)) return null;

        var path = new List<Step>();
        for (var p = goal; p != start; p = from[p].Previous) path.Add(from[p].Step);
        path.Reverse();
        return path;
    }

    /// <summary>Every tile that can be reached from start for at most the given TU, with its cost.</summary>
    public static IReadOnlyDictionary<Position, int> Reach(Battle battle, Unit unit, Position start, int maxTu)
    {
        var best = new Dictionary<Position, int> { [start] = 0 };
        var queue = new PriorityQueue<Position, int>();
        queue.Enqueue(start, 0);
        while (queue.TryDequeue(out var current, out var cost))
        {
            if (cost > best[current]) continue;
            foreach (var step in Neighbours(battle, unit, current))
            {
                var total = cost + step.Tu;
                if (total > maxTu || (best.TryGetValue(step.To, out var known) && known <= total)) continue;
                best[step.To] = total;
                queue.Enqueue(step.To, total);
            }
        }

        return best;
    }

    private static IEnumerable<Step> Neighbours(Battle battle, Unit unit, Position at)
    {
        var map = battle.Map;
        var flies = unit.Flies;
        int Cost(Position to) => map[to].Walkable ? map[to].Tu : battle.Rules.FlyTu;

        for (int dx = -1; dx <= 1; dx++)
            for (int dy = -1; dy <= 1; dy++)
            {
                if (dx == 0 && dy == 0) continue;
                var to = at with { X = at.X + dx, Y = at.Y + dy };
                if (!battle.IsFree(to, flies)) continue;

                var diagonal = dx != 0 && dy != 0;
                // No cutting past a wall corner.
                if (diagonal && (!map.Passable(at with { X = to.X }, flies) || !map.Passable(at with { Y = to.Y }, flies))) continue;

                var tu = diagonal ? Cost(to) * 3 / 2 : Cost(to);
                yield return new Step(to, tu, tu / 2);
            }

        var link = map[at].Link;
        foreach (var direction in new[] { -1, 1 })
        {
            var to = at with { Level = at.Level + direction };
            if (!battle.IsFree(to, flies)) continue;

            var other = map[to].Link;
            int tu;
            // Tracks cannot climb.
            var climbs = !unit.Machine;
            if (climbs && link == "stairs" && direction == 1 && other == "landing") tu = map[at].Tu;
            else if (climbs && link == "landing" && direction == -1 && other == "stairs") tu = map[to].Tu;
            else if (climbs && link == "lift" && other == "lift") tu = map[to].Tu;
            // A flyer rises and sinks where nothing is in the way: the upper of the two tiles is open air.
            else if (flies && map[direction == 1 ? to : at].Id == "air") tu = battle.Rules.FlyTu;
            else continue;

            yield return new Step(to, tu, tu / 2);
        }
    }
}
