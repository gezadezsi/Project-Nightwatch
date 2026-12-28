using System.Collections.Generic;

namespace Nightwatch.Core;

/// <summary>Coarse coastlines, drawn by hand for this game, as [longitude, latitude] rings.</summary>
public sealed record WorldMap(int Version, List<List<List<double>>> Land)
{
    public static WorldMap Load(string json, string source) => Json.Read<WorldMap>(json, source);

    public bool IsLand(GeoPoint at)
    {
        var lon = ((at.Lon + 180) % 360 + 360) % 360 - 180;
        foreach (var ring in Land)
        {
            var inside = false;
            for (int i = 0, j = ring.Count - 1; i < ring.Count; j = i++)
                if (ring[i][1] > at.Lat != ring[j][1] > at.Lat
                    && lon < (ring[j][0] - ring[i][0]) * (at.Lat - ring[i][1]) / (ring[j][1] - ring[i][1]) + ring[i][0])
                    inside = !inside;
            if (inside) return true;
        }

        return false;
    }
}
