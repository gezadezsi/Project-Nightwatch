using System;
using System.Collections.Generic;
using System.Linq;

namespace Nightwatch.Core;

public sealed partial class Campaign
{
    private void StartFight(CraftState craft, UfoState ufo)
    {
        State.Fight = new Fight
        {
            Craft = craft.Number,
            Ufo = ufo.Number,
            Distance = World.InterceptKm,
            Shots = craft.Pods.Select(p => Loaded(World.Weapon(p))).ToList(),
            Cooldown = craft.Pods.Select(_ => 0).ToList(),
        };
    }

    private int Loaded(CraftWeapon weapon) => weapon.Ammo is null ? weapon.Shots : Math.Min(weapon.Shots, Stock(weapon.Ammo));

    public CraftState FightCraft => State.Craft.First(c => c.Number == State.Fight!.Craft);
    public UfoState FightUfo => UfoNumbered(State.Fight!.Ufo)!;

    /// <summary>The distance in km the chosen mode tries to hold.</summary>
    private int Wanted(Fight fight, CraftState craft)
    {
        var ranges = craft.Pods.Select((p, i) => (World.Weapon(p).Range, Shots: fight.Shots[i])).Where(w => w.Shots > 0).Select(w => w.Range).ToList();
        var reach = ranges.Count > 0 ? ranges.Max() : World.InterceptKm;
        return fight.Mode switch
        {
            CombatMode.Aggressive => ranges.Count > 0 ? ranges.Min() : World.InterceptKm,
            CombatMode.Standoff => World.InterceptKm,
            CombatMode.BreakOff => World.InterceptKm,
            _ => reach,
        };
    }

    /// <summary>One moment of an air fight. Returns a message when something worth telling happens.</summary>
    public Notice? FightTick()
    {
        var told = Exchange();
        // The blow by blow stays out of the log; how it ended goes in.
        if (told is not null && !told.Key.StartsWith("fight.")) Record(told);
        return told;
    }

    private Notice? Exchange()
    {
        if (State.Fight is not { } fight) return null;
        var (craft, ufo) = (FightCraft, FightUfo);
        var (ship, enemy) = (World.Craft(craft.Type), World.Ufo(ufo.Type));
        fight.Ticks++;

        var wanted = Wanted(fight, craft);
        fight.Distance += Math.Clamp(wanted - fight.Distance, -World.ClosingKmPerTick, World.ClosingKmPerTick);
        if (fight.Mode == CombatMode.BreakOff && fight.Distance >= World.InterceptKm)
            return Disengage("news.brokeOff");

        Notice? told = null;
        for (int i = 0; i < craft.Pods.Count; i++)
        {
            var weapon = World.Weapon(craft.Pods[i]);
            if (fight.Cooldown[i] > 0) fight.Cooldown[i]--;
            if (fight.Mode is CombatMode.BreakOff or CombatMode.Standoff || fight.Cooldown[i] > 0 || fight.Shots[i] <= 0 || fight.Distance > weapon.Range)
                continue;

            if (weapon.Ammo is { } ammo)
            {
                if (Stock(ammo) <= 0)
                {
                    fight.Shots[i] = 0;
                    continue;
                }

                Store(ammo, -1);
            }

            fight.Shots[i]--;
            // Missiles come slower from a careful pilot.
            fight.Cooldown[i] = weapon.Reload <= 1 ? weapon.Reload : fight.Mode switch
            {
                CombatMode.Aggressive => weapon.Reload,
                CombatMode.Standard => weapon.Reload * 3 / 2,
                _ => weapon.Reload * 2,
            };
            if (_random.Range(1, 100) > weapon.Accuracy * enemy.Size) continue;
            ufo.Damage += weapon.Damage * _random.Range(50, 100) / 100;
            told = new Notice("fight.hit", craft.Pods[i], ufo.Damage * 100 / enemy.Hull);
        }

        if (ufo.Damage >= enemy.Hull) return Destroyed(ufo, enemy);
        if (ufo.Damage > enemy.Hull / 2) return ShotDown(ufo, enemy);

        if (fight.UfoCooldown > 0) fight.UfoCooldown--;
        else if (enemy.Power > 0 && fight.Distance <= enemy.Range)
        {
            fight.UfoCooldown = World.UfoReload;
            if (_random.Range(1, 100) <= World.UfoAccuracy)
            {
                craft.Damage += enemy.Power * _random.Range(0, 100) / 100;
                told = new Notice("fight.damaged", "", craft.Damage * 100 / ship.Hull);
            }
        }

        if (craft.Damage >= ship.Hull)
        {
            State.Craft.Remove(craft);
            State.Score -= World.CraftLost;
            State.Fight = null;
            Sync();
            return new Notice("news.craftLost", ship.Id);
        }

        // With nothing left to fire, or after too long, the UFO gets away.
        if (fight.Shots.All(s => s <= 0) || fight.Ticks >= World.FightLimit) return Disengage("news.escaped");
        Sync();
        return told;
    }

    private Notice Disengage(string key)
    {
        var craft = FightCraft;
        craft.Status = CraftStatus.Returning;
        State.Fight = null;
        Sync();
        return new Notice(key);
    }

    private void EndFight(List<Notice> news) => news.Add(Disengage("news.brokeOff"));

    private Notice Destroyed(UfoState ufo, UfoType type)
    {
        State.Score += type.Destroyed;
        Credit(ufo.At, type.Destroyed);
        var craft = FightCraft;
        craft.Status = CraftStatus.Returning;
        Remove(ufo);
        State.Fight = null;
        Sync();
        return new Notice("news.destroyed", type.Id);
    }

    private Notice ShotDown(UfoState ufo, UfoType type)
    {
        State.Score += type.Downed;
        Credit(ufo.At, type.Downed);
        var craft = FightCraft;
        craft.Status = CraftStatus.Returning;
        State.Fight = null;

        // Over open sea there is nothing to recover.
        if (!Map.IsLand(ufo.At))
        {
            Remove(ufo);
            Sync();
            return new Notice("news.sank", type.Id);
        }

        ufo.Status = UfoStatus.Crashed;
        ufo.Detected = true;
        ufo.Minutes = World.CrashHours.Roll(_random) * 60;
        ufo.Route.Clear();
        Report(ufo, "crashed");
        Sync();
        return new Notice("news.downed", type.Id);
    }
}
