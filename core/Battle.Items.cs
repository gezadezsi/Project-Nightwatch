using System;
using System.Collections.Generic;
using System.Linq;

namespace Nightwatch.Core;

public sealed partial class Battle
{
    private readonly Dictionary<Position, List<Item>> _ground = new();
    private readonly List<Item> _supply = new();

    /// <summary>Kit not yet handed out, for the equip screen.</summary>
    public IReadOnlyList<Item> Supply => _supply;

    public IReadOnlyList<Item> GroundAt(Position p) => _ground.TryGetValue(p, out var items) ? items : [];

    public IEnumerable<(Position Position, Item Item)> GroundItems =>
        _ground.SelectMany(pair => pair.Value.Select(i => (pair.Key, i)));

    private void AddToGround(Position p, Item item)
    {
        if (!_ground.TryGetValue(p, out var items)) _ground[p] = items = new List<Item>();
        items.Add(item);
        _sightStamp++;
    }

    private void RemoveFromGround(Position p, Item item)
    {
        _sightStamp++;
        if (_ground.TryGetValue(p, out var items) && items.Remove(item) && items.Count == 0) _ground.Remove(p);
    }

    /// <summary>Takes an item out of the supply, or makes a new one once the supply is used up.</summary>
    private Item Take(string id, Faction faction)
    {
        // Only the soldiers draw from the supply; aliens bring their own.
        var item = faction == Faction.Player ? _supply.FirstOrDefault(i => i.Def.Id == id) : null;
        if (item is null) return Armory.Items.Create(id);
        _supply.Remove(item);
        return item;
    }

    /// <summary>Gives a unit its loaded weapon and starting kit.</summary>
    private void Issue(Unit unit)
    {
        // Some aliens fight with their claws.
        if (unit.Type.Weapon.Length > 0)
        {
            var weapon = Take(unit.Type.Weapon, unit.Faction);
            weapon.Rounds = Armory.Weapons[unit.Type.Weapon].Ammo;
            unit.Inventory.Put(weapon, Slot.RightHand, 0, 0);
        }

        var kit = unit.Type.Kit ?? (unit.Faction == Faction.Player ? Armory.Items.RecruitKit : []);
        foreach (var id in kit) unit.Inventory.Add(Armory.Items, Take(id, unit.Faction));
    }

    /// <summary>The weapon in hand, right hand first.</summary>
    public Item? ReadyWeapon(Unit unit) =>
        new[] { unit.Inventory.In(Slot.RightHand), unit.Inventory.In(Slot.LeftHand) }
            .FirstOrDefault(i => i?.Def.Kind == ItemKind.Weapon);

    public Weapon? WeaponOf(Unit unit) => ReadyWeapon(unit) is { } item ? Armory.Weapons[item.Def.Id] : null;

    public int AmmoOf(Unit unit) => ReadyWeapon(unit)?.Rounds ?? 0;

    private Placed? SpareClip(Unit unit) => ReadyWeapon(unit) is { } weapon
        ? unit.Inventory.Items.Where(p => p.Item.Def.Id == weapon.Def.Clip && p.Item.Rounds > 0)
            .OrderByDescending(p => p.Item.Rounds).FirstOrDefault()
        : null;

    public bool CanReload(Unit unit) =>
        unit.Active && unit.Tu >= Rules.ReloadTu && SpareClip(unit) is { } clip
        && clip.Item.Rounds > AmmoOf(unit);

    /// <summary>Swaps in a spare clip. What was left in the old one stays where the spare was.</summary>
    public bool Reload(Unit unit)
    {
        if (!CanReload(unit)) return false;
        var weapon = ReadyWeapon(unit)!;
        var clip = SpareClip(unit)!.Item;
        unit.Tu -= Rules.ReloadTu;
        (weapon.Rounds, clip.Rounds) = (clip.Rounds, weapon.Rounds);
        if (clip.Rounds == 0) unit.Inventory.Remove(clip);
        return true;
    }

    /// <summary>TU to get a carried item into a hand; nothing if it is in one already.</summary>
    public int DrawCost(Unit unit, Item item) =>
        unit.Inventory.Find(item) is { } at && HandFor(unit, item) is { } hand ? Armory.Items.MoveCost(at.Slot, hand) : 0;

    /// <summary>
    /// Takes a carried item out, uses it and puts it back where it was, so the hands stay free for the next one.
    /// Getting it out costs TU; a use that fails costs nothing.
    /// </summary>
    public bool UseDrawn(Unit unit, Item item, Func<bool> use)
    {
        if (!unit.Active || unit.Inventory.Find(item) is not { } from || HandFor(unit, item) is not { } hand) return false;
        var tu = unit.Tu;
        if (from.Slot != hand && !MoveItem(unit, item, hand)) return false;
        var used = use();
        if (from.Slot != hand && unit.Inventory.Find(item) is not null)
        {
            unit.Inventory.Remove(item);
            unit.Inventory.Put(item, from.Slot, from.X, from.Y);
        }

        if (!used) unit.Tu = tu;
        return used;
    }

    /// <summary>
    /// Moves an item the unit carries, or one lying at its feet, to a slot. False if it does not fit
    /// there or the unit lacks the TU.
    /// </summary>
    public bool MoveItem(Unit unit, Item item, Slot to, int x = 0, int y = 0)
    {
        if (!unit.Active || unit.Machine) return false;
        var from = unit.Inventory.Find(item)?.Slot;
        if (from is null && !GroundAt(unit.Position).Contains(item)) return false;

        var cost = Armory.Items.MoveCost(from ?? Slot.Ground, to);
        if (unit.Tu < cost || !unit.Inventory.Fits(Armory.Items, item, to, x, y)) return false;

        unit.Tu -= cost;
        if (from is null) RemoveFromGround(unit.Position, item);
        else unit.Inventory.Remove(item);

        if (to == Slot.Ground) AddToGround(unit.Position, item);
        else unit.Inventory.Put(item, to, x, y);
        return true;
    }

    /// <summary>Before the battle: moves an item between the supply and a soldier at no cost.</summary>
    public bool Equip(Unit unit, Item item, Slot to, int x = 0, int y = 0)
    {
        var carried = unit.Inventory.Find(item) is not null;
        if (unit.Machine || Turn != 1 || (!carried && !_supply.Contains(item)) || !unit.Inventory.Fits(Armory.Items, item, to, x, y))
            return false;

        if (carried) unit.Inventory.Remove(item);
        else _supply.Remove(item);

        if (to == Slot.Ground) _supply.Add(item);
        else unit.Inventory.Put(item, to, x, y);

        // A weapon handed out before the battle is loaded.
        if (item.Def.Kind == ItemKind.Weapon && item.Rounds == 0) item.Rounds = Armory.Weapons[item.Def.Id].Ammo;
        unit.Tu = unit.MaxTu;
        return true;
    }

    /// <summary>Takes a clip from the supply for each loaded weapon carried; without one the weapon is empty.</summary>
    internal void PayForAmmo(Unit unit)
    {
        foreach (var weapon in unit.Inventory.Items.Select(p => p.Item).Where(i => i.Def is { Kind: ItemKind.Weapon, Clip: not null }))
        {
            if (_supply.FirstOrDefault(i => i.Def.Id == weapon.Def.Clip) is { } clip) _supply.Remove(clip);
            else weapon.Rounds = 0;
        }
    }

    private void DropAll(Unit unit)
    {
        foreach (var placed in unit.Inventory.Items.ToList())
        {
            unit.Inventory.Remove(placed.Item);
            AddToGround(unit.Position, placed.Item);
        }
    }
}
