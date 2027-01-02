using System;
using System.Collections.Generic;
using System.Linq;

namespace Nightwatch.Core;

public enum BodyPart { Head, Torso, LeftArm, RightArm, LeftLeg, RightLeg }

public enum PanicKind { Freeze, Flee, Berserk }

public enum MedikitUse { Heal, Stimulant, Painkiller }

public sealed partial class Battle
{
    private static void Lose(Unit unit, int morale) => unit.Morale = Math.Clamp(unit.Morale - morale, 0, 100);

    /// <summary>Morale loss and fatal wounds from a hit that took health.</summary>
    private void Suffer(Unit target, int loss)
    {
        if (loss <= 0 || !target.Alive || target.Machine) return;
        target.Wounded = true;
        Lose(target, (110 - target.Type.Bravery) * loss / 100);
        if (loss < Rules.SureWoundDamage && Random.Range(1, 100) > loss * Rules.WoundChancePerDamage) return;

        for (int i = Random.Range(1, Rules.MaxWounds); i > 0; i--)
            target.AddWound((BodyPart)Random.Range(0, 5));
    }

    /// <summary>A unit has died or passed out: it drops everything, and both sides feel a death.</summary>
    private void Fall(Unit unit, Unit? killer)
    {
        unit.Tu = 0;
        // Whoever was in the air comes down.
        while (unit.Position.Level > 0 && Map[unit.Position].Id == "air")
            unit.Position = unit.Position with { Level = unit.Position.Level - 1 };
        // A wreck is only a wreck: it leaves nothing and frightens no one.
        if (unit.Machine) return;
        DropAll(unit);
        if (unit.Alive) return;
        var slayer = killer ?? unit.LastHitBy;
        if (unit.Faction == Faction.Alien && slayer?.Faction == Faction.Player) slayer.Kills++;

        foreach (var other in Units.Where(u => u.Alive && u != unit && !u.Machine))
            if (other.Faction == Faction.Civilian || (unit.Faction == Faction.Civilian && other.Faction == Faction.Player))
                continue;
            else if (other.Faction == unit.Faction)
                Lose(other, (110 - other.Type.Bravery) / Rules.DeathMoraleDivisor);
            else
                Lose(other, -(Rules.EnemyDeathMorale + (other == killer ? Rules.KillerMorale : 0)));
    }

    private void AddStun(Unit unit, int stun, Unit? by)
    {
        var was = unit.Active;
        unit.Stun += stun;
        if (was && !unit.Active) Fall(unit, by);
    }

    /// <summary>At the start of a side's turn: wounds bleed, stun eases and the shaken may panic.</summary>
    private void Recover(Faction faction, List<BattleEvent> events)
    {
        foreach (var unit in Units.Where(u => u.Faction == faction && u.Alive).ToList())
        {
            if (unit.Wounds.Count > 0)
            {
                var loss = Math.Min(unit.Health, unit.Wounds.Count);
                unit.Health -= loss;
                if (!unit.Alive) Fall(unit, null);
                Emit(events, new Bled(unit, loss, !unit.Alive));
                if (!unit.Alive) continue;
            }

            // Nobody gets up on a tile someone else is standing on.
            if (unit.Stun > 0 && (unit.Active || unit.Stun - Rules.StunRecovery >= unit.Health || UnitAt(unit.Position) is null))
                unit.Stun = Math.Max(0, unit.Stun - Rules.StunRecovery);
        }
    }

    private void CheckPanic(Faction faction, List<BattleEvent> events)
    {
        foreach (var unit in Units.Where(u => u.Faction == faction && u.Active && u.Morale < 50).ToList())
        {
            if (!unit.Active || Random.Range(1, 100) > 100 - 2 * unit.Morale) continue;

            var kind = (PanicKind)Random.Range(0, 2);
            Emit(events, new Panicked(unit, kind));
            if (kind == PanicKind.Flee) Flee(unit, events);
            if (kind == PanicKind.Berserk) Berserk(unit, events);

            unit.Tu = 0;
            Lose(unit, -Rules.PanicRecovery);
        }
    }

    private void Flee(Unit unit, List<BattleEvent> events)
    {
        for (int attempt = 0; attempt < 20; attempt++)
        {
            var goal = unit.Position with
            {
                X = unit.Position.X + Random.Range(-Rules.FleeDistance, Rules.FleeDistance),
                Y = unit.Position.Y + Random.Range(-Rules.FleeDistance, Rules.FleeDistance),
            };
            if (PlanMove(unit, goal) is null) continue;
            events.AddRange(Move(unit, goal));
            return;
        }
    }

    /// <summary>Fires wildly around until the TU or the ammunition run out.</summary>
    private void Berserk(Unit unit, List<BattleEvent> events)
    {
        if (WeaponOf(unit)?.Snap is not { } snap || !Usable(unit, ReadyWeapon(unit)!)) return;
        while (unit.Active && AmmoOf(unit) > 0 && unit.Tu >= Shooting.Cost(unit, snap))
        {
            var (dx, dy) = ((Facing)Random.Range(0, 7)).Offset();
            unit.Facing = Facings.Towards(unit.Position, unit.Position with { X = unit.Position.X + dx, Y = unit.Position.Y + dy }, unit.Facing);
            Emit(events, new Turned(unit, unit.Facing));
            unit.Tu -= Shooting.Cost(unit, snap);
            FireBullet(unit, ReadyWeapon(unit)!, snap, new Point(unit.Position.X + dx * 5, unit.Position.Y + dy * 5, unit.Position.Level + 0.4), events);
        }
    }

    private static bool Adjacent(Position a, Position b) =>
        a.Level == b.Level && Math.Abs(a.X - b.X) <= 1 && Math.Abs(a.Y - b.Y) <= 1;

    /// <summary>The medikit or stun rod in hand, right hand first.</summary>
    public Item? Held(Unit unit, ItemKind kind) =>
        new[] { unit.Inventory.In(Slot.RightHand), unit.Inventory.In(Slot.LeftHand) }.FirstOrDefault(i => i?.Def.Kind == kind);

    /// <summary>Treats the user or someone next to them, awake or not.</summary>
    public bool UseMedikit(Unit user, Unit patient, MedikitUse use)
    {
        var kit = Held(user, ItemKind.Medikit);
        if (!user.Active || kit is null || !patient.Alive || patient.Machine || user.Tu < Rules.MedikitTu || !Adjacent(user.Position, patient.Position))
            return false;

        switch (use)
        {
            case MedikitUse.Heal when kit.Heals > 0 && patient.Wounds.Count > 0:
                kit.Heals--;
                patient.HealWound();
                patient.Health = Math.Min(patient.Type.Health, patient.Health + Rules.HealHealth);
                break;
            case MedikitUse.Stimulant when kit.Stimulants > 0:
                kit.Stimulants--;
                patient.Stun = Math.Max(0, patient.Stun - Rules.StimulantStun);
                patient.Energy = Math.Min(patient.Type.Energy, patient.Energy + Rules.StimulantEnergy);
                break;
            case MedikitUse.Painkiller when kit.Painkillers > 0:
                var lost = patient.Type.Health - patient.Health - patient.Soothed;
                if (lost <= 0) return false;
                kit.Painkillers--;
                patient.Soothed += lost;
                Lose(patient, -lost);
                break;
            default:
                return false;
        }

        user.Tu -= Rules.MedikitTu;
        UpdateSight();
        return true;
    }

    public int MeleeCost(Unit unit) => unit.Type.Tu * Rules.MeleeTuPercent / 100;

    /// <summary>A natural weapon against an adjacent enemy. Armour protects as against bullets, but never wholly.</summary>
    public IReadOnlyList<BattleEvent> Strike(Unit unit, Unit target)
    {
        var events = new List<BattleEvent>();
        if (!unit.Active || unit.Type.Melee <= 0 || !target.Active || !Hostile(unit, target)
            || !Adjacent(unit.Position, target.Position) || unit.Tu < MeleeCost(unit))
            return events;

        TurnTo(unit, target.Position);
        if (unit.Tu < MeleeCost(unit)) return events;
        unit.Tu -= MeleeCost(unit);
        var damage = Hurt(target, unit.Type.Melee, unit.Position, Rules.BlastDamage, unit, melee: true);
        Emit(events, new Struck(unit, target, damage, !target.Alive));
        React(unit, events);
        return events;
    }

    public int StunRodCost(Unit unit) => unit.Type.Tu * Rules.StunRodTuPercent / 100;

    /// <summary>Touches an adjacent enemy with a stun rod.</summary>
    public IReadOnlyList<BattleEvent> Stun(Unit unit, Unit target)
    {
        var events = new List<BattleEvent>();
        var rod = Held(unit, ItemKind.Melee);
        if (!unit.Active || rod is null || !target.Active || target.Machine || !Hostile(unit, target)
            || !Adjacent(unit.Position, target.Position) || unit.Tu < StunRodCost(unit))
            return events;

        TurnTo(unit, target.Position);
        if (unit.Tu < StunRodCost(unit)) return events;
        unit.Tu -= StunRodCost(unit);
        var stun = Random.Range(0, rod.Def.Power);
        AddStun(target, stun, unit);
        Emit(events, new Stunned(unit, target, stun, !target.Active));
        React(unit, events);
        return events;
    }
}
