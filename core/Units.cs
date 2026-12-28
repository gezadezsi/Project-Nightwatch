using System.Collections.Generic;

namespace Nightwatch.Core;

public enum Faction { Player, Alien }

/// <summary>Armour points on each faction of a unit.</summary>
public sealed record Armour(int Front, int Sides, int Rear);

public enum ArmourSide { Front, Sides, Rear }

/// <summary>The stats a unit starts a battle with.</summary>
public sealed record UnitType(string Id, int Tu, int Energy, int Health, int Reactions, int Firing, Armour Armour, string Weapon,
    int Strength = 30, int Bravery = 40, int Throwing = 60, List<string>? Kit = null);

public sealed class Unit(int number, UnitType type, Position position, Faction faction = Faction.Player)
{
    public int Number { get; } = number;
    public UnitType Type { get; } = type;
    public Faction Faction { get; } = faction;
    public Position Position { get; internal set; } = position;
    public Facing Facing { get; internal set; } = faction == Faction.Player ? Facing.North : Facing.South;
    public bool Kneeling { get; internal set; }
    public int Tu { get; internal set; } = type.Tu;
    public int Energy { get; internal set; } = type.Energy;
    public int Health { get; internal set; } = type.Health;
    public bool Alive => Health > 0;

    /// <summary>Able to act: alive and conscious.</summary>
    public bool Active => Alive;

    public Inventory Inventory { get; } = new();

    /// <summary>TU at the start of a turn. Carrying more than Strength cuts it in proportion.</summary>
    public int MaxTu => Inventory.Weight <= Type.Strength ? Type.Tu : Type.Tu * Type.Strength / Inventory.Weight;
    public Armour Armour { get; internal set; } = type.Armour;
}
