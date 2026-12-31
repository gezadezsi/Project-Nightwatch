using System;
using System.Collections.Generic;
using System.Linq;

namespace Nightwatch.Core;

/// <summary>
/// Loading the transports: who is aboard each and what goes along. Nothing is in two places: a soldier, a tank
/// or an item is on one transport or at base. The first transport takes whatever the others have not, unless
/// fewer were asked for; every other transport carries only what was put on it. A null transport means the first.
/// </summary>
public sealed partial class Campaign
{
    public IEnumerable<CraftState> Transports => State.Craft.Where(c => World.Craft(c.Type).Seats > 0);

    private IEnumerable<CraftState> OtherTransports => Transports.Skip(1);

    public bool IsFirstTransport(CraftState? craft) => craft is null || !OtherTransports.Contains(craft);

    // ---- Items ----

    /// <summary>How many of an item are aboard this transport.</summary>
    public int CargoCount(string id, CraftState? craft = null)
    {
        var taken = 0;
        foreach (var other in OtherTransports)
        {
            var count = Math.Min(other.Cargo.GetValueOrDefault(id), Stock(id) - taken);
            if (other == craft) return count;
            taken += count;
        }

        var free = Stock(id) - taken;
        return State.Cargo.TryGetValue(id, out var wanted) ? Math.Min(wanted, free) : free;
    }

    /// <summary>The most this transport could carry, with what the others were given left to them.</summary>
    public int CargoRoom(string id, CraftState? craft = null)
    {
        var elsewhere = OtherTransports.Where(c => c != craft).Sum(c => CargoCount(id, c));
        // What the first was told to carry is spoken for; what it merely takes because it is spare is not.
        if (!IsFirstTransport(craft) && State.Cargo.ContainsKey(id)) elsewhere += CargoCount(id);
        return Stock(id) - elsewhere;
    }

    /// <summary>Loads more of an item, or unloads some.</summary>
    public void ChangeCargo(string id, int change, CraftState? craft = null)
    {
        var room = CargoRoom(id, craft);
        var count = Math.Clamp(CargoCount(id, craft) + change, 0, room);
        if (IsFirstTransport(craft))
        {
            // All there is room for is no wish at all, so that what is bought later goes along too.
            if (count >= room) State.Cargo.Remove(id);
            else State.Cargo[id] = count;
        }
        else craft!.Cargo[id] = count;
    }

    // ---- Tanks ----

    /// <summary>The vehicles aboard this transport: those marked for it that are still in the stores.</summary>
    public IReadOnlyList<string> VehiclesOn(CraftState? craft = null)
    {
        var taken = new Dictionary<string, int>();
        List<string> Claim(List<string> marked)
        {
            var got = new List<string>();
            foreach (var id in marked)
                if (got.Count < Rules.Vehicles.Max && taken.GetValueOrDefault(id) < Stock(id))
                {
                    got.Add(id);
                    taken[id] = taken.GetValueOrDefault(id) + 1;
                }

            return got;
        }

        foreach (var other in OtherTransports)
        {
            var got = Claim(other.Vehicles);
            if (other == craft) return got;
        }

        return Claim(State.Vehicles);
    }

    public int VehiclesMarked(string id, CraftState? craft = null) => VehiclesOn(craft).Count(v => v == id);

    /// <summary>Vehicles of this kind that are on no other transport.</summary>
    public int VehiclesFree(string id, CraftState? craft = null) => Stock(id) - Transports
        .Where(c => IsFirstTransport(craft) ? !IsFirstTransport(c) : c != craft)
        .Sum(c => VehiclesMarked(id, IsFirstTransport(c) ? null : c));

    /// <summary>Marks one more vehicle of this kind to go, or one fewer.</summary>
    public bool TakeVehicle(string id, int change, CraftState? craft = null)
    {
        var going = VehiclesOn(craft).ToList();
        if (change > 0 && (going.Count >= Rules.Vehicles.Max || going.Count(v => v == id) >= VehiclesFree(id, craft))) return false;
        if (change > 0) going.Add(id);
        else if (!going.Remove(id)) return false;
        if (IsFirstTransport(craft)) State.Vehicles = going;
        else craft!.Vehicles = going;
        return true;
    }

    // ---- Soldiers ----

    private bool Belongs(SoldierState soldier, CraftState? craft) => IsFirstTransport(craft)
        ? OtherTransports.All(c => c.Number != soldier.Craft)
        : soldier.Craft == craft!.Number;

    /// <summary>Places left for soldiers once the vehicles are aboard.</summary>
    public int PlacesOn(CraftState? craft = null) => Rules.Personnel.MaxSquad - VehiclesOn(craft).Count * Rules.Vehicles.Places;

    public IReadOnlyList<int> SquadOn(CraftState? craft = null) => Fit.Where(s => !s.Reserve && Belongs(s, craft))
        .Take(PlacesOn(craft)).Select(s => s.Number).ToList();

    /// <summary>Puts a soldier aboard or leaves him at base. False when there is no place left.</summary>
    public bool SetAboard(SoldierState soldier, bool aboard, CraftState? craft = null)
    {
        var going = SquadOn(craft).ToHashSet();
        if (aboard && !going.Contains(soldier.Number) && going.Count >= PlacesOn(craft)) return false;
        // From here on the crews are as chosen: nobody slips into a place that is freed.
        var left = Transports.FirstOrDefault(c => Belongs(soldier, c));
        Settle(craft);
        if (aboard) Settle(left);
        soldier.Reserve = !aboard;
        soldier.Craft = aboard && !IsFirstTransport(craft) ? craft!.Number : 0;
        return true;
    }

    private void Settle(CraftState? craft)
    {
        var going = SquadOn(craft).ToHashSet();
        foreach (var other in Fit.Where(s => Belongs(s, craft) && !going.Contains(s.Number))) other.Reserve = true;
    }

    /// <summary>The transport that brought the squad to a mission; none when the base itself is attacked.</summary>
    private CraftState? Carrier(Offer offer) => offer.Mission == "base_defence" ? null
        : Transports.FirstOrDefault(c => c.Status == CraftStatus.Waiting && (offer.Mission == "final"
            ? World.Craft(c.Type).Flagship : c.Target == offer.Ufo));
}
