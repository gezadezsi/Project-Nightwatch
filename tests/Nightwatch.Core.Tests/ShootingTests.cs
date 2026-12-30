using System.Linq;
using Nightwatch.Core;
using Xunit;

public class ShootingTests
{
    private static Battle Duel(ulong seed, Faction second = Faction.Alien) => new(
        Maps.From(["...", "...", "...", "..."]),
        [new Unit(1, Maps.Soldier(firing: 60), new(1, 3, 0)), new Unit(2, Maps.Soldier(reactions: 0), new(1, 0, 0), second)],
        Maps.Rules(), Maps.Armory(), new GameRandom(seed));

    [Fact]
    public void AccuracyCombinesSkillModeAndKneeling()
    {
        var battle = Duel(1);
        var soldier = battle.Units[0];
        var aimed = battle.WeaponOf(soldier)!.Aimed;

        Assert.Equal(66, (int)System.Math.Round(Shooting.Accuracy(battle.Rules, soldier, aimed) * 100));
        battle.ToggleKneel(soldier);
        Assert.Equal(76, (int)System.Math.Round(Shooting.Accuracy(battle.Rules, soldier, aimed) * 100));
    }

    [Fact]
    public void FiringCostsAShareOfFullTuAndOneRound()
    {
        var battle = Duel(1);
        var soldier = battle.Units[0];

        var events = battle.Fire(soldier, battle.Units[1], FireModeKind.Snap);

        Assert.Equal(55 - 13, soldier.Tu);
        Assert.Equal(19, battle.AmmoOf(soldier));
        // A new turn, so there is TU for the second reload.
        battle.EndTurn();
        battle.EndTurn();
        Assert.Equal(1, events.OfType<Fired>().Count());
    }

    [Fact]
    public void AutoFireShootsThreeTimes()
    {
        var battle = Duel(3);
        battle.Fire(battle.Units[0], battle.Units[1], FireModeKind.Auto);
        Assert.True(battle.AmmoOf(battle.Units[0]) >= 17);
        Assert.Equal(55 - 19, battle.Units[0].Tu);
    }

    [Fact]
    public void CloseShotsUsuallyHitAndDamageStaysWithinTheRoll()
    {
        int hits = 0;
        for (ulong seed = 1; seed <= 200; seed++)
        {
            var battle = Duel(seed);
            var shot = battle.Fire(battle.Units[0], battle.Units[1], FireModeKind.Aimed).OfType<Fired>().Single();
            if (shot.Hit is null) continue;
            hits++;
            // Rifle power 30, up to 200%, less 12 front armour.
            Assert.True(shot.Damage >= 0 && shot.Damage <= 48);
        }

        Assert.True(hits > 150);
    }

    [Fact]
    public void ReloadingRefillsTheClipForTu()
    {
        var battle = Duel(1);
        var soldier = battle.Units[0];
        battle.Fire(soldier, battle.Units[1], FireModeKind.Snap);

        Assert.True(battle.Reload(soldier));
        Assert.Equal(20, battle.AmmoOf(soldier));
        Assert.Equal(55 - 13 - 15, soldier.Tu);
        // The part-used clip stays with the soldier.
        Assert.Contains(19, soldier.Inventory.Items.Select(p => p.Item.Rounds));
    }

    [Fact]
    public void ReloadingTakesTheFullestSpareClip()
    {
        var battle = Duel(1);
        var soldier = battle.Units[0];
        // Leave the first spare part used, with a full one behind it.
        battle.Fire(soldier, battle.Units[1], FireModeKind.Snap);
        Assert.True(battle.Reload(soldier));
        battle.Fire(soldier, battle.Units[1], FireModeKind.Snap);
        Assert.Equal(19, battle.AmmoOf(soldier));
        // A new turn, so there is TU for the second reload.
        battle.EndTurn();
        battle.EndTurn();

        Assert.True(battle.Reload(soldier));
        Assert.Equal(20, battle.AmmoOf(soldier));
    }

    [Fact]
    public void ArmourSideDependsOnWhereTheTargetLooks()
    {
        var target = Duel(1).Units[1];
        Assert.Equal(ArmourSide.Front, Shooting.SideHit(target, new(1, 3, 0)));
        Assert.Equal(ArmourSide.Sides, Shooting.SideHit(target, new(3, 0, 0)));
        // The target looks south, so a shot from the north hits its back.
        var behind = new Unit(3, Maps.Soldier(), new(1, 2, 0), Faction.Alien);
        Assert.Equal(ArmourSide.Rear, Shooting.SideHit(behind, new(1, 0, 0)));
    }
}
