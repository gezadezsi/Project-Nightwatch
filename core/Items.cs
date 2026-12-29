using System;
using System.Collections.Generic;
using System.Linq;

namespace Nightwatch.Core;

public enum ItemKind { Weapon, Clip, Grenade, Smoke, Flare, Medikit, Melee, Scanner, Probe, Amp }

public enum Slot { RightHand, LeftHand, RightShoulder, LeftShoulder, RightLeg, LeftLeg, Belt, Backpack, Ground }

public sealed record ItemDef(string Id, ItemKind Kind, int Weight, int Width, int Height,
    string? Clip = null, int Rounds = 0, int Power = 0,
    int Falloff = 0, bool Stun = false)
{
    public bool Throwable => Kind is ItemKind.Grenade or ItemKind.Smoke or ItemKind.Flare;

    /// <summary>Needs its fuse set before it does anything.</summary>
    public bool Primed => Kind is ItemKind.Grenade or ItemKind.Smoke;
}

/// <summary>One thing that can be carried or lie on the ground.</summary>
public sealed class Item
{
    public Item(ItemDef def)
    {
        Def = def;
        Rounds = def.Rounds;
        Heals = Stimulants = Painkillers = def.Kind == ItemKind.Medikit ? def.Rounds : 0;
    }

    public ItemDef Def { get; }

    /// <summary>Rounds in a clip, or in the clip a weapon is loaded with.</summary>
    public int Rounds { get; internal set; }

    /// <summary>Turn ends left before a primed grenade goes off, or -1 if it is not primed.</summary>
    public int Timer { get; internal set; } = -1;

    public int Heals { get; internal set; }
    public int Stimulants { get; internal set; }
    public int Painkillers { get; internal set; }
}

/// <summary>An item in a slot, with the cell of its top left corner.</summary>
public sealed record Placed(Item Item, Slot Slot, int X, int Y);

public sealed record SlotLayout(Slot Slot, List<string> Cells)
{
    public bool IsHand => Slot is Slot.RightHand or Slot.LeftHand;
}

/// <summary>Everything about items, read from data/items.json.</summary>
public sealed record ItemCatalog(int Version, List<ItemDef> Items, List<SlotLayout> Slots,
    Dictionary<string, Dictionary<string, int>> MoveTu, int OppositeSideExtra,
    Dictionary<string, int> Supply, List<string> RecruitKit)
{
    public static ItemCatalog Load(string json, string source)
    {
        var catalog = Json.Read<ItemCatalog>(json, source);
        if (catalog.Version != 1) throw new DataException($"{source}: version must be 1.");
        var ids = catalog.Items.Select(i => i.Id).ToList();
        if (ids.Distinct().Count() != ids.Count) throw new DataException($"{source}: an item appears twice.");
        foreach (var id in catalog.Supply.Keys.Concat(catalog.RecruitKit).Concat(catalog.Items.Where(i => i.Clip != null).Select(i => i.Clip!)))
            if (!ids.Contains(id)) throw new DataException($"{source}: unknown item '{id}'.");
        return catalog;
    }

    public ItemDef this[string id] => Items.First(i => i.Id == id);

    public Item Create(string id) => new(this[id]);

    public SlotLayout Layout(Slot slot) => Slots.First(s => s.Slot == slot);

    private static string Group(Slot slot) => slot switch
    {
        Slot.RightHand or Slot.LeftHand => "hand",
        Slot.RightShoulder or Slot.LeftShoulder => "shoulder",
        Slot.RightLeg or Slot.LeftLeg => "leg",
        Slot.Belt => "belt",
        Slot.Backpack => "backpack",
        _ => "ground",
    };

    /// <summary>TU to move an item from one slot to another.</summary>
    public int MoveCost(Slot from, Slot to)
    {
        if (from == to) return 0;
        var cost = MoveTu[Group(from)][Group(to)];
        // Reaching from a leg to the hand on the other side takes a little longer.
        var legAndHand = (Group(from), Group(to)) is ("leg", "hand") or ("hand", "leg");
        var opposite = from.ToString().StartsWith("Right") != to.ToString().StartsWith("Right");
        return legAndHand && opposite ? cost + OppositeSideExtra : cost;
    }
}

/// <summary>What one unit carries.</summary>
public sealed class Inventory
{
    private readonly List<Placed> _items = new();

    public IReadOnlyList<Placed> Items => _items;

    public int Weight => _items.Sum(p => p.Item.Def.Weight);

    public Item? In(Slot slot) => _items.FirstOrDefault(p => p.Slot == slot)?.Item;

    public Placed? Find(Item item) => _items.FirstOrDefault(p => p.Item == item);

    /// <summary>A hand holds any one item. Elsewhere the item's cells must be free.</summary>
    public bool Fits(ItemCatalog catalog, Item item, Slot slot, int x, int y)
    {
        if (slot == Slot.Ground) return true;

        var layout = catalog.Layout(slot);
        var others = _items.Where(p => p.Slot == slot && p.Item != item).ToList();
        if (layout.IsHand) return others.Count == 0 && x == 0 && y == 0;

        for (int dx = 0; dx < item.Def.Width; dx++)
            for (int dy = 0; dy < item.Def.Height; dy++)
            {
                int cx = x + dx, cy = y + dy;
                if (cy < 0 || cy >= layout.Cells.Count || cx < 0 || cx >= layout.Cells[cy].Length || layout.Cells[cy][cx] != '#')
                    return false;
                if (others.Any(p => cx >= p.X && cx < p.X + p.Item.Def.Width && cy >= p.Y && cy < p.Y + p.Item.Def.Height))
                    return false;
            }

        return true;
    }

    /// <summary>Puts the item in the first free place, trying the belt and backpack before the rest.</summary>
    public bool Add(ItemCatalog catalog, Item item)
    {
        Slot[] order = item.Def.Kind is ItemKind.Weapon or ItemKind.Melee
            ? [Slot.RightHand, Slot.LeftHand, Slot.Backpack]
            : [Slot.Belt, Slot.RightShoulder, Slot.LeftShoulder, Slot.RightLeg, Slot.LeftLeg, Slot.Backpack];

        foreach (var slot in order)
        {
            var cells = catalog.Layout(slot).Cells;
            for (int y = 0; y < cells.Count; y++)
                for (int x = 0; x < cells[y].Length; x++)
                    if (Fits(catalog, item, slot, x, y))
                    {
                        Put(item, slot, x, y);
                        return true;
                    }
        }

        return false;
    }

    internal void Put(Item item, Slot slot, int x, int y) => _items.Add(new Placed(item, slot, x, y));

    internal void Remove(Item item) => _items.RemoveAll(p => p.Item == item);
}

/// <summary>The weapon numbers and item catalogue a battle uses.</summary>
public sealed record Armory(IReadOnlyDictionary<string, Weapon> Weapons, ItemCatalog Items);
