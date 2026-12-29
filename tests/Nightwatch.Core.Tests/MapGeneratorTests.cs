using System;
using System.Linq;
using Nightwatch.Core;
using Xunit;

public class MapGeneratorTests
{
    private static MissionBook Book() => MissionBook.Load(Maps.Data("blocks.json"), Maps.Data("missions.json"));

    private static Battle Start(string mission, ulong seed) => Battle.Start(
        Book(), mission, Maps.Data("terrain.json"), Maps.Roster(), Maps.Rules(), Maps.Armory(), seed);

    [Fact]
    public void EveryStartCanBeWalkedToFromTheTransport()
    {
        var book = Book();
        foreach (var mission in book.Missions)
            for (ulong seed = 1; seed <= 100; seed++)
            {
                var plan = MapGenerator.Generate(book, mission, Maps.Data("terrain.json"), new GameRandom(seed));
                var empty = new Battle(plan.Map, [], Maps.Rules(), Maps.Armory());
                var reach = Pathfinder.Reach(empty, new Unit(1, Maps.Soldier(), plan.Map.Spawns[0]), plan.Map.Spawns[0], int.MaxValue);

                var cut = plan.Map.Spawns.Skip(1).Concat(plan.Map.AlienSpawns).Where(p => !reach.ContainsKey(p)).ToList();
                if (cut.Count > 0) throw new Exception($"{mission.Id} seed {seed}: cannot reach {cut[0]}");
                Assert.Equal(8, plan.Map.Spawns.Count);
                Assert.True(plan.Map.AlienSpawns.Count >= mission.Aliens.Max);
            }
    }

    [Fact]
    public void TheSameSeedGivesTheSameMapAndOtherSeedsDiffer()
    {
        static string Layout(ulong seed)
        {
            var map = Start("landed", seed).Map;
            return string.Concat(from y in Enumerable.Range(0, map.Depth)
                                 from x in Enumerable.Range(0, map.Width)
                                 select map[new Position(x, y, 0)].Symbol);
        }

        Assert.Equal(Layout(5), Layout(5));
        Assert.Equal(10, Enumerable.Range(1, 10).Select(s => Layout((ulong)s)).Distinct().Count());
    }

    [Fact]
    public void MissionsPlayForManyTurnsWithoutTrouble()
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var slowest = TimeSpan.Zero;
        foreach (var mission in Book().Missions)
            for (ulong seed = 1; seed <= 4; seed++)
            {
                var battle = Start(mission.Id, seed);
                for (int turn = 0; turn < 25 && battle.Winner is null; turn++)
                {
                    var before = clock.Elapsed;
                    battle.EndTurn();
                    if (clock.Elapsed - before > slowest) slowest = clock.Elapsed - before;
                }
            }

        Console.WriteLine($"slowest alien turn {slowest.TotalMilliseconds:0} ms");
    }
}

public class WreckTests
{
    [Fact]
    public void ACrashSiteHasFiresAndFewerAliens()
    {
        var book = MissionBook.Load(Maps.Data("blocks.json"), Maps.Data("missions.json"));
        int landed = 0, crashed = 0, fires = 0;
        for (ulong seed = 1; seed <= 30; seed++)
            foreach (var mission in new[] { "landed", "crashed" })
            {
                var battle = Battle.Start(book, mission, Maps.Data("terrain.json"), Maps.Roster(), Maps.Rules(), Maps.Armory(), seed);
                var aliens = battle.Units.Count(u => u.Faction == Faction.Alien);
                if (mission == "landed") landed += aliens;
                else
                {
                    crashed += aliens;
                    fires += battle.Fires.Count();
                }
            }

        Assert.True(crashed < landed);
        Assert.True(fires > 0);
    }
}

public class TerrorTests
{
    private static Battle Start(ulong seed) => Battle.Start(
        MissionBook.Load(Maps.Data("blocks.json"), Maps.Data("missions.json")), "terror",
        Maps.Data("terrain.json"), Maps.Roster(), Maps.Rules(), Maps.Armory(), seed);

    [Fact]
    public void ATownHasCiviliansWhoCanDieButDoNotDecideTheBattle()
    {
        var lost = 0;
        for (ulong seed = 1; seed <= 5; seed++)
        {
            var battle = Start(seed);
            var civilians = battle.Units.Where(u => u.Faction == Faction.Civilian).ToList();
            Assert.True(civilians.Count >= 8);
            Assert.True(battle.Winner is null);
            for (int turn = 0; turn < 12 && battle.Winner is null; turn++) battle.EndTurn();
            lost += civilians.Count(c => !c.Alive);
        }

        Assert.True(lost > 0);
    }
}
