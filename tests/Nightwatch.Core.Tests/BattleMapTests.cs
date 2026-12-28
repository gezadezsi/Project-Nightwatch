using Nightwatch.Core;
using Xunit;

public class BattleMapTests
{
    [Fact]
    public void TestBuildingLoadsWithTwoLevels()
    {
        var map = BattleMap.Load(Maps.Data("terrain.json"), Maps.Data("maps/test-building.json"), "test-building");
        Assert.Equal((14, 12, 2), (map.Width, map.Depth, map.Levels));
        Assert.Equal("stairs", map[new Position(6, 3, 0)].Id);
        Assert.Equal("landing", map[new Position(6, 3, 1)].Id);
    }

    [Fact]
    public void WallsAndAirAreBlocked()
    {
        var map = Maps.From([".# "]);
        Assert.True(map.Walkable(new Position(0, 0, 0)));
        Assert.False(map.Walkable(new Position(1, 0, 0)));
        Assert.False(map.Walkable(new Position(2, 0, 0)));
    }

    [Fact]
    public void UnknownSymbolIsRejected()
    {
        var error = Assert.Throws<DataException>(() => Maps.From([".?"]));
        Assert.Contains("'?'", error.Message);
    }
}
