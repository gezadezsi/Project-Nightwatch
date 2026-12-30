using System.Linq;
using Nightwatch.Core;
using Xunit;

namespace Nightwatch.Core.Tests;

public class NameTests
{
    private static NameList Names() => NameList.Load(Maps.Data("names.json"), "names.json");

    private static Campaign New() =>
        Campaign.New(CampaignRules.Load(Maps.Data("campaign.json"), "campaign.json"), Maps.Roster().Recruit,
            WorldRules.Load(Maps.Data("world.json"), "world.json"), WorldMap.Load(Maps.Data("coast.json"), "coast.json"), 1);

    [Fact]
    public void EverySoldierGetsTheirOwnName()
    {
        var campaign = New();
        campaign.Names = Names();

        var names = campaign.State.Soldiers.Select(s => s.Name).ToList();
        Assert.True(names.All(n => n.Contains(' ')));
        Assert.Equal(names.Count, names.Distinct().Count());
    }

    [Fact]
    public void ANameOnceGivenIsKept()
    {
        var campaign = New();
        campaign.State.Soldiers[0].Name = "Kept Name";
        campaign.Names = Names();

        Assert.Equal("Kept Name", campaign.State.Soldiers[0].Name);
        Assert.True(campaign.State.Soldiers[1].Name.Length > 0);
    }
}
