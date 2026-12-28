using System.Linq;
using Nightwatch.Core;
using Xunit;

public class InventoryTests
{
    private static Battle Start(int strength = 30) => new(
        Maps.From(["...", "...", "..."]),
        [new Unit(1, Maps.Soldier() with { Strength = strength }, new(1, 1, 0))],
        Maps.Rules(), Maps.Armory());

    [Fact]
    public void RecruitStartsWithALoadedRifleAndSpareClips()
    {
        var battle = Start();
        var unit = battle.Units[0];

        Assert.Equal("rifle", battle.ReadyWeapon(unit)!.Def.Id);
        Assert.Equal(20, battle.AmmoOf(unit));
        Assert.Equal(8 + 3 + 3 + 3, unit.Inventory.Weight);
    }

    [Fact]
    public void CarryingMoreThanStrengthCutsTu()
    {
        Assert.Equal(55, Start(17).Units[0].MaxTu);
        Assert.Equal(55 * 8 / 17, Start(8).Units[0].MaxTu);
    }

    [Fact]
    public void MovingAnItemCostsTuAndItCanBePickedUpAgain()
    {
        var battle = Start();
        var unit = battle.Units[0];
        var rifle = battle.ReadyWeapon(unit)!;

        Assert.True(battle.MoveItem(unit, rifle, Slot.Ground));
        Assert.Equal(55 - 2, unit.Tu);
        Assert.Contains(rifle, battle.GroundAt(unit.Position));

        Assert.True(battle.MoveItem(unit, rifle, Slot.RightHand));
        Assert.Equal(55 - 2 - 8, unit.Tu);
    }

    [Fact]
    public void ItemsNeedFreeCells()
    {
        var battle = Start();
        var unit = battle.Units[0];
        var rifle = battle.ReadyWeapon(unit)!;

        Assert.False(battle.MoveItem(unit, rifle, Slot.Belt));
        Assert.True(battle.MoveItem(unit, rifle, Slot.Backpack, 2, 0));
        var clip = unit.Inventory.Items.First(p => p.Item.Def.Kind == ItemKind.Clip).Item;
        Assert.False(battle.MoveItem(unit, clip, Slot.Backpack, 2, 1));
    }

    [Fact]
    public void EquippingTakesFromTheSupplyForFree()
    {
        var battle = Start();
        var unit = battle.Units[0];
        var clip = battle.Supply.First(i => i.Def.Id == "rifle_clip");

        Assert.True(battle.Equip(unit, clip, Slot.Backpack));
        Assert.Equal(55, unit.Tu);
        Assert.False(battle.Supply.Contains(clip));
    }
}
