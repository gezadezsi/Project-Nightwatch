using System.Linq;
using Nightwatch.Core;
using Xunit;

public class MovementTests
{
    private static readonly UnitType Soldier = Maps.Soldier();

    private static Battle Start(BattleMap map, params Position[] at) =>
        new(map, at.Select((p, i) => new Unit(i + 1, Soldier, p)).ToList(), Maps.Rules(), Maps.Weapons());

    [Fact]
    public void StraightAndDiagonalStepsCostTuAndHalfAsEnergy()
    {
        var battle = Start(Maps.From(["...", "..."]), new Position(0, 0, 0));
        var unit = battle.Units[0];

        battle.Move(unit, new Position(1, 0, 0));
        Assert.Equal((51, 53), (unit.Tu, unit.Energy));

        battle.Move(unit, new Position(2, 1, 0));
        Assert.Equal((45, 50), (unit.Tu, unit.Energy));
    }

    [Fact]
    public void PathDoesNotCutAWallCorner()
    {
        var battle = Start(Maps.From([".#", ".."]), new Position(0, 0, 0));
        var path = battle.PlanMove(battle.Units[0], new Position(1, 1, 0));
        Assert.Equal(2, path!.Count);
    }

    [Fact]
    public void OtherUnitsBlockTheWay()
    {
        var battle = Start(Maps.From(["..."]), new Position(0, 0, 0), new Position(1, 0, 0));
        Assert.Null(battle.PlanMove(battle.Units[0], new Position(2, 0, 0)));
    }

    [Fact]
    public void StairsLinkTheLevelsBothWays()
    {
        var battle = Start(Maps.From([".S"], [" L"]), new Position(0, 0, 0));
        var unit = battle.Units[0];

        battle.Move(unit, new Position(1, 0, 1));
        Assert.Equal(new Position(1, 0, 1), unit.Position);
        Assert.Equal(55 - 12 - 12, unit.Tu);

        battle.Move(unit, new Position(0, 0, 0));
        Assert.Equal(new Position(0, 0, 0), unit.Position);
    }

    [Fact]
    public void UnitStopsWhenTuRunOutAndEndTurnRefills()
    {
        var battle = Start(Maps.From([new string('.', 30)]), new Position(0, 0, 0));
        var unit = battle.Units[0];

        var steps = battle.Move(unit, new Position(29, 0, 0));
        Assert.Equal(13, steps.Count);
        Assert.Equal((3, 29), (unit.Tu, unit.Energy));

        battle.EndTurn();
        Assert.Equal((55, 47), (unit.Tu, unit.Energy));
    }

    [Fact]
    public void SoldierCanReachTheUpperFloorOfTheTestBuilding()
    {
        var map = BattleMap.Load(Maps.Data("terrain.json"), Maps.Data("maps/test-building.json"), "test-building");
        var battle = Start(map, map.Spawns[0]);
        Assert.NotNull(battle.PlanMove(battle.Units[0], new Position(8, 5, 1)));
    }
}
