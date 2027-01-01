using System.Collections.Generic;

namespace Nightwatch.Core;

public enum UfoStatus { Flying, Landed, Crashed, Terror, Base }

public sealed class UfoState
{
    public int Number { get; set; }
    public string Type { get; set; } = "";
    public string Mission { get; set; } = "";
    public UfoStatus Status { get; set; }
    public GeoPoint At { get; set; }
    public List<GeoPoint> Route { get; set; } = new();
    public int Speed { get; set; }
    public int Damage { get; set; }
    public bool Detected { get; set; }

    /// <summary>Minutes left on the ground.</summary>
    public int Minutes { get; set; }
}

public enum CraftStatus { Home, Out, Returning, Waiting }

public sealed class CraftState
{
    public int Number { get; set; }
    public string Type { get; set; } = "";
    public CraftStatus Status { get; set; }
    public GeoPoint At { get; set; }

    /// <summary>The number of the UFO or site it is after.</summary>
    public int Target { get; set; }

    public int Damage { get; set; }

    /// <summary>Minutes until it can fly again.</summary>
    public int Turnaround { get; set; }

    public List<string> Pods { get; set; } = new();

    /// <summary>Items and vehicles put aboard a transport other than the first.</summary>
    public Dictionary<string, int> Cargo { get; set; } = new();
    public List<string> Vehicles { get; set; } = new();
}

public sealed class CountryState
{
    public string Id { get; set; } = "";
    public int Funding { get; set; }

    /// <summary>Points won there this month, less what the aliens did.</summary>
    public int Score { get; set; }

    /// <summary>It has made its own peace with the aliens and pays nothing.</summary>
    public bool Pact { get; set; }
}

public enum CombatMode { Standoff, Cautious, Standard, Aggressive, BreakOff }

/// <summary>An air fight under way.</summary>
public sealed class Fight
{
    public int Craft { get; set; }
    public int Ufo { get; set; }
    public CombatMode Mode { get; set; } = CombatMode.Standard;
    public int Distance { get; set; }
    public List<int> Shots { get; set; } = new();
    public List<int> Cooldown { get; set; } = new();
    public int UfoCooldown { get; set; }
    public int Ticks { get; set; }
}
