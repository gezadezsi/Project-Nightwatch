using System;
using System.Collections.Generic;
using System.Linq;

namespace Nightwatch.Core;

public sealed record Country(string Id, double Lat, double Lon, double Radius, List<int> Funding);

/// <summary>Without a price a craft cannot be bought, only built. The last mission needs the flagship.</summary>
public sealed record CraftType(string Id, int Speed, int Hull, int Price, int Monthly, int Pods, int Seats, bool Flagship = false);

/// <summary>Item is the stores good the weapon is made of, and Ammo the good each shot uses up.</summary>
public sealed record CraftWeapon(string Id, int Damage, int Range, int Accuracy, int Reload, int Shots, string? Item = null, string? Ammo = null);

public sealed record UfoType(string Id, int Speed, int Power, int Range, int Hull, double Size, int Downed, int Destroyed, int Activity);

public sealed record Radar(int Range, int Chance);

/// <summary>The numbers of the world map, read from data/world.json. Distances are nautical miles, speeds knots.</summary>
public sealed record WorldRules(int Version, List<Country> Countries, List<CraftType> Crafts, List<CraftWeapon> Weapons, List<string> Loadout,
    List<UfoType> Ufos, List<double> StartBase, Dictionary<string, Radar> Radar, int CraftSensorRange, int EngageDistance, int InterceptKm,
    int ClosingKmPerTick, int UfoReload, int UfoAccuracy, Range CruisePercent, int SpawnPerDayPercent, int NearBasePercent,
    int NearBaseDistance, Dictionary<string, int> TypeWeights, Dictionary<string, int> MissionWeights, int LandPercent, Range LandedHours,
    Range CrashHours, Range TerrorHours, int RearmHours, int RepairPerHour, int RefuelHours, int CountryHappy, int CountryUnhappy, int FightLimit, int CraftLost, int FightStepMs)
{
    public static WorldRules Load(string json, string source)
    {
        var rules = Json.Read<WorldRules>(json, source);
        if (rules.Version != 1) throw new DataException($"{source}: version must be 1.");
        if (rules.Loadout.Any(id => rules.Weapons.All(w => w.Id != id)) || rules.TypeWeights.Keys.Any(id => rules.Ufos.All(u => u.Id != id)))
            throw new DataException($"{source}: unknown weapon or UFO id.");
        return rules;
    }

    public CraftType Craft(string id) => Crafts.First(c => c.Id == id);
    public CraftWeapon Weapon(string id) => Weapons.First(w => w.Id == id);
    public UfoType Ufo(string id) => Ufos.First(u => u.Id == id);

    /// <summary>The funding country a point belongs to, if any.</summary>
    public Country? CountryAt(GeoPoint at) => Countries
        .Select(c => (Country: c, Distance: at.DistanceTo(new GeoPoint(c.Lat, c.Lon)) / c.Radius))
        .Where(c => c.Distance <= 1)
        .OrderBy(c => c.Distance)
        .Select(c => c.Country)
        .FirstOrDefault();
}

/// <summary>A place on the globe, in degrees.</summary>
public readonly record struct GeoPoint(double Lat, double Lon)
{
    private const double NauticalRadius = 3440;

    private (double X, double Y, double Z) Vector
    {
        get
        {
            var (lat, lon) = (Lat * Math.PI / 180, Lon * Math.PI / 180);
            return (Math.Cos(lat) * Math.Cos(lon), Math.Cos(lat) * Math.Sin(lon), Math.Sin(lat));
        }
    }

    private static GeoPoint From(double x, double y, double z) =>
        new(Math.Atan2(z, Math.Sqrt(x * x + y * y)) * 180 / Math.PI, Math.Atan2(y, x) * 180 / Math.PI);

    /// <summary>Great-circle distance in nautical miles.</summary>
    public double DistanceTo(GeoPoint other)
    {
        var (a, b) = (Vector, other.Vector);
        return Math.Acos(Math.Clamp(a.X * b.X + a.Y * b.Y + a.Z * b.Z, -1, 1)) * NauticalRadius;
    }

    /// <summary>The point reached by going so far along the great circle towards the target, stopping there.</summary>
    public GeoPoint Toward(GeoPoint target, double miles)
    {
        var total = DistanceTo(target);
        if (total <= miles || total < 1e-6) return target;
        var angle = total / NauticalRadius;
        var t = miles / total;
        var (a, b) = (Vector, target.Vector);
        var (p, q) = (Math.Sin((1 - t) * angle) / Math.Sin(angle), Math.Sin(t * angle) / Math.Sin(angle));
        return From(p * a.X + q * b.X, p * a.Y + q * b.Y, p * a.Z + q * b.Z);
    }

    /// <summary>Night by the sun's time at this longitude.</summary>
    public bool IsNight(int minuteUtc)
    {
        var local = ((minuteUtc / 60.0 + Lon / 15) % 24 + 24) % 24;
        return local < 6 || local >= 19;
    }
}
