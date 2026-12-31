using System;
using System.Collections.Generic;
using System.Linq;

namespace Nightwatch.Core;

/// <summary>Loading the transport: who is aboard and what goes along.</summary>
public sealed partial class Campaign
{
    /// <summary>How many of an item go on the next mission: all that are in the stores, unless fewer were asked for.</summary>
    public int CargoCount(string id) => State.Cargo.TryGetValue(id, out var wanted) ? Math.Min(wanted, Stock(id)) : Stock(id);

    /// <summary>Loads more of an item, or unloads some.</summary>
    public void ChangeCargo(string id, int change)
    {
        var count = Math.Clamp(CargoCount(id) + change, 0, Stock(id));
        // All of them is the same as no wish at all, so that what is bought later goes along too.
        if (count >= Stock(id)) State.Cargo.Remove(id);
        else State.Cargo[id] = count;
    }

    /// <summary>Puts a soldier aboard or leaves him at base. False when there is no place left.</summary>
    public bool SetAboard(SoldierState soldier, bool aboard)
    {
        var going = Squad.ToHashSet();
        if (aboard && !going.Contains(soldier.Number) && going.Count >= SoldierPlaces) return false;
        // From here on the crew is as chosen: nobody slips into a place that is freed.
        foreach (var other in Fit.Where(s => !going.Contains(s.Number))) other.Reserve = true;
        soldier.Reserve = !aboard;
        return true;
    }
}
