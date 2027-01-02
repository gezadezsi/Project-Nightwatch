using System.Collections.Generic;
using System.Linq;

namespace Nightwatch.Core;

public sealed record FacilityType(string Id, int Cost, int Days, int Upkeep, int Quarters = 0, int Labs = 0, int Workshop = 0,
    int Stores = 0, bool Unique = false, string? Requires = null,
    int Defence = 0, int HitChance = 0, int Shields = 0, int Hides = 0);

public sealed record Difficulty(string Id, int ExtraAliens, int SkillPercent, int DefeatAt);

/// <summary>How the war grows, and the numbers of bases, captives and psi training.</summary>
public sealed record Escalation(int MonthsPerExtraAlien, int MaxExtraAliens, int LeadersFromMonth, int BaseFromMonth, int BasePercent, int MaxBases,
    int BaseDailyPoints, int BaseFoundPercent, int AssaultFromMonth, int AssaultPercent, int PactPercent, int BaseDestroyed, int CaptiveSpace,
    int PsiStartMin, int PsiStartMax, int PsiGainMax);

public sealed record Placement(string Id, int X, int Y);

public sealed record Post(int Hire, int Wage);

public sealed record Personnel(Post Soldier, Post Scientist, Post Engineer, int DeliveryDays, int MaxSquad);

/// <summary>Something kept in stores. Without a buy price it cannot be bought; alien goods need research before use.</summary>
public sealed record Good(string Id, int Sell, double Space, int Buy = 0, bool Alien = false);

/// <summary>Every one of Requires and one of RequiresAny must be known; Needs and one of NeedsAny must be in stores.</summary>
public sealed record ResearchTopic(string Id, int Days, List<string>? Requires = null, string? Needs = null,
    List<string>? RequiresAny = null, List<string>? NeedsAny = null);

public sealed record Product(string Id, string Research, int Cost, int Hours, int Space, Dictionary<string, int>? Materials = null,
    List<string>? Also = null, bool Craft = false);

public sealed record VehicleType(string Id, string Unit);

/// <summary>A vehicle takes so many of the squad's places, and at most so many go.</summary>
public sealed record VehicleRules(int Places, int Max, List<VehicleType> Types);

public sealed record ScoreRules(int MonthlyBonus, int Kill, int Capture, int CivilianSaved, int CivilianLost, int TerrorIgnored,
    int Good, int Poor);

/// <summary>The total kills each rank above private takes, and what a promotion may add to one stat.</summary>
public sealed record PromotionRules(int[] Kills, int MinBonus, int MaxBonus, List<string> Stats);

/// <summary>The numbers of the strategy layer, read from data/campaign.json.</summary>
public sealed record CampaignRules(int Version, int StartMoney, int BaseSize, List<Placement> StartBase,
    int StartSoldiers, int StartScientists, int StartEngineers, Dictionary<string, int> StartStores,
    List<FacilityType> Facilities, Personnel Personnel, List<Good> Goods, List<ResearchTopic> Research, int ResearchVariancePercent,
    List<Product> Manufacture, Dictionary<string, Armour> Armour, Dictionary<string, int> Alloys, int CrashedAlloyPercent, ScoreRules Score, Range GrantChange, int DebtLimit, List<Difficulty> Difficulties, Escalation Escalation,
    Dictionary<string, Dictionary<string, int>> Salvage, int CrashSurvivalPercent, Dictionary<string, int> CraftFuel, VehicleRules Vehicles, PromotionRules Promotion)
{
    public static CampaignRules Load(string json, string source)
    {
        var rules = Json.Read<CampaignRules>(json, source);
        if (rules.Version != 1) throw new DataException($"{source}: version must be 1.");

        var goods = rules.Goods.Select(g => g.Id).ToHashSet();
        var topics = rules.Research.Select(r => r.Id).ToHashSet();
        var unknown = rules.StartStores.Keys
            .Concat(rules.Research.Where(r => r.Needs != null).Select(r => r.Needs!))
            .Concat(rules.Research.SelectMany(r => r.NeedsAny ?? []))
            .Concat(rules.Manufacture.Where(p => !p.Craft).Select(p => p.Id))
            .Concat(rules.Salvage.Values.SelectMany(s => s.Keys))
            .Concat(rules.Vehicles.Types.Select(v => v.Id))
            .Concat(rules.Manufacture.SelectMany(p => p.Materials?.Keys ?? Enumerable.Empty<string>()))
            .Where(id => !goods.Contains(id))
            .Concat(rules.Research.SelectMany(r => r.Requires ?? []).Concat(rules.Research.SelectMany(r => r.RequiresAny ?? []))
                .Concat(rules.Manufacture.SelectMany(p => (p.Also ?? []).Append(p.Research)))
                .Concat(rules.Facilities.Where(f => f.Requires != null).Select(f => f.Requires!))
                .Where(id => !topics.Contains(id)))
            .Concat(rules.StartBase.Select(p => p.Id).Where(id => rules.Facilities.All(f => f.Id != id)))
            .FirstOrDefault();
        if (unknown is not null) throw new DataException($"{source}: '{unknown}' is not defined.");
        return rules;
    }

    public FacilityType Facility(string id) => Facilities.First(f => f.Id == id);

    public Good Good(string id) => Goods.First(g => g.Id == id);
}
