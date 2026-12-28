using System.Linq;
using Nightwatch.Core;
using Xunit;

public class HazardTests
{
    private static readonly string Row = new('.', 15);

    [Fact]
    public void SmokeHidesAnAlienAndFadesInTime()
    {
        var battle = new Battle(
            Maps.From([Row, Row, Row, Row, Row, Row, Row]),
            [
                new Unit(1, Maps.Soldier(reactions: 0) with { Throwing = 100, Kit = ["smoke_grenade"] }, new(2, 3, 0)),
                new Unit(2, Maps.Soldier(reactions: 0, health: 500), new(14, 3, 0), Faction.Alien),
            ],
            Maps.Rules(), Maps.Armory());
        var soldier = battle.Units[0];
        battle.TurnTo(soldier, new(14, 3, 0));
        Assert.Contains(2, battle.SeenAliens);

        var grenade = soldier.Inventory.Items.First(p => p.Item.Def.Id == "smoke_grenade").Item;
        battle.MoveItem(soldier, grenade, Slot.LeftHand);
        battle.Prime(soldier, 0);
        battle.Throw(soldier, new(7, 3, 0));
        battle.EndTurn();

        Assert.True(battle.Smoke.Count() > 10);
        Assert.False(Sight.CanSee(battle, soldier, battle.Units[1]));

        for (int turn = 0; turn < 25; turn++) battle.EndTurn();
        Assert.Equal(0, battle.Smoke.Count());
    }
}
