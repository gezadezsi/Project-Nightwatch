using System.Collections.Generic;

namespace Nightwatch.Core;

public enum Faction { Player, Alien, Civilian }

/// <summary>Armour points on each faction of a unit.</summary>
public sealed record Armour(int Front, int Sides, int Rear, bool Fireproof = false, bool Flies = false, bool Sealed = false,
    int MeleeThroughPercent = 0);

public enum ArmourSide { Front, Sides, Rear }

/// <summary>The stats a unit starts a battle with.</summary>
public sealed record UnitType(string Id, int Tu, int Energy, int Health, int Reactions, int Firing, Armour Armour, string Weapon,
    int Strength = 30, int Bravery = 40, int Throwing = 60, List<string>? Kit = null, int Melee = 0, int PsiSkill = 0, int PsiStrength = 50,
    bool Flies = false, bool Machine = false);

public sealed class Unit(int number, UnitType type, Position position, Faction faction = Faction.Player)
{
    public int Number { get; } = number;

    /// <summary>A soldier's own name; empty for everyone else.</summary>
    public string Name { get; set; } = "";
    public UnitType Type { get; } = type;
    public Faction Faction { get; } = faction;
    public Position Position { get; internal set; } = position;
    public Facing Facing { get; internal set; } = faction == Faction.Player ? Facing.North : Facing.South;
    public bool Kneeling { get; internal set; }

    /// <summary>Told not to take reaction shots; shooting on orders is unaffected.</summary>
    public bool HoldFire { get; set; }
    public int Tu { get; internal set; } = type.Tu;
    public int Energy { get; internal set; } = type.Energy;
    public int Health { get; internal set; } = type.Health;
    public bool Alive => Health > 0;

    /// <summary>Aliens this soldier has killed in this battle.</summary>
    public int Kills { get; internal set; }

    /// <summary>Whether he has lost any health in this battle, healed since or not.</summary>
    public bool Wounded { get; internal set; }

    /// <summary>Who last hurt it, to be credited if it bleeds or burns to death.</summary>
    internal Unit? LastHitBy { get; set; }

    /// <summary>A vehicle: no nerves, no wounds, nothing to carry or drop.</summary>
    public bool Machine => Type.Machine;

    /// <summary>Can rise into the open air, by its own motors or those of its suit.</summary>
    public bool Flies => Type.Flies || Type.Armour.Flies;

    /// <summary>Stun at or above health knocks a unit out.</summary>
    public int Stun { get; internal set; }

    /// <summary>Able to act: alive and conscious.</summary>
    public bool Active => Alive && Stun < Health;

    public int Morale { get; internal set; } = 100;

    private readonly List<BodyPart> _wounds = new();

    /// <summary>Fatal wounds. Each costs a point of health every turn.</summary>
    public IReadOnlyList<BodyPart> Wounds => _wounds;

    internal int Soothed { get; set; }

    /// <summary>Under another mind: the next turn is lost.</summary>
    public bool Dazed { get; internal set; }

    internal void AddWound(BodyPart part) => _wounds.Add(part);

    /// <summary>Closes one wound, those that spoil aim first.</summary>
    internal void HealWound()
    {
        var index = _wounds.FindIndex(SpoilsAim);
        _wounds.RemoveAt(index < 0 ? 0 : index);
    }

    public static bool SpoilsAim(BodyPart part) => part is BodyPart.Head or BodyPart.LeftArm or BodyPart.RightArm;

    public Inventory Inventory { get; } = new();

    /// <summary>TU at the start of a turn. Carrying more than Strength cuts it in proportion.</summary>
    public int MaxTu => Inventory.Weight <= Type.Strength ? Type.Tu : Type.Tu * Type.Strength / Inventory.Weight;
    public Armour Armour { get; internal set; } = type.Armour;
}
