using System.Linq;
using Nightwatch.Core;
using Xunit;

public class AlienAiTests
{
    private static UnitType Wisp => Maps.Roster().Aliens[0];

    private static Battle Farm(ulong seed) => Battle.Start(
        BattleMap.Load(Maps.Data("terrain.json"), Maps.Data("maps/farm.json"), "farm"),
        Maps.Roster(), Maps.Rules(), Maps.Weapons(), 3, seed);

    [Fact]
    public void AlienShootsASoldierItSees()
    {
        var battle = new Battle(Maps.From(["...", "...", "...", "...", "...", "..."]),
            [new Unit(1, Maps.Soldier(reactions: 0), new(1, 5, 0)), new Unit(2, Wisp, new(1, 0, 0), Faction.Alien)],
            Maps.Rules(), Maps.Weapons());

        var events = battle.EndTurn();

        Assert.Equal(2, events.OfType<Fired>().First().Unit.Number);
    }

    [Fact]
    public void IdleSquadIsFoundSoEveryBattleMovesTowardsAnEnd()
    {
        for (ulong seed = 1; seed <= 10; seed++)
        {
            var battle = Farm(seed);
            var fired = false;
            for (int turn = 0; turn < 30 && !fired; turn++) fired = battle.EndTurn().OfType<Fired>().Any();
            Assert.True(fired);
        }
    }

    [Fact]
    public void TheSameSeedGivesTheSameBattle()
    {
        static string Run()
        {
            var battle = Farm(42);
            for (int turn = 0; turn < 15; turn++) battle.EndTurn();
            return string.Join(";", battle.Units.Select(u => $"{u.Position} {u.Health}"));
        }

        Assert.Equal(Run(), Run());
    }
}
