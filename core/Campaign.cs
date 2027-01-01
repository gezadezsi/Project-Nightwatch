using System;
using System.Collections.Generic;
using System.Linq;

namespace Nightwatch.Core;

/// <summary>The strategy layer: one base, its people and money, and the days going by.</summary>
public sealed partial class Campaign
{
    private static readonly DateOnly Start = new(1999, 1, 1);

    private readonly GameRandom _random;
    private readonly RecruitStats _recruit;

    public Campaign(CampaignRules rules, RecruitStats recruit, WorldRules world, WorldMap map, CampaignState state)
    {
        World = world;
        Map = map;
        Rules = rules;
        _recruit = recruit;
        State = state;
        _random = new GameRandom(state.Random);

        // Saves from before psionics have soldiers with no mind strength yet.
        var unrolled = state.Soldiers.Where(s => s.PsiStrength == 0).ToList();
        foreach (var soldier in unrolled) soldier.PsiStrength = _random.Range(10, 90);
        if (unrolled.Count > 0) Sync();
    }

    public CampaignRules Rules { get; }
    public WorldMap Map { get; }
    public CampaignState State { get; }
    public DateOnly Date => Start.AddDays(State.Day);
    public DateOnly DateOf(int day) => Start.AddDays(day);

    public static Campaign New(CampaignRules rules, RecruitStats recruit, WorldRules world, WorldMap map, ulong seed, bool eased = false, int difficulty = 1)
    {
        var state = new CampaignState
        {
            Money = rules.StartMoney,
            Scientists = rules.StartScientists,
            Engineers = rules.StartEngineers,
            Stores = new(rules.StartStores),
            Facilities = rules.StartBase.Select(p => new FacilityState { Id = p.Id, X = p.X, Y = p.Y }).ToList(),
            Random = seed,
            Eased = eased,
            Difficulty = Math.Clamp(difficulty, 0, rules.Difficulties.Count - 1),
        };
        var campaign = new Campaign(rules, recruit, world, map, state);
        campaign.FoundWorld();
        for (int i = 0; i < rules.StartSoldiers; i++) campaign.Enlist();
        campaign.Sync();
        return campaign;
    }

    /// <summary>Writes the random state back, so a loaded game carries on the same way.</summary>
    private void Sync() => State.Random = _random.State;

    private NameList? _names;

    /// <summary>Where new soldiers' names come from. Setting it also names anyone still without one.</summary>
    public NameList? Names
    {
        set
        {
            _names = value;
            Christen();
        }
    }

    private void Christen()
    {
        if (_names is null) return;
        var taken = State.Soldiers.Select(s => s.Name).Where(n => n.Length > 0).ToHashSet();
        foreach (var soldier in State.Soldiers.Where(s => s.Name.Length == 0))
        {
            soldier.Name = _names.Pick(State.Random + (ulong)soldier.Number * 7919, taken);
            taken.Add(soldier.Name);
        }
    }

    /// <summary>Gives the soldiers in a resumed battle the names their records hold.</summary>
    public void NameSquad(Battle battle)
    {
        if (State.Out is not { } squad) return;
        foreach (var (number, unit) in squad.Soldiers.Zip(battle.Units))
            unit.Name = State.Soldiers.FirstOrDefault(s => s.Number == number)?.Name ?? "";
    }

    private void Enlist()
    {
        var type = _recruit.Roll(_random);
        State.Soldiers.Add(new SoldierState
        {
            Number = State.NextSoldier++,
            Tu = type.Tu, Energy = type.Energy, Health = type.Health, Reactions = type.Reactions, Firing = type.Firing,
            Strength = type.Strength, Bravery = type.Bravery, Throwing = type.Throwing, PsiStrength = _random.Range(10, 90),
        });
        Christen();
    }

    // ---- The base ----

    private IEnumerable<FacilityType> Working => State.Facilities.Where(f => f.DaysLeft == 0).Select(f => Rules.Facility(f.Id));

    public int QuartersSpace => Working.Sum(f => f.Quarters);
    public int LabSpace => Working.Sum(f => f.Labs);
    public int WorkshopSpace => Working.Sum(f => f.Workshop);
    public int StoreSpace => Working.Sum(f => f.Stores);

    public int People => State.Soldiers.Count + State.Scientists + State.Engineers
        + State.Arrivals.Where(a => IsPost(a.Id)).Sum(a => a.Count);

    public double StoreUsed => State.Stores.Sum(s => Rules.Good(s.Key).Space * s.Value)
        + State.Arrivals.Where(a => !IsPost(a.Id)).Sum(a => Rules.Good(a.Id).Space * a.Count);

    public int Upkeep => State.Facilities.Where(f => f.DaysLeft == 0).Sum(f => Rules.Facility(f.Id).Upkeep);

    public int Wages => State.Soldiers.Count * Rules.Personnel.Soldier.Wage + State.Scientists * Rules.Personnel.Scientist.Wage
        + State.Engineers * Rules.Personnel.Engineer.Wage;

    public int CraftRent => State.Craft.Sum(c => World.Craft(c.Type).Monthly);

    public FacilityState? FacilityAt(int x, int y) => State.Facilities.FirstOrDefault(f => f.X == x && f.Y == y);

    private static bool Touching(FacilityState a, int x, int y) => Math.Abs(a.X - x) + Math.Abs(a.Y - y) == 1;

    public bool Unlocked(FacilityType type) => type.Requires is null || State.Researched.Contains(type.Requires);

    public bool CanBuild(string id, int x, int y)
    {
        var type = Rules.Facility(id);
        return !type.Unique && Unlocked(type) && x >= 0 && y >= 0 && x < Rules.BaseSize && y < Rules.BaseSize && FacilityAt(x, y) is null
            && State.Money >= type.Cost && State.Facilities.Any(f => Touching(f, x, y));
    }

    public bool Build(string id, int x, int y)
    {
        if (!CanBuild(id, x, y)) return false;
        State.Money -= Rules.Facility(id).Cost;
        State.Facilities.Add(new FacilityState { Id = id, X = x, Y = y, DaysLeft = Rules.Facility(id).Days });
        return true;
    }

    /// <summary>Not the lift, nothing in use, and nothing that others need to reach the lift.</summary>
    public bool CanDismantle(FacilityState facility)
    {
        var type = Rules.Facility(facility.Id);
        if (type.Unique || !State.Facilities.Contains(facility)) return false;

        if (facility.DaysLeft == 0
            && (People > QuartersSpace - type.Quarters || ScientistsAtWork > LabSpace - type.Labs
                || WorkshopUsed > WorkshopSpace - type.Workshop || (type.Stores > 0 && StoreUsed > StoreSpace - type.Stores)))
            return false;

        var left = State.Facilities.Where(f => f != facility).ToList();
        var reached = left.Where(f => Rules.Facility(f.Id).Unique).ToHashSet();
        var queue = new Queue<FacilityState>(reached);
        while (queue.TryDequeue(out var current))
            foreach (var next in left.Where(f => Touching(f, current.X, current.Y) && reached.Add(f)))
                queue.Enqueue(next);
        return reached.Count == left.Count;
    }

    public bool Dismantle(FacilityState facility) => CanDismantle(facility) && State.Facilities.Remove(facility);

    // ---- People and goods ----

    private static bool IsPost(string id) => id is "soldier" or "scientist" or "engineer";

    public Post PostOf(string id) => id switch
    {
        "soldier" => Rules.Personnel.Soldier,
        "scientist" => Rules.Personnel.Scientist,
        _ => Rules.Personnel.Engineer,
    };

    public bool CanHire(string post) => State.Money >= PostOf(post).Hire && People < QuartersSpace;

    public bool Hire(string post)
    {
        if (!IsPost(post) || !CanHire(post)) return false;
        State.Money -= PostOf(post).Hire;
        Order(post, 1, Rules.Personnel.DeliveryDays);
        return true;
    }

    /// <summary>Lets an idle scientist or engineer go.</summary>
    public bool Sack(string post)
    {
        if (post == "scientist" && IdleScientists > 0) State.Scientists--;
        else if (post == "engineer" && IdleEngineers > 0) State.Engineers--;
        else return false;
        return true;
    }

    public bool Sack(SoldierState soldier)
    {
        if (!State.Soldiers.Contains(soldier)) return false;
        SetArmour(soldier, "none");
        return State.Soldiers.Remove(soldier);
    }

    public int Stock(string id) => State.Stores.GetValueOrDefault(id);

    private void Store(string id, int count)
    {
        var total = Stock(id) + count;
        if (total > 0) State.Stores[id] = total;
        else State.Stores.Remove(id);
    }

    public bool CanBuy(string id) =>
        Rules.Good(id) is { Buy: > 0 } good && State.Money >= good.Buy && StoreUsed + good.Space <= StoreSpace + 1e-9;

    public bool Buy(string id)
    {
        if (!CanBuy(id)) return false;
        State.Money -= Rules.Good(id).Buy;
        Order(id, 1, 1);
        return true;
    }

    public bool Sell(string id)
    {
        if (Stock(id) <= 0) return false;
        Store(id, -1);
        State.Money += Rules.Good(id).Sell;
        return true;
    }

    private void Order(string id, int count, int days)
    {
        var same = State.Arrivals.FirstOrDefault(a => a.Id == id && a.DaysLeft == days);
        if (same is not null) same.Count += count;
        else State.Arrivals.Add(new Arrival { Id = id, Count = count, DaysLeft = days });
    }

    public bool CanWear(SoldierState soldier, string armour) =>
        soldier.Armour != armour && (armour == "none" || Stock(armour) > 0);

    /// <summary>Moves a suit of armour between the stores and a soldier.</summary>
    public bool SetArmour(SoldierState soldier, string armour)
    {
        if (!CanWear(soldier, armour)) return false;
        if (soldier.Armour != "none") Store(soldier.Armour, 1);
        if (armour != "none") Store(armour, -1);
        soldier.Armour = armour;
        return true;
    }

    // ---- Days and months ----

    private void DayPasses(List<Notice> news)
    {
        var month = Date.Month;
        State.Day++;

        foreach (var facility in State.Facilities.Where(f => f.DaysLeft > 0))
            if (--facility.DaysLeft == 0)
                news.Add(new Notice("news.built", facility.Id));

        foreach (var arrival in State.Arrivals.ToList())
        {
            if (--arrival.DaysLeft > 0) continue;
            State.Arrivals.Remove(arrival);
            switch (arrival.Id)
            {
                case "soldier":
                    for (int i = 0; i < arrival.Count; i++) Enlist();
                    break;
                case "scientist": State.Scientists += arrival.Count; break;
                case "engineer": State.Engineers += arrival.Count; break;
                default: Store(arrival.Id, arrival.Count); break;
            }

            news.Add(new Notice("news.arrived", arrival.Id, arrival.Count));
        }

        foreach (var soldier in State.Soldiers.Where(s => s.WoundedDays > 0))
            soldier.WoundedDays--;

        DoResearch(news);
        DoManufacturing(news);
        WatchBases(news);
        if (Date.Month != month) EndMonth(news);
    }

    private void EndMonth(List<Notice> news)
    {
        var score = State.Score;
        // The bonus starts with the second month.
        if (State.Day > 31) score += Rules.Score.MonthlyBonus;

        State.Score = score;
        ReviewCountries(news);
        var balance = Grant - Upkeep - Wages - CraftRent;
        State.Money += balance;
        news.Add(new Notice("news.month", "", balance));

        State.BadMonths = score <= Rules.Difficulties[State.Difficulty].DefeatAt ? State.BadMonths + 1 : 0;
        State.DebtWarnings = State.Money < -Rules.DebtLimit ? State.DebtWarnings + 1 : 0;
        if (State.DebtWarnings == 1) news.Add(new Notice("news.debt"));
        if (State.BadMonths >= 2) State.Lost = "lost.score";
        if (State.DebtWarnings >= 2) State.Lost = "lost.debt";

        State.LastScore = score;
        State.Score = 0;
        TrainPsi(news);
        Escalate(news);
    }
}
