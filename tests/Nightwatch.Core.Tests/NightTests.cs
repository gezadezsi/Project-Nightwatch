using System.Linq;
using Nightwatch.Core;
using Xunit;

public class NightTests
{
    private static Battle Start() => new(
        Maps.From(Enumerable.Repeat("...", 16).ToArray()),
        [
            new Unit(1, Maps.Soldier(reactions: 0) with { Kit = ["flare"] }, new(1, 15, 0)),
            new Unit(2, Maps.Soldier(reactions: 0), new(1, 1, 0), Faction.Alien),
        ],
        Maps.Rules(), Maps.Armory());

    [Fact]
    public void TheDarkHidesDistantAliensUntilAFlareLandsNearThem()
    {
        var battle = Start();
        var soldier = battle.Units[0];
        Assert.True(battle.SeenAliens.Contains(2));

        battle.Night = true;
        Assert.False(battle.SeenAliens.Contains(2));
        // The alien still sees as far as by day.
        Assert.Equal(battle.Rules.SightRange, battle.SightRangeTo(battle.Units[1], soldier.Position));

        var flare = soldier.Inventory.Items.First(p => p.Item.Def.Id == "flare").Item;
        Assert.True(battle.MoveItem(soldier, flare, Slot.LeftHand));
        Assert.True(battle.Throw(soldier, new(1, 4, 0)).Count > 0);

        Assert.True(battle.Lit(battle.Units[1].Position));
        Assert.True(battle.SeenAliens.Contains(2));
    }
}
