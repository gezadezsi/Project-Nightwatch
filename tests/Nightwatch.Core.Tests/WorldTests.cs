using System.Linq;
using Nightwatch.Core;
using Xunit;

public class WorldTests
{
    private static Campaign New(ulong seed = 1) => Campaign.New(
        CampaignRules.Load(Maps.Data("campaign.json"), "campaign.json"), Maps.Roster().Recruit,
        WorldRules.Load(Maps.Data("world.json"), "world.json"), WorldMap.Load(Maps.Data("coast.json"), "coast.json"), seed);

    /// <summary>A tracked UFO flying near the base.</summary>
    private static UfoState Nearby(Campaign campaign, string type)
    {
        var ufo = campaign.Launch(type, "recon");
        ufo.At = new GeoPoint(campaign.Base.Lat + 2, campaign.Base.Lon);
        ufo.Route = [new GeoPoint(campaign.Base.Lat + 2, campaign.Base.Lon + 30)];
        ufo.Speed = 600;
        ufo.Detected = true;
        return ufo;
    }

    private static void Until(Campaign campaign, System.Func<bool> done)
    {
        for (int i = 0; i < 100_000 && !done(); i++) campaign.Advance(1);
        Assert.True(done());
    }

    [Fact]
    public void DistancesAndCoastsAreAboutRight()
    {
        var budapest = new GeoPoint(47.5, 19);
        var london = new GeoPoint(51.5, 0);
        Assert.True(budapest.DistanceTo(london) > 700 && budapest.DistanceTo(london) < 850);
        var map = New().Map;
        Assert.True(map.IsLand(budapest));
        Assert.False(map.IsLand(new GeoPoint(30, -40)));
        // Lakes are not land, the date line does not smear coasts across the world, and the far south is land.
        Assert.False(map.IsLand(new GeoPoint(42, 50.5)));
        Assert.False(map.IsLand(new GeoPoint(62, -30)));
        Assert.False(map.IsLand(new GeoPoint(58, -30)));
        Assert.True(map.IsLand(new GeoPoint(-80, 0)));
    }

    [Fact]
    public void AScoutShotDownOverLandLeavesACrashSiteThatCanBeRecovered()
    {
        bool recovered = false;
        for (ulong seed = 1; seed <= 10 && !recovered; seed++)
        {
            var campaign = New(seed);
            var ufo = Nearby(campaign, "harvester");
            var interceptor = campaign.State.Craft.First(c => c.Type == "interceptor");
            Assert.True(campaign.Send(interceptor, ufo));
            Until(campaign, () => campaign.State.Fight is not null);
            for (int i = 0; i < 500 && campaign.State.Fight is not null; i++) campaign.FightTick();
            if (ufo.Status != UfoStatus.Crashed || !campaign.State.Ufos.Contains(ufo)) continue;

            var transport = campaign.State.Craft.First(c => c.Type == "transport");
            Assert.True(campaign.Send(transport, ufo));
            Until(campaign, () => campaign.SiteReached is not null);
            Assert.Equal("crashed", campaign.SiteReached!.Mission);
            recovered = true;
        }

        Assert.True(recovered);
    }

    [Fact]
    public void RadarFindsSomethingWithinAMonth()
    {
        var campaign = New(2);
        var contacts = 0;
        for (int day = 0; day < 30; day++) contacts += campaign.NextDay().Count(n => n.Key is "news.contact" or "news.report");
        Assert.True(contacts > 0);
    }

    [Fact]
    public void TheWorldSavesAndCarriesOnTheSameWay()
    {
        var campaign = New(4);
        for (int day = 0; day < 20; day++) campaign.NextDay();
        var text = new SaveGame(2, campaign.State, null).Write();
        var copy = new Campaign(campaign.Rules, Maps.Roster().Recruit, campaign.World, campaign.Map, SaveGame.Read(text).Campaign!);
        for (int day = 0; day < 20; day++)
        {
            campaign.NextDay();
            copy.NextDay();
        }

        Assert.Equal(new SaveGame(2, campaign.State, null).Write(), new SaveGame(2, copy.State, null).Write());
    }
}
