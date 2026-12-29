using System;
using System.Linq;
using Godot;
using Nightwatch.Core;

namespace Nightwatch.Game;

/// <summary>
/// One unit's slots next to the ground, or the supply before a battle. Click an item to pick it up,
/// then click where it goes.
/// </summary>
public partial class InventoryPanel : VBoxContainer
{
    private const int CellWidth = 92;
    private const int CellHeight = 40;

    private readonly Battle _battle;
    private readonly Localizer _text;
    private readonly bool _equipping;
    private Unit _unit;
    private Item? _held;

    public InventoryPanel(Battle battle, Unit unit, Localizer text, bool equipping)
    {
        _battle = battle;
        _unit = unit;
        _text = text;
        _equipping = equipping;
        Redraw();
    }

    /// <summary>Raised after an item has moved.</summary>
    public event Action? Changed;

    public void ShowUnit(Unit unit)
    {
        _unit = unit;
        _held = null;
        Redraw();
    }

    private void Redraw()
    {
        foreach (var child in GetChildren())
        {
            RemoveChild(child);
            child.QueueFree();
        }

        AddChild(new Label
        {
            Text = _text.Text("inv.header", _unit.Number, _unit.Tu, _unit.MaxTu, _unit.Inventory.Weight, _unit.Type.Strength),
        });
        AddChild(new Label
        {
            Text = _held is null ? _text.Text("inv.pick") : _text.Text("inv.place", Name(_held)),
        });

        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 24);
        AddChild(row);

        var body = Column(row);
        Pair(body, Slot.RightShoulder, Slot.LeftShoulder);
        Pair(body, Slot.RightHand, Slot.LeftHand);
        Pair(body, Slot.RightLeg, Slot.LeftLeg);

        var packs = Column(row);
        Grid(packs, Slot.Belt);
        Grid(packs, Slot.Backpack);

        var floor = Column(row);
        floor.AddChild(new Label { Text = _text.Text(_equipping ? "slot.supply" : "slot.ground") });
        var drop = AddButton(floor, _text.Text(_equipping ? "inv.return" : "inv.drop"), 200);
        drop.Disabled = _held is null || _unit.Inventory.Find(_held) is null;
        drop.Pressed += () => Place(Slot.Ground, 0, 0);

        // A long supply scrolls instead of running off the screen.
        var scroll = new ScrollContainer { CustomMinimumSize = new Vector2(236, 340), HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        floor.AddChild(scroll);
        var list = Column(scroll);
        var lying = _equipping ? _battle.Supply : _battle.GroundAt(_unit.Position);
        // Like items share one line in the supply.
        foreach (var group in lying.GroupBy(i => (i.Def.Id, i.Rounds)))
        {
            var item = group.Contains(_held) ? _held! : group.First();
            var label = group.Count() > 1 ? $"{Name(item)} x{group.Count()}" : Name(item);
            var button = AddButton(list, label, 220);
            Style.Icon(button, $"item_{item.Def.Id}", 56);
            button.Alignment = HorizontalAlignment.Left;
            Mark(button, item);
            button.Pressed += () => Hold(item);
        }
    }

    private string Name(Item item)
    {
        var name = _text.Text($"item.{item.Def.Id}");
        return Count(item) is { Length: > 0 } count ? $"{name} ({count})" : name;
    }

    // Weapons without ammunition show no count.
    private string Count(Item item) =>
        item.Def.Kind == ItemKind.Clip || (item.Def.Kind == ItemKind.Weapon && !_battle.Armory.Weapons[item.Def.Id].Unlimited)
            ? $"{item.Rounds}" : "";

    private static VBoxContainer Column(Container parent)
    {
        var column = new VBoxContainer();
        parent.AddChild(column);
        return column;
    }

    private void Pair(Container parent, Slot right, Slot left)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 16);
        parent.AddChild(row);
        Grid(row, right);
        Grid(row, left);
    }

    private void Grid(Container parent, Slot slot)
    {
        var column = Column(parent);
        column.AddChild(new Label { Text = _text.Text($"slot.{slot.ToString().ToLowerInvariant()}") });

        var layout = _battle.Armory.Items.Layout(slot);
        var grid = new GridContainer { Columns = layout.Cells[0].Length };
        column.AddChild(grid);

        for (int y = 0; y < layout.Cells.Count; y++)
            for (int x = 0; x < layout.Cells[y].Length; x++)
            {
                if (layout.Cells[y][x] != '#')
                {
                    grid.AddChild(new Control { CustomMinimumSize = new Vector2(CellWidth, CellHeight) });
                    continue;
                }

                int cx = x, cy = y;
                var here = _unit.Inventory.Items.FirstOrDefault(p => p.Slot == slot
                    && (layout.IsHand || (cx >= p.X && cx < p.X + p.Item.Def.Width && cy >= p.Y && cy < p.Y + p.Item.Def.Height)));
                var first = here is not null && (layout.IsHand || (here.X == cx && here.Y == cy));
                var button = AddButton(grid, here is null ? "" : first ? Name(here.Item) : "·", layout.IsHand ? 150 : CellWidth);
                if (first)
                {
                    // The picture says what it is; the name stays for those without one, and as a tip.
                    button.TooltipText = Name(here!.Item);
                    Style.Icon(button, $"item_{here.Item.Def.Id}", layout.IsHand ? 80 : 56);
                    if (button.Icon is not null)
                    {
                        button.Text = layout.IsHand ? Name(here.Item) : Count(here.Item);
                        button.IconAlignment = button.Text.Length == 0 ? HorizontalAlignment.Center : HorizontalAlignment.Left;
                    }
                }
                if (here is not null) Mark(button, here.Item);

                button.Pressed += () =>
                {
                    if (_held is null || (here is not null && here.Item != _held))
                    {
                        if (here is not null) Hold(here.Item);
                    }
                    else Place(slot, cx, cy);
                };
            }
    }

    private static Button AddButton(Container parent, string text, int width)
    {
        var button = new Button
        {
            Text = text,
            FocusMode = FocusModeEnum.None,
            ClipText = true,
            CustomMinimumSize = new Vector2(width, CellHeight),
        };
        button.AddThemeFontSizeOverride("font_size", 13);
        parent.AddChild(button);
        return button;
    }

    private void Mark(Button button, Item item) =>
        button.Modulate = item == _held ? new Color("ffd23f") : Colors.White;

    private void Hold(Item item)
    {
        _held = _held == item ? null : item;
        Redraw();
    }

    private void Place(Slot slot, int x, int y)
    {
        if (_held is null) return;
        var moved = _equipping
            ? _battle.Equip(_unit, _held, slot, x, y)
            : _battle.MoveItem(_unit, _held, slot, x, y);
        if (!moved) return;

        _held = null;
        Redraw();
        Changed?.Invoke();
    }
}
