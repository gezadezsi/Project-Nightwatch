using System;
using System.Collections.Generic;
using System.Linq;

namespace Nightwatch.Core;

/// <summary>What a finished mission brought back.</summary>
public sealed record Outcome(bool Won, int Score, int Lost, int Returned, IReadOnlyDictionary<string, int> Loot)
{
    public IReadOnlyList<Honour> Honours { get; init; } = [];
}

/// <summary>A promotion with what it improved, or, with no stat, the Purple Heart.</summary>
public sealed record Honour(string Name, int Rank, string Stat = "", int Points = 0);

public sealed partial class Campaign
{
    public IEnumerable<SoldierState> Fit => State.Soldiers.Where(s => s.WoundedDays == 0);

    /// <summary>Who goes if the first transport is sent now.</summary>
    public IReadOnlyList<int> Squad => SquadOn();

    public IReadOnlyList<string> VehiclesGoing => VehiclesOn();

    public int SoldierPlaces => PlacesOn();

    /// <summary>
    /// Sends soldiers to a reported mission. They take what they took last time, as far as the stores allow;
    /// the rest of the stores goes along as supply.
    /// </summary>
    public Battle? Deploy(Offer offer, IReadOnlyList<int> numbers, MissionBook book, string terrainJson, UnitRoster roster,
        CombatRules combat, Armory armory)
    {
        var carrier = Carrier(offer);
        var home = offer.Mission == "base_defence";
        // At home every tank that was marked for any transport stands ready.
        var vehicles = home
            ? Transports.SelectMany(c => VehiclesOn(IsFirstTransport(c) ? null : c)).Take(Rules.Vehicles.Max).ToList()
            : VehiclesOn(carrier).ToList();
        var squad = numbers.Distinct().Select(n => Fit.FirstOrDefault(s => s.Number == n)).OfType<SoldierState>()
            .Take(Rules.Personnel.MaxSquad - vehicles.Count * Rules.Vehicles.Places).ToList();
        if (State.Out is not null || squad.Count == 0 || !State.Offers.Contains(offer)) return null;
        var threat = ThreatFor(offer.Mission, combat);

        var types = squad.Select(s => new UnitType("soldier", s.Tu, s.Energy, s.Health, s.Reactions, s.Firing, Rules.Armour[s.Armour], "",
            s.Strength, s.Bravery, s.Throwing, [], 0, s.PsiSkill, s.PsiStrength))
            .Concat(vehicles.Select(id => roster.Vehicles!.First(v => v.Id == Rules.Vehicles.Types.First(t => t.Id == id).Unit)))
            .ToList();
        var stored = State.Stores.Where(s => armory.Items.Items.Any(i => i.Id == s.Key)).ToList();
        // At home everything is to hand; elsewhere only what was loaded.
        var supply = stored.ToDictionary(s => s.Key, s => home ? s.Value : CargoCount(s.Key, carrier));
        var left = stored.Where(s => supply[s.Key] < s.Value).ToDictionary(s => s.Key, s => s.Value - supply[s.Key]);
        var locked = Rules.Goods.Where(g => g.Alien && !State.Researched.Contains(g.Id)).Select(g => g.Id).ToHashSet();

        var battle = Battle.Start(book, offer.Mission, terrainJson, roster, combat, armory, offer.Seed, types, supply, offer.Craft, threat);
        battle.Eased = State.Eased;
        battle.Night = offer.Night;
        battle.Locked = locked;

        for (int i = 0; i < squad.Count; i++)
        {
            battle.Units[i].Name = squad[i].Name;
            Equip(battle, battle.Units[i], squad[i]);
        }

        State.Offers.Remove(offer);
        State.Out = new Deployment
        {
            Offer = offer,
            Left = left,
            Craft = carrier?.Number ?? 0,
            Soldiers = squad.Select(s => s.Number).ToList(),
            // Only those that found a place to start.
            Vehicles = vehicles.Take(battle.Units.Count(u => u.Faction == Faction.Player) - squad.Count).ToList(),
        };
        return battle;
    }

    private static void Equip(Battle battle, Unit unit, SoldierState soldier)
    {
        if (soldier.Loadout.Count > 0)
        {
            foreach (var carried in soldier.Loadout)
                if (battle.Supply.FirstOrDefault(i => i.Def.Id == carried.Id) is { } item)
                    battle.Equip(unit, item, carried.Slot, carried.X, carried.Y);
            return;
        }

        // A new soldier takes a rifle, two clips and a grenade.
        foreach (var id in new[] { "rifle", "rifle_clip", "rifle_clip", "grenade" })
            if (battle.Supply.FirstOrDefault(i => i.Def.Id == id) is { } item)
            {
                if (item.Def.Kind == ItemKind.Weapon) battle.Equip(unit, item, Slot.RightHand);
                else
                    for (int x = 0; x < 4; x++)
                        if (battle.Equip(unit, item, Slot.Belt, x))
                            break;
            }
    }

    /// <summary>
    /// To be called once the squad is equipped: loads each carried weapon from a clip in the supply and remembers
    /// what every soldier took.
    /// </summary>
    public void BeginMission(Battle battle)
    {
        if (State.Out is not { } squad) return;
        foreach (var unit in battle.Units.Where(u => u.Faction == Faction.Player))
            battle.PayForAmmo(unit);

        for (int i = 0; i < squad.Soldiers.Count; i++)
            State.Soldiers.First(s => s.Number == squad.Soldiers[i]).Loadout = battle.Units[i].Inventory.Items
                .Select(p => new CarriedItem { Id = p.Item.Def.Id, Slot = p.Slot, X = p.X, Y = p.Y })
                .ToList();
    }

    /// <summary>Calls the squad back before the battle has begun.</summary>
    public void CancelDeployment()
    {
        if (State.Out is not { } squad) return;
        State.Offers.Add(squad.Offer);
        State.Out = null;
        foreach (var craft in State.Craft.Where(c => c.Status == CraftStatus.Waiting)) craft.Status = CraftStatus.Returning;
    }

    /// <summary>
    /// What an alien craft or base held. A crash burns half the fuel, and each of the other things comes
    /// through only by chance.
    /// </summary>
    private void Salvage(string mission, string? craft, Dictionary<string, int> loot)
    {
        var source = mission == "alien_base" ? "installation" : mission is "base_defence" or "final" ? "" : craft ?? "";
        foreach (var (id, held) in Rules.Salvage.GetValueOrDefault(source) ?? new())
        {
            var count = held;
            if (mission == "crashed")
                count = id == Fuel ? held / 2 : Enumerable.Range(0, held).Count(_ => _random.Range(1, 100) <= Rules.CrashSurvivalPercent);
            if (count > 0) loot[id] = loot.GetValueOrDefault(id) + count;
        }
    }

    /// <summary>The stunned go home in a containment cell, if there is one.</summary>
    private void TakeCaptives(Battle battle, Dictionary<string, int> loot)
    {
        if (!InUse("containment")) return;
        foreach (var alien in battle.Units.Where(u => u.Faction == Faction.Alien && u.Alive && !u.Active))
        {
            if (Captives >= Rules.Escalation.CaptiveSpace) return;
            var rank = alien.Type.Id.EndsWith("_commander") ? "commander" : alien.Type.Id.EndsWith("_leader") ? "leader"
                : alien.Type.Id.EndsWith("_navigator") ? "navigator" : "soldier";
            Store($"captive_{rank}", 1);
            loot[$"captive_{rank}"] = loot.GetValueOrDefault($"captive_{rank}") + 1;
        }
    }

    /// <summary>A weapon with rounds left gives its clip back.</summary>
    private static void Unload(Item item, Action<string, int> add)
    {
        add(item.Def.Id, 1);
        if (item.Def is { Kind: ItemKind.Weapon, Clip: { } clip } && item.Rounds > 0) add(clip, 1);
    }

    /// <summary>Brings home the survivors and the spoils of a finished or abandoned battle.</summary>
    public Outcome Finish(Battle battle)
    {
        var squad = State.Out ?? throw new InvalidOperationException("No squad is out.");
        if (battle.Winner is not { } winner) throw new InvalidOperationException("The battle is not over.");
        var won = winner == Faction.Player;
        // A squad that gives up leaves behind those who cannot walk; a squad that is wiped out leaves everyone.
        bool Returns(Unit u) => u.Alive && (won || (battle.Aborted && u.Active));

        var soldiers = battle.Units.Where(u => u.Faction == Faction.Player).ToList();
        var lost = 0;
        var returned = new List<Item>();
        var honours = new List<Honour>();
        for (int i = 0; i < squad.Soldiers.Count; i++)
        {
            var unit = soldiers[i];
            var soldier = State.Soldiers.First(s => s.Number == squad.Soldiers[i]);
            if (!Returns(unit))
            {
                State.Soldiers.Remove(soldier);
                lost++;
                continue;
            }

            returned.AddRange(unit.Inventory.Items.Select(p => p.Item));
            soldier.Missions++;
            Decorate(soldier, unit, honours);
            soldier.WoundedDays = (unit.Type.Health - unit.Health) / 2 + unit.Wounds.Count * 5;
            // Experience.
            soldier.Firing = Math.Min(120, soldier.Firing + _random.Range(0, 3));
            soldier.Reactions = Math.Min(100, soldier.Reactions + _random.Range(0, 2));
            soldier.Bravery = Math.Min(100, soldier.Bravery + (_random.Range(1, 100) <= 20 ? 10 : 0));
        }

        // Vehicles stay in the stores while they are away; a wreck is struck off.
        for (int i = 0; i < squad.Vehicles.Count; i++)
            if (!Returns(soldiers[squad.Soldiers.Count + i]))
            {
                Store(squad.Vehicles[i], -1);
                State.Craft.FirstOrDefault(c => c.Number == squad.Craft)?.Vehicles.Remove(squad.Vehicles[i]);
            }

        // The stores that went along are replaced by what came back.
        foreach (var id in State.Stores.Keys.Where(id => battle.Armory.Items.Items.Any(i => i.Id == id)).ToList())
            State.Stores.Remove(id);
        foreach (var item in returned) Unload(item, Store);
        foreach (var item in battle.Supply) Store(item.Def.Id, 1);
        foreach (var (id, count) in squad.Left) Store(id, count);

        var loot = new Dictionary<string, int>();
        if (won)
        {
            foreach (var (_, item) in battle.GroundItems)
            {
                // Lit grenades and flares are used up.
                if (item.Timer >= 0 || item.Def.Kind == ItemKind.Flare) continue;
                Unload(item, (id, count) => loot[id] = loot.GetValueOrDefault(id) + count);
            }

            var alloys = Rules.Alloys.GetValueOrDefault(squad.Offer.Mission is "base_defence" or "alien_base" or "final" ? "" : battle.Craft ?? "");
            if (squad.Offer.Mission == "crashed") alloys = alloys * Rules.CrashedAlloyPercent / 100;
            if (alloys > 0) loot["alien_alloys"] = alloys;
            Salvage(squad.Offer.Mission, battle.Craft, loot);
            foreach (var (id, count) in loot) Store(id, count);
        }

        var score = 0;
        foreach (var unit in battle.Units)
        {
            if (unit.Faction == Faction.Alien)
                score += !unit.Alive ? Rules.Score.Kill : won && !unit.Active ? Rules.Score.Capture : 0;
            if (unit.Faction == Faction.Civilian)
                score += !unit.Alive ? -Rules.Score.CivilianLost : won ? Rules.Score.CivilianSaved : -Rules.Score.CivilianLost;
        }

        State.Score += score;
        Record(new Notice(won ? "history.won" : "history.lost", squad.Offer.Mission, score));
        if (lost > 0) Record(new Notice("history.fallen", "", lost));
        if (won) TakeCaptives(battle, loot);
        CloseSite(squad.Offer, score, won);
        State.Out = null;
        Sync();
        foreach (var h in honours)
            Record(new Notice(h.Stat.Length > 0 ? $"history.rank{h.Rank}" : "history.heart", h.Name));
        return new Outcome(won, score, lost, squad.Soldiers.Count - lost, loot) { Honours = honours };
    }
}
