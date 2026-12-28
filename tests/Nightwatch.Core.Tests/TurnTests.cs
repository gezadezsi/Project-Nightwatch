using System.Linq;
using Nightwatch.Core;
using Xunit;

public class TurnTests
{
    private static Battle Start(ulong seed) => Battle.Start(
        BattleMap.Load(Maps.Data("terrain.json"), Maps.Data("maps/test-building.json"), "test-building"),
        Maps.Roster(), Maps.Rules(), Maps.Weapons(), 0, seed);

    [Fact]
    public void RecruitsRollStatsInRangeAndTheSameSeedRepeatsThem()
    {
        var first = Start(7).Units.Select(u => u.Type).ToList();
        Assert.Equal(first, Start(7).Units.Select(u => u.Type).ToList());
        foreach (var type in first)
        {
            Assert.True(type.Tu >= 50 && type.Tu <= 60);
            Assert.True(type.Firing >= 40 && type.Firing <= 70);
        }
    }

    [Fact]
    public void TurningCostsOneTuPerStep()
    {
        var battle = Start(1);
        var unit = battle.Units[0];
        var tu = unit.Tu;

        battle.TurnTo(unit, unit.Position with { X = unit.Position.X - 3 });

        Assert.Equal(Facing.West, unit.Facing);
        Assert.Equal(tu - 2, unit.Tu);
    }

    [Fact]
    public void KneelingCostsTuAndMovingStandsUp()
    {
        var battle = Start(1);
        var unit = battle.Units[0];
        var tu = unit.Tu;

        battle.ToggleKneel(unit);
        Assert.Equal(tu - 4, unit.Tu);

        battle.Move(unit, unit.Position with { X = unit.Position.X - 1 });
        Assert.False(unit.Kneeling);
        Assert.Equal(Facing.West, unit.Facing);
    }
}

public class FarmMapTests
{
    [Fact]
    public void EveryAlienSpawnCanBeReachedOnFoot()
    {
        var map = BattleMap.Load(Maps.Data("terrain.json"), Maps.Data("maps/farm.json"), "farm");
        var battle = new Battle(map, [new Unit(1, Maps.Soldier(), map.Spawns[0])], Maps.Rules(), Maps.Weapons());

        foreach (var spawn in map.AlienSpawns)
            Assert.NotNull(battle.PlanMove(battle.Units[0], spawn));
    }
}
