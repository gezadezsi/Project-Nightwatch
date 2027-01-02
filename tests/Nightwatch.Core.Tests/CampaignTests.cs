using System.Linq;
using Nightwatch.Core;
using Xunit;

public class CampaignTests
{
    private static CampaignRules Rules() => CampaignRules.Load(Maps.Data("campaign.json"), "campaign.json");

    private static Campaign New(ulong seed = 1) => Campaign.New(Rules(), Maps.Roster().Recruit, World(), Coast(), seed);

    private static MissionBook Book() => MissionBook.Load(Maps.Data("blocks.json"), Maps.Data("missions.json"));

    private static Battle? Deploy(Campaign campaign, Offer offer) => campaign.Deploy(offer, campaign.Fit.Select(s => s.Number).ToList(),
        Book(), Maps.Data("terrain.json"), Maps.Roster(), Maps.Rules(), Maps.Armory());

    private static WorldRules World() => WorldRules.Load(Maps.Data("world.json"), "world.json");

    private static WorldMap Coast() => WorldMap.Load(Maps.Data("coast.json"), "coast.json");

    private static Offer AnOffer(Campaign campaign)
    {
        var offer = new Offer { Mission = "landed", Craft = "scout", Seed = 5 };
        campaign.State.Offers.Add(offer);
        return offer;
    }

    [Fact]
    public void TheMonthEndPaysTheGrantAndTakesTheBills()
    {
        var campaign = New();
        while (campaign.Date.Day < 31) campaign.NextDay();
        var money = campaign.State.Money;
        campaign.NextDay();
        // The countries have had their say by now, so their new total is what was paid.
        Assert.Equal(money + campaign.Grant - campaign.Upkeep - campaign.Wages - campaign.CraftRent, campaign.State.Money);
    }

    [Fact]
    public void FacilitiesMustTouchTheBaseAndTakeTimeToBuild()
    {
        var campaign = New();
        Assert.False(campaign.Build("lab", 5, 5));
        Assert.True(campaign.Build("lab", 4, 3));
        var space = campaign.LabSpace;
        for (int day = 0; day < 26; day++) campaign.NextDay();
        Assert.Equal(space + 50, campaign.LabSpace);
    }

    [Fact]
    public void TheLiftAndWhatIsInUseCannotBeTakenDown()
    {
        var campaign = New();
        Assert.False(campaign.CanDismantle(campaign.FacilityAt(2, 2)!));
        Assert.False(campaign.CanDismantle(campaign.FacilityAt(3, 2)!));
        Assert.True(campaign.CanDismantle(campaign.FacilityAt(2, 1)!));
    }

    [Fact]
    public void ResearchThenManufacturePutsALaserPistolInTheStores()
    {
        var campaign = New();
        Assert.False(campaign.Produce("laser_pistol", 1));
        Assert.True(campaign.Assign("laser_weapons", 15));
        for (int day = 0; day < 10 && !campaign.State.Researched.Contains("laser_weapons"); day++) campaign.NextDay();
        Assert.True(campaign.Assign("laser_pistol", 15));
        for (int day = 0; day < 20 && !campaign.State.Researched.Contains("laser_pistol"); day++) campaign.NextDay();

        Assert.True(campaign.Produce("laser_pistol", 1));
        Assert.True(campaign.Staff("laser_pistol", 10));
        for (int day = 0; day < 3; day++) campaign.NextDay();

        Assert.Equal(1, campaign.Stock("laser_pistol"));
    }

    [Fact]
    public void WorkshopSpaceLimitsEngineers()
    {
        var campaign = New();
        campaign.State.Researched.Add("personal_armour");
        campaign.State.Engineers = 60;
        Assert.True(campaign.Produce("personal_armour", 1));
        Assert.False(campaign.Staff("personal_armour", 39));
        Assert.True(campaign.Staff("personal_armour", 38));
    }

    [Fact]
    public void AnAbortedMissionKeepsTheSquadAndTheStores()
    {
        var campaign = New();
        var offer = AnOffer(campaign);
        var soldiers = campaign.State.Soldiers.Count;
        var rifles = campaign.Stock("rifle");
        var clips = campaign.Stock("rifle_clip");
        var battle = Deploy(campaign, offer)!;
        campaign.BeginMission(battle);
        Assert.True(battle.Units[0].Inventory.In(Slot.RightHand)!.Def.Id == "rifle");

        battle.Abort();
        var outcome = campaign.Finish(battle);

        Assert.False(outcome.Won);
        Assert.Equal(soldiers, campaign.State.Soldiers.Count);
        Assert.Equal(rifles, campaign.Stock("rifle"));
        // Loaded clips come home too.
        Assert.Equal(clips, campaign.Stock("rifle_clip"));
        Assert.True(campaign.State.Out is null);
    }

    [Fact]
    public void KillsPromoteAndWoundsEarnAMedalOnce()
    {
        var campaign = New();
        var save = Deploy(campaign, AnOffer(campaign))!.Save();
        for (int i = 0; i < save.Units.Count; i++)
            if (save.Units[i].Faction == Faction.Alien)
                save.Units[i] = save.Units[i] with { Health = 0 };
        save.Units[0] = save.Units[0] with { Kills = 5, Wounded = true };
        var soldier = campaign.State.Soldiers.First(s => s.Number == campaign.State.Out!.Soldiers[0]);

        var outcome = campaign.Finish(Battle.Restore(save, Maps.Rules(), Maps.Armory()));

        // Five kills pass the first two marks, two and four.
        Assert.Equal(2, soldier.Rank);
        Assert.Equal(5, soldier.Kills);
        Assert.True(soldier.PurpleHeart);
        Assert.Equal(3, outcome.Honours.Count);
        Assert.True(outcome.Honours.Where(h => h.Stat.Length > 0).All(h => h.Points is >= 1 and <= 3));
    }

    [Fact]
    public void AWonMissionBringsHomeAlloysAndTheSquad()
    {
        var campaign = New();
        var save = Deploy(campaign, AnOffer(campaign))!.Save();
        for (int i = 0; i < save.Units.Count; i++)
            if (save.Units[i].Faction == Faction.Alien)
                save.Units[i] = save.Units[i] with { Health = 0 };
        var battle = Battle.Restore(save, Maps.Rules(), Maps.Armory());
        var soldiers = campaign.State.Soldiers.Count;
        var score = campaign.State.Score;

        var outcome = campaign.Finish(battle);

        Assert.True(outcome.Won);
        Assert.Equal(soldiers, campaign.State.Soldiers.Count);
        Assert.True(campaign.Stock("alien_alloys") > 0);
        Assert.True(campaign.State.Score > score);
    }

    [Fact]
    public void OnlyWhatIsLoadedGoesAndTheRestStaysInTheStores()
    {
        var campaign = New();
        var rifles = campaign.Stock("rifle");
        campaign.ChangeCargo("grenade", -(campaign.Stock("grenade") - 2));
        campaign.ChangeCargo("flare", -campaign.Stock("flare"));
        var flares = campaign.Stock("flare");

        var save = Deploy(campaign, AnOffer(campaign))!.Save();
        for (int i = 0; i < save.Units.Count; i++)
            if (save.Units[i].Faction == Faction.Alien)
                save.Units[i] = save.Units[i] with { Health = 0 };
        var battle = Battle.Restore(save, Maps.Rules(), Maps.Armory());
        var taken = battle.Supply.Concat(battle.Units.Where(u => u.Faction == Faction.Player).SelectMany(u => u.Inventory.Items.Select(p => p.Item)));
        Assert.Equal(2, taken.Count(i => i.Def.Id == "grenade"));
        Assert.Equal(0, taken.Count(i => i.Def.Id == "flare"));

        var grenades = campaign.Stock("grenade");
        campaign.Finish(battle);

        Assert.Equal(grenades, campaign.Stock("grenade"));
        Assert.Equal(flares, campaign.Stock("flare"));
        Assert.Equal(rifles, campaign.Stock("rifle"));
    }

    [Fact]
    public void ASoldierLeftBehindFreesAPlaceThatNobodyElseSlipsInto()
    {
        var campaign = New();
        var first = campaign.State.Soldiers[0];
        var going = campaign.Squad.Count;
        campaign.SetAboard(first, false);
        Assert.Equal(going - 1, campaign.Squad.Count);
        Assert.True(campaign.SetAboard(first, true));
        Assert.Equal(going, campaign.Squad.Count);
    }

    [Fact]
    public void AFinishedTopicListsOnlyWhatIsNowOpen()
    {
        var campaign = New();
        campaign.State.Researched.Add("laser_weapons");
        Assert.True(campaign.Unlocks("laser_weapons").Topics.Contains("laser_pistol"));
        Assert.Equal(0, campaign.Unlocks("laser_weapons").Products.Count);

        campaign.State.Researched.Add("laser_pistol");
        Assert.True(campaign.Unlocks("laser_pistol").Products.Any(p => p.Id == "laser_pistol"));
    }

    [Fact]
    public void WhatHappensIsLoggedWithItsDay()
    {
        var campaign = New();
        var topic = campaign.OpenTopics.First().Id;
        campaign.Assign(topic, 5);
        campaign.State.Projects[0].Cost = 1;
        campaign.Advance(24 * 60);
        Assert.True(campaign.State.History.Any(e => e.Key == "news.researched" && e.Id == topic && e.Day == campaign.State.Day));

        var craft = campaign.State.Craft[0];
        campaign.SellCraft(craft);
        Assert.Equal("history.sold", campaign.State.History[^1].Key);
    }

    [Fact]
    public void ACraftCanBeSoldForNothing()
    {
        var campaign = New();
        var money = campaign.State.Money;
        var rent = campaign.CraftRent;
        var first = campaign.Transports.First();

        first.Status = CraftStatus.Returning;
        Assert.False(campaign.SellCraft(first));
        first.Status = CraftStatus.Home;
        Assert.True(campaign.SellCraft(first));

        Assert.Equal(money, campaign.State.Money);
        Assert.Equal(rent - campaign.World.Craft(first.Type).Monthly, campaign.CraftRent);
        Assert.False(campaign.SellCraft(first));
    }

    [Fact]
    public void NothingIsOnTwoTransports()
    {
        var campaign = New();
        var first = campaign.Transports.First();
        var second = new CraftState { Number = 99, Type = first.Type };
        campaign.State.Craft.Add(second);
        campaign.State.Stores["rifle"] = 10;
        campaign.State.Stores["tank_cannon"] = 1;

        // The second starts empty; what it is given comes off the first.
        Assert.Equal(10, campaign.CargoCount("rifle", first));
        Assert.Equal(0, campaign.CargoCount("rifle", second));
        campaign.ChangeCargo("rifle", 8, second);
        Assert.Equal(2, campaign.CargoCount("rifle", first));
        Assert.Equal(8, campaign.CargoCount("rifle", second));
        campaign.ChangeCargo("rifle", 8, first);
        Assert.Equal(2, campaign.CargoCount("rifle", first));

        // Selling takes from the loads too: never more aboard than there is.
        campaign.State.Stores["rifle"] = 5;
        Assert.Equal(5, campaign.CargoCount("rifle", first) + campaign.CargoCount("rifle", second));

        Assert.True(campaign.TakeVehicle("tank_cannon", 1, second));
        Assert.False(campaign.TakeVehicle("tank_cannon", 1, first));

        var soldier = campaign.State.Soldiers[0];
        Assert.True(campaign.SetAboard(soldier, true, second));
        Assert.True(campaign.SquadOn(second).Contains(soldier.Number));
        Assert.False(campaign.SquadOn(first).Contains(soldier.Number));
    }

    [Fact]
    public void UnresearchedAlienWeaponsCannotBeFired()
    {
        var campaign = New();
        campaign.State.Stores["plasma_pistol"] = 1;
        var battle = Deploy(campaign, AnOffer(campaign))!;
        var unit = battle.Units[0];
        Assert.True(battle.Equip(unit, unit.Inventory.In(Slot.RightHand)!, Slot.Ground));
        var plasma = battle.Supply.First(i => i.Def.Id == "plasma_pistol");
        Assert.True(battle.Equip(unit, plasma, Slot.RightHand));

        Assert.False(battle.CanFire(unit, unit.Position with { Y = unit.Position.Y - 3 }, FireModeKind.Snap));
    }

    [Fact]
    public void AResearchedSquadFiresLasersInArmour()
    {
        var campaign = New();
        campaign.State.Stores["laser_rifle"] = 1;
        campaign.State.Stores["personal_armour"] = 1;
        var soldier = campaign.State.Soldiers[0];
        soldier.Tu = 60;
        Assert.True(campaign.SetArmour(soldier, "personal_armour"));
        soldier.Loadout.Add(new CarriedItem { Id = "laser_rifle", Slot = Slot.RightHand });

        var save = Deploy(campaign, AnOffer(campaign))!.Save();
        // Put the first alien right in front of the soldier.
        var index = save.Units.FindIndex(u => u.Faction == Faction.Alien);
        var near = save.Units[0].Position with { Y = save.Units[0].Position.Y - 2 };
        save.Units[index] = save.Units[index] with { Position = near };
        var battle = Battle.Restore(save, Maps.Rules(), Maps.Armory());
        var unit = battle.Units[0];

        Assert.Equal(50, unit.Armour.Front);
        var rounds = battle.AmmoOf(unit);
        Assert.True(battle.CanFire(unit, near, FireModeKind.Snap));
        Assert.True(battle.Fire(unit, battle.Units[index], FireModeKind.Snap).Count > 0);
        Assert.Equal(rounds, battle.AmmoOf(unit));
    }

    [Fact]
    public void ASaveInTheMiddleOfABattleCarriesOnTheSameWay()
    {
        var campaign = New(7);
        var battle = Deploy(campaign, AnOffer(campaign))!;
        campaign.BeginMission(battle);
        for (int turn = 0; turn < 6 && battle.Winner is null; turn++) battle.EndTurn();

        var text = new SaveGame(2, campaign.State, battle.Save()).Write();
        var loaded = SaveGame.Read(text);
        var copy = Battle.Restore(loaded.Battle!, Maps.Rules(), Maps.Armory());

        Assert.Equal(campaign.State.Money, loaded.Campaign!.Money);
        Assert.Equal(campaign.State.Out!.Soldiers.Count, loaded.Campaign!.Out!.Soldiers.Count);
        static string Picture(Battle b) => string.Join(";", b.Units.Select(u => $"{u.Position} {u.Health} {u.Tu} {u.Inventory.Items.Count}"))
            + string.Join(",", b.SeenAliens.OrderBy(n => n)) + b.ExploredTiles.Count + b.GroundItems.Count();
        Assert.Equal(Picture(battle), Picture(copy));
        for (int turn = 0; turn < 5 && battle.Winner is null; turn++)
        {
            battle.EndTurn();
            copy.EndTurn();
        }

        Assert.Equal(Picture(battle), Picture(copy));
    }

    [Fact]
    public void ADayByDayCampaignSurvivesASaveAndCarriesOnTheSameWay()
    {
        var campaign = New(3);
        for (int day = 0; day < 40; day++) campaign.NextDay();
        var copy = new Campaign(Rules(), Maps.Roster().Recruit, World(), Coast(), SaveGame.Read(new SaveGame(2, campaign.State, null).Write()).Campaign!);
        for (int day = 0; day < 40; day++)
        {
            campaign.NextDay();
            copy.NextDay();
        }

        Assert.Equal(new SaveGame(2, campaign.State, null).Write(), new SaveGame(2, copy.State, null).Write());
    }
}
