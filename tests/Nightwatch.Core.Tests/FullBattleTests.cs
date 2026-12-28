using System;
using System.Linq;
using Nightwatch.Core;
using Xunit;

public class FullBattleTests
{
    /// <summary>A crude stand-in for the player: shoot what is seen, otherwise close in on an alien.</summary>
    private static void PlayTurn(Battle battle)
    {
        foreach (var soldier in battle.Units.Where(u => u.Faction == Faction.Player))
            for (int action = 0; action < 40 && soldier.Alive && battle.Winner is null; action++)
            {
                var aliens = battle.Units.Where(u => u.Faction == Faction.Alien && u.Alive)
                    .OrderBy(a => Math.Abs(a.Position.X - soldier.Position.X) + Math.Abs(a.Position.Y - soldier.Position.Y))
                    .ToList();
                if (battle.AmmoOf(soldier) == 0 && !battle.Reload(soldier)) break;

                var target = aliens.FirstOrDefault(a => Sight.CanSee(battle, soldier, a));
                if (target is not null)
                {
                    if (battle.Fire(soldier, target, FireModeKind.Snap).Count == 0) break;
                    continue;
                }

                var step = aliens
                    .SelectMany(a => new[] { -1, 1 }.Select(d => a.Position with { X = a.Position.X + d }))
                    .Select(p => battle.PlanMove(soldier, p))
                    .FirstOrDefault(path => path is not null)?[0];
                if (step is null || battle.Move(soldier, step.Value.To).Count == 0) break;
            }
    }

    [Fact]
    public void BattlesReachAWinnerAndBothSidesCanWin()
    {
        var wins = new int[2];
        for (ulong seed = 1; seed <= 30; seed++)
        {
            var battle = Battle.Start(
                BattleMap.Load(Maps.Data("terrain.json"), Maps.Data("maps/farm.json"), "farm"),
                Maps.Roster(), Maps.Rules(), Maps.Armory(), 3, seed);

            for (int turn = 0; turn < 60 && battle.Winner is null; turn++)
            {
                PlayTurn(battle);
                battle.EndTurn();
            }

            // With every clip empty the player has to abort.
            if (battle.Winner is null)
            {
                Assert.True(battle.Units.Where(u => u.Alive)
                    .All(u => u.Inventory.Items.Where(p => p.Item.Def.Kind is ItemKind.Weapon or ItemKind.Clip).All(p => p.Item.Rounds == 0)));
                battle.Abort();
            }

            wins[(int)battle.Winner!.Value]++;
        }

        Console.WriteLine($"soldiers won {wins[0]}, aliens won {wins[1]}");
        Assert.True(wins[0] > 0 && wins[1] > 0);
    }
}
