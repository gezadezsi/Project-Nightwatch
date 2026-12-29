using System.Linq;
using Nightwatch.Core;
using Xunit;

public class WarTests
{
    private static Campaign New(ulong seed = 1) => Campaign.New(
        CampaignRules.Load(Maps.Data("campaign.json"), "campaign.json"), Maps.Roster().Recruit,
        WorldRules.Load(Maps.Data("world.json"), "world.json"), WorldMap.Load(Maps.Data("coast.json"), "coast.json"), seed);

    private static MissionBook Book() => MissionBook.Load(Maps.Data("blocks.json"), Maps.Data("missions.json"));

    private static Battle Deploy(Campaign c, Offer offer) =>
        c.Deploy(offer, c.Squad, Book(), Maps.Data("terrain.json"), Maps.Roster(), Maps.Rules(), Maps.Armory())!;

    /// <summary>The battle with every alien down: dead, or only stunned.</summary>
    private static Battle Beaten(Battle battle, bool stunned)
    {
        var save = battle.Save();
        for (int i = 0; i < save.Units.Count; i++)
            if (save.Units[i].Faction == Faction.Alien)
                save.Units[i] = stunned ? save.Units[i] with { Stun = 500 } : save.Units[i] with { Health = 0 };
        return Battle.Restore(save, Maps.Rules(), Maps.Armory());
    }

    [Theory]
    [InlineData("base_defence")]
    [InlineData("alien_base")]
    [InlineData("final")]
    public void TheNewMissionsGenerateForManySeeds(string mission)
    {
        for (ulong seed = 1; seed <= 20; seed++)
        {
            var battle = Battle.Start(Book(), mission, Maps.Data("terrain.json"), Maps.Roster(), Maps.Rules(), Maps.Armory(), seed,
                threat: new Threat(3, 1, mission != "base_defence", 130));
            Assert.Equal(8, battle.Units.Count(u => u.Faction == Faction.Player));
            Assert.True(battle.Units.Count(u => u.Faction == Faction.Alien) >= 5);
            // Every alien can be walked to from the soldiers, or nobody could win.
            var start = battle.Units[0];
            var reach = Pathfinder.Reach(battle, start, start.Position, 100000);
            Assert.True(reach.Count > 100);
        }
    }

    [Fact]
    public void CapturedCommandersLeadToTheFinalMissionAndVictory()
    {
        var campaign = New();
        campaign.State.Facilities.Add(new FacilityState { Id = "containment", X = 4, Y = 2 });
        var site = campaign.FoundAlienBase();
        site.Detected = true;
        var offer = new Offer { Mission = "alien_base", Ufo = site.Number, Seed = 3 };
        campaign.State.Offers.Add(offer);

        var battle = Beaten(Deploy(campaign, offer), stunned: true);
        Assert.True(campaign.Finish(battle).Won);
        Assert.True(campaign.Stock("captive_commander") == 1);
        Assert.False(campaign.State.Ufos.Contains(site));

        Assert.False(campaign.CanAssaultCore);
        campaign.State.Researched.Add("alien_command");
        foreach (var craft in campaign.State.Craft) craft.Status = CraftStatus.Home;
        // An ordinary transport cannot make the flight.
        Assert.False(campaign.CanAssaultCore);
        campaign.State.Craft[1].Type = "albatross";
        campaign.State.Stores["umbrite"] = 15;
        Assert.True(campaign.AssaultCore());
        Assert.Equal(0, campaign.Stock("umbrite"));
        campaign.Finish(Beaten(Deploy(campaign, campaign.SiteReached!), stunned: false));
        Assert.True(campaign.State.Won);
    }

    [Fact]
    public void LosingTheBaseEndsTheCampaign()
    {
        var campaign = New();
        campaign.LaunchAssault();
        for (int i = 0; i < 20000 && campaign.State.Assault == 0; i++) campaign.Advance(1);
        Assert.True(campaign.State.Assault != 0);

        var battle = Deploy(campaign, campaign.SiteReached!);
        battle.Abort();
        campaign.Finish(battle);
        Assert.Equal("lost.base", campaign.State.Lost!);
    }

    [Fact]
    public void ALeaderCanShakeASoldiersNerve()
    {
        var shaken = false;
        for (ulong seed = 1; seed <= 20 && !shaken; seed++)
        {
            var battle = Battle.Start(Book(), "alien_base", Maps.Data("terrain.json"), Maps.Roster(), Maps.Rules(), Maps.Armory(), seed,
                threat: new Threat(0, 0, true, 100));
            var commander = battle.Units.First(u => u.Type.Id.EndsWith("_commander"));
            var soldier = battle.Units[0];
            var events = battle.PsiAttack(commander, soldier, PsiAttackKind.Panic);
            Assert.Equal(1, events.OfType<MindAttacked>().Count());
            shaken = soldier.Morale < 100;
        }

        Assert.True(shaken);
    }

    [Fact]
    public void ThePsiLabNeedsResearchAndTrainsEveryMonth()
    {
        var campaign = New();
        Assert.False(campaign.CanBuild("psi_lab", 4, 2));
        campaign.State.Researched.Add("psionics");
        Assert.True(campaign.Build("psi_lab", 4, 2));
        for (int day = 0; day < 60; day++) campaign.NextDay();
        Assert.True(campaign.State.Soldiers.All(s => s.PsiSkill > 0));
    }

    [Fact]
    public void ABaseWithNobodyAbleToStandFallsInsteadOfWaitingForEver()
    {
        var c = New();
        c.LaunchAssault();
        for (int i = 0; i < 100000 && c.State.Assault == 0; i++) c.Advance(60);
        foreach (var soldier in c.State.Soldiers) soldier.WoundedDays = 5;

        Assert.Equal(0, c.SquadFor(c.SiteReached!).Count);
        c.Overrun();

        Assert.Equal("lost.base", c.State.Lost);
        Assert.Null(c.SiteReached);
    }

    [Fact]
    public void ReservesDefendTheBaseWhenNobodyElseCan()
    {
        var c = New();
        c.LaunchAssault();
        for (int i = 0; i < 100000 && c.State.Assault == 0; i++) c.Advance(60);
        foreach (var soldier in c.State.Soldiers) soldier.Reserve = true;

        Assert.True(c.SquadFor(c.SiteReached!).Count > 0);
    }
}
