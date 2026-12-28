using System.Collections.Generic;

namespace Nightwatch.Core;

public sealed record Range(int Min, int Max)
{
    public int Roll(GameRandom random) => random.Range(Min, Max);
}

public sealed record RecruitStats(Range Tu, Range Energy, Range Health, Range Reactions, Range Firing, Armour Armour, string Weapon)
{
    public UnitType Roll(GameRandom random) => new(
        "recruit", Tu.Roll(random), Energy.Roll(random), Health.Roll(random), Reactions.Roll(random), Firing.Roll(random), Armour, Weapon);
}

/// <summary>Who takes part in a battle, read from data/units.json.</summary>
public sealed record UnitRoster(int Version, RecruitStats Recruit, List<UnitType> Aliens)
{
    public static UnitRoster Load(string json, string source)
    {
        var roster = Json.Read<UnitRoster>(json, source);
        if (roster.Version != 2 || roster.Aliens.Count == 0) throw new DataException($"{source}: needs version 2 and at least one alien.");
        return roster;
    }
}

/// <summary>Numbers that apply to everyone, read from data/combat.json.</summary>
public sealed record CombatRules(int Version, int KneelTu, int StandTu, int TurnTu, int ReloadTu,
    int SightRange, double EyeHeight, double KneelEyeHeight, double StandHeight, double KneelHeight, double UnitRadius,
    double KneelAccuracy, double HealthAccuracyBase, double HealthAccuracyScale, double SpreadAtZero, double SpreadAtFull,
    int AutoShots, int ShotRange, Range Damage, Range EasedDamage, int AiAutoRange, int AiAimedRange, int AiHuntTurn, int AiEngageRange)
{
    public static CombatRules Load(string json, string source)
    {
        var rules = Json.Read<CombatRules>(json, source);
        if (rules.Version != 1) throw new DataException($"{source}: version must be 1.");
        if (rules.AutoShots < 1) throw new DataException($"{source}: autoShots must be at least 1.");
        return rules;
    }
}
