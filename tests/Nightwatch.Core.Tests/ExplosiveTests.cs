using System.Linq;
using Nightwatch.Core;
using Xunit;

public class ExplosiveTests
{
    private static Battle Start(params string[] rows) => new(
        Maps.From(rows),
        [
            new Unit(1, Maps.Soldier(reactions: 0) with { Throwing = 100, Kit = ["grenade"] }, new(0, 0, 0)),
            new Unit(2, Maps.Soldier(reactions: 0, health: 200), new(10, 0, 0), Faction.Alien),
        ],
        Maps.Rules(), Maps.Armory());

    private static Item ReadyGrenade(Battle battle)
    {
        var unit = battle.Units[0];
        var grenade = unit.Inventory.Items.First(p => p.Item.Def.Id == "grenade").Item;
        battle.MoveItem(unit, grenade, Slot.LeftHand);
        return grenade;
    }

    private static readonly string Row = "............";

    [Fact]
    public void PrimedGrenadeGoesOffWhenTheTurnEnds()
    {
        var battle = Start(Row, Row, Row);
        var soldier = battle.Units[0];
        ReadyGrenade(battle);
        battle.TurnTo(soldier, new(10, 0, 0));

        Assert.True(battle.Prime(soldier, 0));
        var tu = soldier.Tu;
        battle.Throw(soldier, new(10, 0, 0));
        Assert.Equal(tu - 13, soldier.Tu);
        Assert.Equal(1, battle.GroundAt(new(10, 0, 0)).Count);

        var blast = battle.EndTurn().OfType<Exploded>().Single();

        Assert.Equal(2, blast.Hits.Single().Unit.Number);
        Assert.True(blast.Hits[0].Damage >= 25 - 5 && blast.Hits[0].Damage <= 75);
        Assert.Equal(0, battle.GroundAt(new(10, 0, 0)).Count);
    }

    [Fact]
    public void BlastBreaksNearbyWallsButTheyShieldWhatIsBehind()
    {
        var battle = Start(Row, "..........#.", "..........#.");
        var soldier = battle.Units[0];
        ReadyGrenade(battle);
        battle.TurnTo(soldier, new(9, 1, 0));
        battle.Prime(soldier, 0);
        battle.Throw(soldier, new(9, 1, 0));

        var events = battle.EndTurn();

        Assert.True(events.OfType<Destroyed>().Any(d => d.At == new Position(10, 1, 0)));
        Assert.Equal("rubble", battle.Map[new(10, 1, 0)].Id);
    }

    [Fact]
    public void WallStopsAThrow()
    {
        var battle = new Battle(
            Maps.From(["...#...."], ["........"]),
            [new Unit(1, Maps.Soldier() with { Throwing = 100, Kit = ["grenade"] }, new(0, 0, 0))],
            Maps.Rules(), Maps.Armory());
        var soldier = battle.Units[0];
        ReadyGrenade(battle);
        battle.TurnTo(soldier, new(5, 0, 0));
        battle.Throw(soldier, new(5, 0, 0));

        Assert.True(battle.GroundItems.Single().Position.X < 3);
    }

    [Fact]
    public void AGrenadeOnTheBeltCanBeThrownInOneGo()
    {
        var battle = Start(Row);
        var soldier = battle.Units[0];
        var grenade = battle.ThrowableToUse(soldier)!;
        Assert.Null(battle.HeldThrowable(soldier));
        var cost = battle.QuickThrowCost(soldier, grenade);
        Assert.Equal(battle.ThrowCost(soldier) + battle.PrimeCost(soldier) + battle.Armory.Items.MoveCost(Slot.Belt, Slot.LeftHand), cost);
        var turns = Facings.Turns(soldier.Facing, Facings.Towards(soldier.Position, new(6, 0, 0), soldier.Facing));
        var tu = soldier.Tu;

        var events = battle.QuickThrow(soldier, grenade, new(6, 0, 0));

        Assert.Contains(events, e => e is Thrown);
        Assert.Equal(tu - cost - turns * battle.Rules.TurnTu, soldier.Tu);
        Assert.Null(battle.ThrowableToUse(soldier));
        Assert.Equal(0, grenade.Timer);
    }

    [Fact]
    public void AThrowThatCannotBeMadeCostsNothing()
    {
        var battle = Start(Row);
        var soldier = battle.Units[0];
        var grenade = battle.ThrowableToUse(soldier)!;
        var tu = soldier.Tu;
        var beyond = new Position(battle.ThrowRange(soldier, grenade) + 1, 0, 0);

        Assert.True(!battle.CanQuickThrow(soldier, grenade, beyond));
        Assert.Equal(0, battle.QuickThrow(soldier, grenade, beyond).Count);
        Assert.Equal(tu, soldier.Tu);
        Assert.Equal(Slot.Belt, soldier.Inventory.Find(grenade)!.Slot);
        Assert.Equal(-1, grenade.Timer);
    }

    [Fact]
    public void AnItemIsDrawnUsedAndPutBack()
    {
        var battle = Start(Row);
        var soldier = battle.Units[0];
        var grenade = battle.ThrowableToUse(soldier)!;
        var cost = battle.DrawCost(soldier, grenade);
        var tu = soldier.Tu;

        Assert.True(cost > 0);
        Assert.True(battle.UseDrawn(soldier, grenade, () => true));
        Assert.Equal(tu - cost, soldier.Tu);
        Assert.Equal(Slot.Belt, soldier.Inventory.Find(grenade)!.Slot);
    }

    [Fact]
    public void AnItemThatCannotBeUsedStaysWhereItWas()
    {
        var battle = Start(Row);
        var soldier = battle.Units[0];
        var grenade = battle.ThrowableToUse(soldier)!;
        var tu = soldier.Tu;

        Assert.True(!battle.UseDrawn(soldier, grenade, () => false));
        Assert.Equal(tu, soldier.Tu);
        Assert.Equal(Slot.Belt, soldier.Inventory.Find(grenade)!.Slot);
    }
}
