using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Nightwatch.Core;

namespace Nightwatch.Game;

/// <summary>The soldier's kit along the bottom of the screen: a click on an item offers what it can do.</summary>
public partial class BattleScene
{
    private PanelContainer? _itemMenu;
    private Item? _menuItem;

    private static Item? Carried(Unit unit, ItemKind kind) => unit.Inventory.Items
        .OrderBy(p => p.Slot is Slot.RightHand or Slot.LeftHand ? 0 : 1)
        .Select(p => p.Item).FirstOrDefault(i => i.Def.Kind == kind);

    /// <summary>Everything carried; like items share a button.</summary>
    private void UpdateCarried()
    {
        foreach (var child in _carried.GetChildren())
        {
            _carried.RemoveChild(child);
            child.QueueFree();
        }

        if (_selected is null || _selected.Machine) return;
        var groups = _selected.Inventory.Items
            .OrderBy(p => p.Slot)
            .GroupBy(p => (p.Item.Def.Id, Primed: p.Item.Def.Primed && p.Item.Timer >= 0));
        var shown = groups.Take(10).ToList();
        _carried.Columns = Math.Max(1, (shown.Count + 1) / 2);
        foreach (var group in shown)
        {
            var item = group.First().Item;
            var button = new Button
            {
                FocusMode = Control.FocusModeEnum.None,
                CustomMinimumSize = new Vector2(48, 45),
                TooltipText = _text.Text($"item.{item.Def.Id}"),
            };
            Round(button, 10);
            Style.Icon(button, $"item_{item.Def.Id}", 38);
            button.IconAlignment = HorizontalAlignment.Center;
            if (group.Count() > 1)
            {
                var count = new Label { Text = $"x{group.Count()}", MouseFilter = Control.MouseFilterEnum.Ignore };
                count.AddThemeFontSizeOverride("font_size", 13);
                button.AddChild(count);
                count.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomRight, Control.LayoutPresetMode.Minsize, 4);
            }

            button.Pressed += () =>
            {
                var shut = _menuItem == item;
                CloseItemMenu();
                if (!shut && !_busy) OpenItemMenu(item);
            };
            _carried.AddChild(button);
        }
    }

    private void CloseItemMenu()
    {
        _itemMenu?.QueueFree();
        _itemMenu = null;
        _menuItem = null;
    }

    private void OpenItemMenu(Item item)
    {
        var rows = new VBoxContainer();
        rows.AddThemeConstantOverride("separation", 4);
        var title = new Label { Text = _text.Text($"item.{item.Def.Id}") };
        title.AddThemeColorOverride("font_color", new Color("e8c45a"));
        rows.AddChild(title);

        foreach (var (label, enabled, action) in ActionsFor(_selected!, item))
        {
            var button = new Button { Text = label, Disabled = !enabled, FocusMode = Control.FocusModeEnum.None, CustomMinimumSize = new Vector2(240, 36) };
            Round(button, 10);
            button.Pressed += () =>
            {
                CloseItemMenu();
                action();
            };
            rows.AddChild(button);
        }

        _itemMenu = new PanelContainer();
        _itemMenu.AddThemeStyleboxOverride("panel", Flat(new Color(.06f, .07f, .05f, .9f), 14, new Color(.55f, .51f, .37f, .7f), 2, 8));
        _itemMenu.AddChild(rows);
        _menuItem = item;
        _layer.AddChild(_itemMenu);
        // Just above the bar, over the items.
        _itemMenu.SetAnchorsPreset(Control.LayoutPreset.BottomLeft);
        _itemMenu.GrowVertical = Control.GrowDirection.Begin;
        _itemMenu.OffsetLeft = _itemMenu.OffsetRight = _bar.GlobalPosition.X;
        _itemMenu.OffsetTop = _itemMenu.OffsetBottom = -(_bar.Size.Y + 18);
    }

    private IEnumerable<(string Label, bool Enabled, Action Do)> ActionsFor(Unit unit, Item item)
    {
        var free = _battle.HandFor(unit, item) is not null;
        var draw = _battle.DrawCost(unit, item);
        bool Affords(int tu) => free && unit.Tu >= tu;
        var name = _text.Text($"item.{item.Def.Id}");
        var weapon = _battle.ReadyWeapon(unit);

        if (item.Def.Throwable)
        {
            var cost = _battle.QuickThrowCost(unit, item);
            yield return (free ? _text.Text("throw.throw", name, cost) : _text.Text("throw.hands", name), Affords(cost), () => ChooseThrow(item));
            if (item.Def.Primed && item.Timer < 0 && _battle.HeldThrowable(unit) == item)
            {
                var prime = _battle.PrimeCost(unit);
                yield return (_text.Text("throw.now", prime), unit.Tu >= prime, () => Prime(0));
                yield return (_text.Text("throw.later", prime), unit.Tu >= prime, () => Prime(1));
            }
        }

        switch (item.Def.Kind)
        {
            case ItemKind.Medikit:
                var tu = draw + _battle.Rules.MedikitTu;
                foreach (var (key, use, left) in new[]
                {
                    ("aid.heal", MedikitUse.Heal, item.Heals), ("aid.stimulant", MedikitUse.Stimulant, item.Stimulants),
                    ("aid.painkiller", MedikitUse.Painkiller, item.Painkillers),
                })
                    yield return (_text.Text(key, left, tu), left > 0 && Affords(tu), () => ChooseAid(use, item));
                break;
            case ItemKind.Melee:
                var stun = draw + _battle.StunRodCost(unit);
                yield return (_text.Text("aid.stun", stun), Affords(stun), () => ChooseStun(item));
                break;
            case ItemKind.Scanner:
                var scan = draw + _battle.ScanCost(unit);
                yield return (_text.Text("aid.scan", scan), Affords(scan), () => Scan(item));
                break;
            case ItemKind.Probe:
                var probe = draw + _battle.ProbeCost(unit);
                var known = _battle.Usable(unit, item);
                yield return (known ? _text.Text("aid.probe", probe) : _text.Text("battle.locked"), known && Affords(probe), () => ChooseProbe(item));
                break;
            case ItemKind.Amp when unit.Type.PsiSkill <= 0:
                yield return (_text.Text("psi.untrained"), false, () => { });
                break;
            case ItemKind.Amp:
                var mind = draw + _battle.PsiCost(unit);
                yield return (_text.Text("psi.panic", mind), Affords(mind), () => ChoosePsi(PsiAttackKind.Panic, item));
                yield return (_text.Text("psi.control", mind), Affords(mind), () => ChoosePsi(PsiAttackKind.Control, item));
                break;
            case ItemKind.Weapon or ItemKind.Clip when weapon?.Def.Clip is { } clip && (item == weapon || item.Def.Id == clip):
                yield return (_reloadButton.Text, !_reloadButton.Disabled, Reload);
                break;
        }

        yield return (_text.Text("battle.inventory"), true, ToggleInventory);
    }
}
