using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace Nightwatch.Core;

/// <summary>The given and family names soldiers are drawn from.</summary>
public sealed record NameList(List<string> First, List<string> Last)
{
    public static NameList Load(string json, string source)
    {
        var list = JsonSerializer.Deserialize<NameList>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        if (list is not { First.Count: > 0, Last.Count: > 0 }) throw new DataException($"{source}: needs first and last names.");
        return list;
    }

    /// <summary>A name nobody in <paramref name="taken"/> has. It draws on its own seed, so no battle roll shifts.</summary>
    public string Pick(ulong seed, IReadOnlyCollection<string> taken)
    {
        var random = new GameRandom(seed);
        var name = "";
        for (int tries = 0; tries < 50; tries++)
        {
            name = $"{First[random.Range(0, First.Count - 1)]} {Last[random.Range(0, Last.Count - 1)]}";
            if (!taken.Contains(name)) break;
        }

        return name;
    }

    /// <summary>Names every soldier in a battle outside a campaign.</summary>
    public void NameSquad(Battle battle, ulong seed)
    {
        var taken = new HashSet<string>();
        foreach (var unit in battle.Units.Where(u => u.Faction == Faction.Player && !u.Machine && u.Name.Length == 0))
        {
            unit.Name = Pick(seed + (ulong)unit.Number * 7919, taken);
            taken.Add(unit.Name);
        }
    }
}
