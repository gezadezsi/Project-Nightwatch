using System.Linq;
using Nightwatch.Core;
using Xunit;

public class ReactionTests
{
    private static Battle Start(int watcherReactions) => new(
        Maps.From(["...", "...", "...", "...", "..."]),
        [new Unit(1, Maps.Soldier(reactions: 40), new(1, 4, 0)), new Unit(2, Maps.Soldier(reactions: watcherReactions), new(1, 0, 0), Faction.Alien)],
        Maps.Rules(), Maps.Armory());

    [Fact]
    public void AnEventSaysWhoWasDownAtThatMoment()
    {
        var battle = Start(90);
        var step = battle.Move(battle.Units[0], new(1, 3, 0)).First();

        // The first step comes before any shot, whatever happens to the soldier afterwards.
        Assert.True(!step.Down.Contains(1));
    }

    [Fact]
    public void QuickWatcherFiresAtAMovingSoldier()
    {
        var battle = Start(90);
        var events = battle.Move(battle.Units[0], new(1, 3, 0));

        var shot = events.OfType<Fired>().First();
        Assert.Equal(2, shot.Unit.Number);
    }

    [Fact]
    public void SlowWatcherHoldsFireWhileTheSoldierHasTu()
    {
        var battle = Start(20);
        var events = battle.Move(battle.Units[0], new(1, 3, 0));
        Assert.Equal(0, events.OfType<Fired>().Count());
    }

    [Fact]
    public void WatcherLookingAwayDoesNotReact()
    {
        var battle = Start(90);
        battle.TurnTo(battle.Units[1], new Position(1, -1, 0));
        var events = battle.Move(battle.Units[0], new(1, 3, 0));
        Assert.Equal(0, events.OfType<Fired>().Count());
    }

    [Fact]
    public void AUnitHoldingFireDoesNotReact()
    {
        var battle = Start(90);
        battle.Units[1].HoldFire = true;
        var events = battle.Move(battle.Units[0], new(1, 3, 0));
        Assert.Equal(0, events.OfType<Fired>().Count());
    }
}
