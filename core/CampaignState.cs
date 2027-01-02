using System.Collections.Generic;

namespace Nightwatch.Core;

// Plain data, so that it can be written to a save file as it is.

public sealed class FacilityState
{
    public string Id { get; set; } = "";
    public int X { get; set; }
    public int Y { get; set; }

    /// <summary>Building days left; 0 when it is in use.</summary>
    public int DaysLeft { get; set; }
}

public sealed class CarriedItem
{
    public string Id { get; set; } = "";
    public Slot Slot { get; set; }
    public int X { get; set; }
    public int Y { get; set; }
}

public sealed class SoldierState
{
    public int Number { get; set; }

    /// <summary>The transport he is aboard when it is not the first one; 0 otherwise.</summary>
    public int Craft { get; set; }

    /// <summary>Empty in saves from before soldiers had names; one is given when they load.</summary>
    public string Name { get; set; } = "";
    public int Tu { get; set; }
    public int Energy { get; set; }
    public int Health { get; set; }
    public int Reactions { get; set; }
    public int Firing { get; set; }
    public int Strength { get; set; }
    public int Bravery { get; set; }
    public int Throwing { get; set; }
    public int PsiStrength { get; set; }
    public int PsiSkill { get; set; }
    public string Armour { get; set; } = "none";
    public int WoundedDays { get; set; }

    /// <summary>Left at the base when a squad goes out.</summary>
    public bool Reserve { get; set; }
    public int Missions { get; set; }

    /// <summary>0 private, 1 corporal, 2 sergeant, 3 master sergeant, 4 major.</summary>
    public int Rank { get; set; }

    /// <summary>Aliens killed over the whole career.</summary>
    public int Kills { get; set; }
    public bool PurpleHeart { get; set; }

    /// <summary>What the soldier took last time, to be handed out again.</summary>
    public List<CarriedItem> Loadout { get; set; } = new();
}

/// <summary>People or goods on their way.</summary>
public sealed class Arrival
{
    public string Id { get; set; } = "";
    public int Count { get; set; }
    public int DaysLeft { get; set; }
}

public sealed class Project
{
    public string Id { get; set; } = "";
    public int Scientists { get; set; }
    public int Progress { get; set; }

    /// <summary>Scientist-days needed, rolled when the project started.</summary>
    public int Cost { get; set; }
}

public sealed class Job
{
    public string Id { get; set; } = "";
    public int Remaining { get; set; }
    public int Engineers { get; set; }

    /// <summary>Engineer-hours spent on the unit being built.</summary>
    public int Hours { get; set; }

    /// <summary>Money and materials for the current unit are paid.</summary>
    public bool Started { get; set; }
}

public sealed class Offer
{
    public string Mission { get; set; } = "";
    public ulong Seed { get; set; }

    /// <summary>The number of the UFO the site belongs to.</summary>
    public int Ufo { get; set; }

    /// <summary>The kind of craft, which decides the map.</summary>
    public string? Craft { get; set; }
    public bool Night { get; set; }
}

/// <summary>Something to tell the player: a text key with the id and number it is about.</summary>
public sealed record Notice(string Key, string Id = "", int Number = 0);

/// <summary>The squad that is out on a mission.</summary>
public sealed class Deployment
{
    public Offer Offer { get; set; } = new();

    /// <summary>The transport that carried the squad, or 0.</summary>
    public int Craft { get; set; }

    /// <summary>Soldier numbers in the order of the battle's units.</summary>
    public List<int> Soldiers { get; set; } = new();

    /// <summary>Vehicle ids, in the order of the units after the soldiers.</summary>
    public List<string> Vehicles { get; set; } = new();

    /// <summary>Items that stayed in the stores instead of going along.</summary>
    public Dictionary<string, int> Left { get; set; } = new();
}

public sealed class CampaignState
{
    public int Version { get; set; } = 2;
    public int Day { get; set; }

    /// <summary>Minutes past midnight.</summary>
    public int Minute { get; set; }

    /// <summary>How many of an item to load. An item not named here is loaded in full.</summary>
    public Dictionary<string, int> Cargo { get; set; } = new();

    public double BaseLat { get; set; }
    public double BaseLon { get; set; }
    public int NextNumber { get; set; } = 1;
    public List<CountryState> Countries { get; set; } = new();
    public List<UfoState> Ufos { get; set; } = new();
    public List<CraftState> Craft { get; set; } = new();
    public Fight? Fight { get; set; }
    public int Money { get; set; }
    public int Score { get; set; }
    public int LastScore { get; set; }
    public int DebtWarnings { get; set; }
    public int BadMonths { get; set; }

    /// <summary>The key of the reason the campaign was lost, or null.</summary>
    public string? Lost { get; set; }

    public bool Eased { get; set; }
    public int Difficulty { get; set; } = 1;
    public bool Won { get; set; }

    /// <summary>The number of the UFO attacking the base, or 0.</summary>
    public int Assault { get; set; }
    public ulong Random { get; set; }
    public int NextSoldier { get; set; } = 1;
    public List<FacilityState> Facilities { get; set; } = new();
    public List<SoldierState> Soldiers { get; set; } = new();
    public int Scientists { get; set; }
    public int Engineers { get; set; }
    public List<Arrival> Arrivals { get; set; } = new();
    public Dictionary<string, int> Stores { get; set; } = new();
    public List<LogEntry> History { get; set; } = new();

    public HashSet<string> Researched { get; set; } = new();
    public List<Project> Projects { get; set; } = new();
    public List<Job> Jobs { get; set; } = new();
    public List<Offer> Offers { get; set; } = new();
    public Deployment? Out { get; set; }

    /// <summary>The vehicles that go along on missions, one entry for each.</summary>
    public List<string> Vehicles { get; set; } = new();
}
