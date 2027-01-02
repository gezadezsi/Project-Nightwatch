using System.Linq;
using Nightwatch.Core;
using Xunit;

public class ConditionTests
{
    private static Battle Start(ulong seed, int health = 200, params string[] kit) => new(
        Maps.From(["....", "....", "....", "...."]),
        [
            new Unit(1, Maps.Soldier(reactions: 0, firing: 100, health: health) with { Kit = [.. kit] }, new(0, 3, 0)),
            new Unit(2, Maps.Soldier(reactions: 0, health: health) with { Bravery = 10 }, new(1, 3, 0)),
            new Unit(3, Maps.Soldier(reactions: 100, health: health), new(0, 0, 0), Faction.Alien),
        ],
        Maps.Rules(), Maps.Armory(), new GameRandom(seed));

    [Fact]
    public void AClawAlwaysGetsALittleThroughASuit()
    {
        foreach (var (percent, most) in new[] { (10, 8), (5, 4) })
            for (ulong seed = 1; seed <= 40; seed++)
            {
                var suit = new Armour(100, 100, 100, MeleeThroughPercent: percent);
                var battle = new Battle(
                    Maps.From(["...", "...", "..."]),
                    [
                        new Unit(1, Maps.Soldier(reactions: 0, health: 200) with { Armour = suit }, new(1, 1, 0)),
                        new Unit(2, Maps.Soldier(reactions: 0) with { Melee = 50, Tu = 100 }, new(1, 0, 0), Faction.Alien),
                    ],
                    Maps.Rules(), Maps.Armory(), new GameRandom(seed));
                battle.Strike(battle.Units[1], battle.Units[0]);
                var lost = 200 - battle.Units[0].Health;
                // 50 power rolls 50-150%, so the blow is 25 to 75.
                Assert.True(lost >= 1 && lost <= most);
            }
    }

    private static void Hold(Battle battle, string id)
    {
        var unit = battle.Units[0];
        var item = unit.Inventory.Items.First(p => p.Item.Def.Id == id).Item;
        Assert.True(battle.MoveItem(unit, item, Slot.LeftHand), $"cannot hold {id}: tu {unit.Tu}");
    }

    /// <summary>Lets soldier 1 shoot soldier 2's neighbour until someone is wounded.</summary>
    private static Battle Wounded()
    {
        for (ulong seed = 1; seed < 200; seed++)
        {
            var battle = Start(seed, 200, "medikit");
            for (int turn = 0; turn < 6 && battle.Units[1].Wounds.Count == 0; turn++) battle.EndTurn();
            if (battle.Units[1].Wounds.Count > 0 && battle.Units[1].Active) return battle;
        }

        throw new System.InvalidOperationException("no wound in any seed");
    }

    [Fact]
    public void WoundsBleedAndAMedikitClosesThem()
    {
        var battle = Wounded();
        var patient = battle.Units[1];
        var health = patient.Health;
        battle.EndTurn();
        Assert.True(patient.Health < health);

        if (!patient.Active) return;
        var medic = battle.Units[0];
        if (!medic.Active || patient.Position != new Position(1, 3, 0)) return;
        Hold(battle, "medikit");
        var wounds = patient.Wounds.Count;
        Assert.True(battle.UseMedikit(medic, patient, MedikitUse.Heal));
        Assert.Equal(wounds - 1, patient.Wounds.Count);
    }

    [Fact]
    public void StunRodKnocksOutAnAdjacentAlien()
    {
        var battle = new Battle(
            Maps.From(["..", ".."]),
            [
                new Unit(1, Maps.Soldier(reactions: 0) with { Kit = ["stun_rod"] }, new(0, 1, 0)),
                new Unit(2, Maps.Soldier(reactions: 0, health: 1), new(0, 0, 0), Faction.Alien),
            ],
            Maps.Rules(), Maps.Armory());
        Hold(battle, "stun_rod");

        var hit = battle.Stun(battle.Units[0], battle.Units[1]).OfType<Stunned>().Single();

        Assert.True(hit.Out);
        Assert.True(battle.Units[1].Alive);
        Assert.False(battle.Units[1].Active);
        Assert.Equal(Faction.Player, battle.Winner);
    }

    [Fact]
    public void AComradesDeathShakesTheSquad()
    {
        for (ulong seed = 1; seed < 200; seed++)
        {
            var battle = Start(seed, health: 1);
            for (int turn = 0; turn < 5 && battle.Winner is null; turn++) battle.EndTurn();
            var soldiers = battle.Units.Take(2).ToList();
            if (soldiers.Count(u => u.Alive) != 1) continue;
            Assert.True(soldiers.Single(u => u.Alive).Morale < 100);
            return;
        }

        Assert.True(false);
    }
}
