using System.Collections.Generic;
using System.Linq;
using Nightwatch.Core;
using Xunit;

public class TechTreeTests
{
    private static CampaignRules Rules() => CampaignRules.Load(Maps.Data("campaign.json"), "campaign.json");

    private static WorldRules World() => WorldRules.Load(Maps.Data("world.json"), "world.json");

    private static Campaign New(ulong seed = 1) => Campaign.New(Rules(), Maps.Roster().Recruit, World(),
        WorldMap.Load(Maps.Data("coast.json"), "coast.json"), seed);

    private static MissionBook Book() => MissionBook.Load(Maps.Data("blocks.json"), Maps.Data("missions.json"));

    private static Battle Deploy(Campaign campaign, string mission = "landed", string craft = "destroyer")
    {
        var offer = new Offer { Mission = mission, Craft = craft, Seed = 5 };
        campaign.State.Offers.Add(offer);
        return campaign.Deploy(offer, campaign.Squad, Book(), Maps.Data("terrain.json"), Maps.Roster(), Maps.Rules(), Maps.Armory())!;
    }

    private static Battle Restored(SavedBattle save) => Battle.Restore(save, Maps.Rules(), Maps.Armory());

    [Fact]
    public void EveryTopicAndProductCanBeReached()
    {
        var rules = Rules();
        var roster = Maps.Roster();
        // What play can put in the stores before any research: salvage, alloys, captives and what the aliens carry.
        var goods = rules.Salvage.Values.SelectMany(s => s.Keys).Append("alien_alloys").Append("captive_soldier")
            .Append("captive_navigator").Append("captive_leader").Append("captive_commander")
            .Concat(["plasma_pistol", "plasma_pistol_clip", "alien_grenade", "plasma_rifle", "plasma_rifle_clip", "heavy_plasma", "heavy_plasma_clip"])
            .ToHashSet();
        var known = new HashSet<string>();
        while (rules.Research.FirstOrDefault(t => !known.Contains(t.Id)
                   && (t.Requires ?? []).All(known.Contains)
                   && (t.RequiresAny is null || t.RequiresAny.Any(known.Contains))
                   && (t.Needs is null || goods.Contains(t.Needs))
                   && (t.NeedsAny is null || t.NeedsAny.Any(goods.Contains))) is { } next)
            known.Add(next.Id);

        Assert.Equal("", string.Join(",", rules.Research.Select(t => t.Id).Where(id => !known.Contains(id))));
        // Every product is for something that exists, and every good built from materials that can be had.
        foreach (var product in rules.Manufacture)
        {
            if (product.Craft) Assert.True(World().Crafts.Any(c => c.Id == product.Id));
            foreach (var material in (product.Materials ?? new()).Keys) Assert.True(goods.Contains(material), material);
        }

        var armory = Maps.Armory();
        foreach (var item in armory.Items.Items.Where(i => i.Kind == ItemKind.Weapon)) Assert.True(armory.Weapons.ContainsKey(item.Id), item.Id);
        foreach (var vehicle in rules.Vehicles.Types) Assert.True(roster.Vehicles!.Any(v => v.Id == vehicle.Unit));
    }

    [Fact]
    public void AFlightSuitCrossesWallsThroughTheAir()
    {
        var map = Maps.From(["..#..", "..#.."], ["     ", "     "]);
        var armour = new Armour(110, 90, 80, Flies: true);
        var flyer = new Unit(1, Maps.Soldier() with { Armour = armour }, new Position(0, 0, 0));
        var walker = new Unit(2, Maps.Soldier(), new Position(0, 1, 0));
        var battle = new Battle(map, [flyer, walker], Maps.Rules(), Maps.Armory());

        Assert.Null(battle.PlanMove(walker, new Position(4, 0, 0)));
        Assert.True(battle.PlanMove(flyer, new Position(4, 0, 0)) is not null);
        battle.Move(flyer, new Position(2, 0, 1));
        Assert.Equal(new Position(2, 0, 1), flyer.Position);
    }

    [Fact]
    public void AGuidedMissileGoesRoundAWall()
    {
        var map = Maps.From(["......", ".####.", "......"]);
        var gunner = new Unit(1, Maps.Soldier() with { Weapon = "guided_launcher", Kit = [] }, new Position(2, 2, 0));
        var alien = new Unit(2, Maps.Soldier() with { Kit = [] }, new Position(2, 0, 0), Faction.Alien);
        var battle = new Battle(map, [gunner, alien], Maps.Rules(), Maps.Armory());

        Assert.True(battle.Steer(gunner.Position, alien.Position) is not null);
        var events = battle.Fire(gunner, alien, FireModeKind.Aimed);
        Assert.True(events.OfType<Exploded>().Any());
        Assert.False(alien.Alive);
    }

    [Fact]
    public void AStunShellKnocksOutWithoutWounding()
    {
        var map = Maps.From(["......"]);
        var gunner = new Unit(1, Maps.Soldier(firing: 120) with { Weapon = "stun_launcher", Kit = [] }, new Position(0, 0, 0));
        var alien = new Unit(2, Maps.Soldier(health: 30) with { Kit = [] }, new Position(5, 0, 0), Faction.Alien);
        var battle = new Battle(map, [gunner, alien], Maps.Rules(), Maps.Armory());

        battle.Face(gunner, alien.Position);
        battle.Fire(gunner, alien, FireModeKind.Aimed);
        Assert.Equal(30, alien.Health);
        Assert.True(alien.Stun > 0);
    }

    [Fact]
    public void ASoldierNeedsAnAmplifierToReachIntoMinds()
    {
        var map = Maps.From(["......"]);
        var mind = Maps.Soldier() with { PsiSkill = 80, PsiStrength = 80, Kit = [] };
        var soldier = new Unit(1, mind, new Position(0, 0, 0));
        var holder = new Unit(2, mind with { Weapon = "", Kit = ["psi_amp"] }, new Position(1, 0, 0));
        var alien = new Unit(3, Maps.Soldier(), new Position(5, 0, 0), Faction.Alien);
        var battle = new Battle(map, [soldier, holder, alien], Maps.Rules(), Maps.Armory());

        Assert.False(battle.CanPsi(holder, alien));
        Assert.True(battle.MoveItem(holder, holder.Inventory.Items.Single().Item, Slot.RightHand));
        Assert.True(battle.CanPsi(holder, alien));
        Assert.False(battle.CanPsi(soldier, alien));
    }

    [Fact]
    public void ATankGoesAlongTakesTwoPlacesAndIsStruckOffWhenWrecked()
    {
        var campaign = New();
        campaign.State.Stores["tank_cannon"] = 1;
        Assert.True(campaign.TakeVehicle("tank_cannon", 1));
        Assert.False(campaign.TakeVehicle("tank_cannon", 1));
        Assert.Equal(6, campaign.Squad.Count);

        var battle = Deploy(campaign);
        campaign.BeginMission(battle);
        var tank = battle.Units.Single(u => u.Machine);
        Assert.Equal(7, battle.Units.Count(u => u.Faction == Faction.Player));
        Assert.Equal("gun_tank_cannon", battle.ReadyWeapon(tank)!.Def.Id);
        Assert.True(campaign.State.Out!.Vehicles.SequenceEqual(["tank_cannon"]));

        // Saved and loaded in the middle, it is still a tank.
        var again = Battle.Restore(SaveGame.Read(new SaveGame(2, null, battle.Save()).Write()).Battle!, Maps.Rules(), Maps.Armory());
        Assert.True(again.Units.Single(u => u.Machine).Type.Id == "tank_cannon");

        var save = battle.Save();
        for (int i = 0; i < save.Units.Count; i++)
            if (save.Units[i].Type.Machine) save.Units[i] = save.Units[i] with { Health = 0 };
        var wrecked = Restored(save);
        wrecked.Abort();
        campaign.Finish(wrecked);
        Assert.Equal(0, campaign.Stock("tank_cannon"));
    }

    [Fact]
    public void ALandedCraftGivesUpItsFuelAndDevices()
    {
        var campaign = New();
        var battle = Deploy(campaign);
        campaign.BeginMission(battle);
        var save = battle.Save();
        for (int i = 0; i < save.Units.Count; i++)
            if (save.Units[i].Faction == Faction.Alien) save.Units[i] = save.Units[i] with { Health = 0 };
        var outcome = campaign.Finish(Restored(save));

        Assert.Equal(80, outcome.Loot["umbrite"]);
        Assert.Equal(4, campaign.Stock("alien_reactor"));
        Assert.Equal(1, campaign.Stock("guided_launcher"));
    }

    [Fact]
    public void ACraftIsBuiltIntoAFreeHangarAndBurnsFuel()
    {
        var campaign = New();
        campaign.State.Researched.Add("shrike");
        campaign.State.Money = 10_000_000;
        campaign.State.Engineers = 200;
        foreach (var (id, count) in Rules().Manufacture.Single(p => p.Id == "shrike").Materials!) campaign.State.Stores[id] = count;

        // Both hangars are taken.
        Assert.False(campaign.Produce("shrike", 1));
        campaign.State.Craft.RemoveAt(0);
        campaign.State.Facilities.Add(new FacilityState { Id = "workshop", X = 4, Y = 3 });
        Assert.True(campaign.Produce("shrike", 1));
        Assert.False(campaign.CanBuyCraft("interceptor"));
        Assert.True(campaign.Staff("shrike", 60));
        for (int day = 0; day < 30 && !campaign.State.Craft.Any(c => c.Type == "shrike"); day++) campaign.NextDay();

        var shrike = campaign.State.Craft.Single(c => c.Type == "shrike");
        var ufo = campaign.Launch("scout", "recon");
        ufo.Detected = true;
        Assert.False(campaign.CanSend(shrike, ufo));
        campaign.State.Stores["umbrite"] = 6;
        Assert.True(campaign.Send(shrike, ufo));
        Assert.Equal(1, campaign.Stock("umbrite"));
    }

    [Fact]
    public void CraftWeaponsComeOutOfTheStores()
    {
        var campaign = New();
        var craft = campaign.State.Craft[0];
        campaign.State.Stores["plasma_beam"] = 1;
        for (int i = 0; i < 6 && craft.Pods[0] != "plasma_beam"; i++) Assert.True(campaign.NextWeapon(craft, 0));
        Assert.Equal(0, campaign.Stock("plasma_beam"));
        Assert.True(campaign.NextWeapon(craft, 0));
        Assert.Equal(1, campaign.Stock("plasma_beam"));
    }

    [Fact]
    public void BaseGunsCanStopARaider()
    {
        var campaign = New();
        for (int i = 0; i < 6; i++) campaign.State.Facilities.Add(new FacilityState { Id = "sunfire_defence", X = i, Y = 5 });
        campaign.LaunchAssault();
        var news = new List<Notice>();
        for (int i = 0; i < 20000 && !news.Any(n => n.Key is "news.baseGuns" or "news.baseAttack"); i++) news.AddRange(campaign.Advance(60));

        Assert.True(news.Any(n => n.Key == "news.baseGuns"));
        Assert.Equal(0, campaign.State.Assault);
    }
}
