using System.Linq;
using Nightwatch.Core;
using Xunit;

public class SightTests
{
    private static Battle Start(BattleMap map, Position soldier, Position alien) => new(map,
        [new Unit(1, Maps.Soldier(), soldier), new Unit(2, Maps.Soldier(reactions: 0), alien, Faction.Alien)], Maps.Rules(), Maps.Weapons());

    private static readonly string Open = "...........";

    [Fact]
    public void SoldierSeesAheadButNotBehind()
    {
        // Soldiers face north.
        var map = Maps.From([Open, Open, Open, Open, Open]);
        Assert.Contains(2, Start(map, new(5, 3, 0), new(5, 0, 0)).SeenAliens);
        Assert.Equal(0, Start(map, new(5, 3, 0), new(5, 4, 0)).SeenAliens.Count);
        Assert.Equal(0, Start(map, new(5, 3, 0), new(0, 2, 0)).SeenAliens.Count);
    }

    [Fact]
    public void WallsBlockSightAndUnexploredTilesStayHidden()
    {
        var battle = Start(Maps.From([".....", "#####", "....."]), new(2, 2, 0), new(2, 0, 0));
        Assert.Equal(0, battle.SeenAliens.Count);
        Assert.True(battle.VisibleTiles.Contains(new Position(2, 1, 0)));
        Assert.False(battle.ExploredTiles.Contains(new Position(2, 0, 0)));
    }

    [Fact]
    public void FloorsHideTheLevelAbove()
    {
        var map = Maps.From(["...", "...", "..."], ["...", "...", "..."]);
        Assert.Equal(0, Start(map, new(1, 2, 0), new(1, 0, 1)).SeenAliens.Count);
    }

    [Fact]
    public void SoldierStopsWhenAnAlienComesIntoSight()
    {
        var battle = Start(Maps.From(["....#..", "....#..", ".......", "#######"]), new(0, 2, 0), new(6, 0, 0));
        battle.TurnTo(battle.Units[0], new Position(6, 2, 0));
        Assert.Equal(0, battle.SeenAliens.Count);

        var events = battle.Move(battle.Units[0], new Position(6, 2, 0));

        Assert.Contains(2, events[^1].SeenAliens);
        Assert.True(battle.Units[0].Position.X < 6);
    }
}
