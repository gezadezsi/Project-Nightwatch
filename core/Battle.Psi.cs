using System;
using System.Collections.Generic;
using System.Linq;

namespace Nightwatch.Core;

public enum PsiAttackKind { Panic, Control }

public sealed record MindAttacked(Unit Unit, Unit Target, PsiAttackKind Kind, bool Success) : BattleEvent(Unit);

public sealed partial class Battle
{
    public int PsiCost(Unit unit) => unit.Type.Tu * Rules.PsiTuPercent / 100;

    /// <summary>Can reach into minds: the aliens by nature, a soldier with skill and an amplifier in hand.</summary>
    public bool HasMind(Unit unit) => unit.Type.PsiSkill > 0 && (unit.Faction != Faction.Player || Held(unit, ItemKind.Amp) is not null);

    public bool CanPsi(Unit unit, Unit target) =>
        unit.Active && target.Active && HasMind(unit) && Hostile(unit, target) && target.Faction != Faction.Civilian && !target.Machine
        && unit.Tu >= PsiCost(unit);

    /// <summary>
    /// A contest of minds. Panic drains the target's morale. Control makes the target fire at its own side
    /// if it can, and it loses its next turn.
    /// </summary>
    public IReadOnlyList<BattleEvent> PsiAttack(Unit unit, Unit target, PsiAttackKind kind)
    {
        var events = new List<BattleEvent>();
        if (Winner is not null || !CanPsi(unit, target)) return events;

        unit.Tu -= PsiCost(unit);
        var attack = unit.Type.PsiSkill * unit.Type.PsiStrength / 50;
        var defence = target.Type.PsiStrength + target.Type.PsiSkill / 5;
        var distance = Math.Abs(unit.Position.X - target.Position.X) + Math.Abs(unit.Position.Y - target.Position.Y);
        // Control is the harder of the two.
        var success = attack - defence - distance * Rules.PsiDistancePenalty / 2 + Random.Range(0, Rules.PsiRoll)
            > (kind == PsiAttackKind.Control ? 20 : 0);
        Emit(events, new MindAttacked(unit, target, kind, success));
        if (!success) return events;

        if (kind == PsiAttackKind.Panic)
        {
            Lose(target, Rules.PsiPanicMorale);
            return events;
        }

        var friend = Units.Where(u => u != target && u.Faction == target.Faction && u.Active)
            .OrderBy(u => Math.Abs(u.Position.X - target.Position.X) + Math.Abs(u.Position.Y - target.Position.Y))
            .FirstOrDefault();
        if (friend is not null && Sight.CanSee(this, target, friend) && ReadyWeapon(target) is { } weapon && Usable(target, weapon)
            && WeaponOf(target)?.Snap is { } snap && AmmoOf(target) > 0)
        {
            // The controller lends the time the shot needs.
            target.Tu = Math.Max(target.Tu, Shooting.Cost(target, snap) + Rules.TurnTu * 4);
            events.AddRange(Fire(target, friend, FireModeKind.Snap));
        }

        target.Tu = 0;
        target.Dazed = true;
        return events;
    }
}
