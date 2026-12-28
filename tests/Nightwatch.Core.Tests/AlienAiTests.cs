using System.Linq;
using Nightwatch.Core;
using Xunit;

public class AlienAiTests
{
    private static UnitType Wisp => Maps.Roster().Aliens[0];

    private static Battle Farm(ulong seed) => Battle.Start(
        BattleMap.Load(Maps.Data("terrain.json"), Maps.Data("maps/farm.json"), "farm"),
        Maps.Roster(), Maps.Rules(), Maps.Armory(), 3, seed);

    [Fact]
    public void AlienShootsASoldierItSees()
    {
        var battle = new Battle(Maps.From(["...", "...", "...", "...", "...", "..."]),
            [new Unit(1, Maps.Soldier(reactions: 0), new(1, 5, 0)), new Unit(2, Wisp, new(1, 0, 0), Faction.Alien)],
            Maps.Rules(), Maps.Armory());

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

public class AlienTacticsTests
{
    private static UnitType Wisp => Maps.Roster().Aliens[0];

    [Fact]
    public void AliensThrowAGrenadeAtSoldiersWhoBunchUp()
    {
        var battle = new Battle(Maps.From(Enumerable.Repeat(".....", 12).ToArray()),
            [
                new Unit(1, Maps.Soldier(reactions: 0, health: 200), new(1, 11, 0)),
                new Unit(2, Maps.Soldier(reactions: 0, health: 200), new(2, 11, 0)),
                new Unit(3, Wisp, new(1, 0, 0), Faction.Alien),
            ],
            Maps.Rules(), Maps.Armory(), new GameRandom(1));

        var thrown = false;
        for (int turn = 0; turn < 6 && !thrown; turn++)
            thrown = battle.EndTurn().OfType<Thrown>().Any(t => t.Item == "alien_grenade");

        Assert.True(thrown);
    }

    [Fact]
    public void AnAlienDucksOutOfSightAfterShooting()
    {
        var battle = new Battle(Maps.From([".....", ".....", ".....", "..#..", ".....", ".....", ".....", "....."]),
            [
                new Unit(1, Maps.Soldier(reactions: 0, health: 200), new(1, 7, 0)),
                new Unit(2, Wisp with { Kit = [] }, new(1, 1, 0), Faction.Alien),
            ],
            Maps.Rules(), Maps.Armory(), new GameRandom(3));

        Assert.True(battle.EndTurn().OfType<Fired>().Any());
        Assert.False(Sight.CanSee(battle, battle.Units[0], battle.Units[1]));
    }
}

public class SkitterTests
{
    [Fact]
    public void ASkitterRunsUpAndStrikes()
    {
        var skitter = Maps.Roster().Aliens.Single(a => a.Id == "skitter");
        var battle = new Battle(Maps.From(Enumerable.Repeat("...", 7).ToArray()),
            [
                new Unit(1, Maps.Soldier(reactions: 0, health: 200), new(1, 6, 0)),
                new Unit(2, skitter, new(1, 0, 0), Faction.Alien),
            ],
            Maps.Rules(), Maps.Armory(), new GameRandom(2));

        var strikes = battle.EndTurn().OfType<Struck>().ToList();

        Assert.True(strikes.Count > 0);
        Assert.True(battle.Units[0].Health < 200);
    }
}
