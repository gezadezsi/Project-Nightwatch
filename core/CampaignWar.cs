using System;
using System.Collections.Generic;
using System.Linq;

namespace Nightwatch.Core;

public sealed partial class Campaign
{
    /// <summary>Whole months since the campaign began.</summary>
    public int Month => (Date.Year - Start.Year) * 12 + Date.Month - Start.Month;

    public bool Over => State.Won || State.Lost is not null;

    public Difficulty Difficulty => Rules.Difficulties[State.Difficulty];

    /// <summary>How hard the aliens of a mission are now.</summary>
    public Threat ThreatFor(string mission, CombatRules combat)
    {
        var war = Rules.Escalation;
        var leaders = Month >= war.LeadersFromMonth || mission is "alien_base" or "final" or "base_defence" ? 1 : 0;
        return new Threat(Math.Min(war.MaxExtraAliens, Month / war.MonthsPerExtraAlien) + Difficulty.ExtraAliens,
            mission == "final" ? 3 : leaders, mission is "alien_base" or "final", Difficulty.SkillPercent,
            mission is "landed" or "crashed" or "alien_base",
            mission is "alien_base" or "final" || Month >= combat.AliensHeavyMonth ? 2 : Month >= combat.AliensRifleMonth ? 1 : 0);
    }

    // ---- Alien bases and attacks on ours ----

    public UfoState FoundAlienBase()
    {
        GeoPoint at;
        var tries = 0;
        do at = SomePlace();
        while (!Map.IsLand(at) && ++tries < 50);

        var site = new UfoState { Number = State.NextNumber++, Type = "installation", Mission = "base", Status = UfoStatus.Base, At = at };
        State.Ufos.Add(site);
        return site;
    }

    private void Escalate(List<Notice> news)
    {
        var war = Rules.Escalation;
        if (Month >= war.BaseFromMonth && State.Ufos.Count(u => u.Status == UfoStatus.Base) < war.MaxBases
            && _random.Range(1, 100) <= war.BasePercent)
            FoundAlienBase();

        if (Month >= war.AssaultFromMonth && State.Assault == 0 && _random.Range(1, 100) <= war.AssaultPercent * (100 - Hidden) / 100)
            LaunchAssault();
    }

    /// <summary>Who goes on a mission. To defend the base, reserves fight too if nobody else can.</summary>
    public IReadOnlyList<int> SquadFor(Offer offer)
    {
        if (offer.Mission != "base_defence") return SquadOn(Carrier(offer));
        var ready = Fit.Where(s => !s.Reserve).ToList();
        return (ready.Count > 0 ? ready : Fit.ToList()).Take(Rules.Personnel.MaxSquad).Select(s => s.Number).ToList();
    }

    /// <summary>The base is attacked and not one soldier can stand: it falls without a fight.</summary>
    public void Overrun()
    {
        if (State.Assault == 0 || State.Out is not null || Fit.Any()) return;
        State.Offers.RemoveAll(o => o.Ufo == State.Assault);
        State.Ufos.RemoveAll(u => u.Number == State.Assault);
        State.Assault = 0;
        State.Lost = "lost.base";
    }

    /// <summary>A destroyer heads for our base. It can still be shot down on the way.</summary>
    public UfoState LaunchAssault()
    {
        var ufo = Launch("destroyer", "assault");
        ufo.Route = [Base];
        return ufo;
    }

    private void Arrive(UfoState ufo, List<Notice> news)
    {
        ufo.Detected = true;
        if (Defend(ufo, news)) return;
        State.Assault = ufo.Number;
        ufo.Minutes = 24 * 60;
        ufo.Status = UfoStatus.Landed;
        State.Offers.Add(new Offer { Ufo = ufo.Number, Mission = "base_defence", Craft = null, Seed = _random.NextUInt64() });
        news.Add(new Notice("news.baseAttack"));
    }

    private IEnumerable<FacilityType> Built => State.Facilities.Where(f => f.DaysLeft == 0).Select(f => Rules.Facility(f.Id));

    /// <summary>How much less often a mind screen lets the aliens find the base, in percent.</summary>
    private int Hidden => Built.Select(f => f.Hides).DefaultIfEmpty().Max();

    /// <summary>The base's guns fire on the raider as it comes in; a gravity shield buys them another volley.</summary>
    private bool Defend(UfoState ufo, List<Notice> news)
    {
        var guns = Built.Where(f => f.Defence > 0).ToList();
        if (guns.Count == 0) return false;

        var type = World.Ufo(ufo.Type);
        var volleys = 1 + Built.Select(f => f.Shields).DefaultIfEmpty().Max();
        for (int volley = 0; volley < volleys; volley++)
            foreach (var gun in guns)
            {
                if (_random.Range(1, 100) > gun.HitChance) continue;
                ufo.Damage += gun.Defence * _random.Range(50, 150) / 100;
                if (ufo.Damage < type.Hull) continue;
                State.Score += type.Destroyed;
                Credit(ufo.At, type.Destroyed);
                Remove(ufo);
                news.Add(new Notice("news.baseGuns"));
                return true;
            }

        news.Add(new Notice("news.gunsFired", "", ufo.Damage * 100 / type.Hull));
        return false;
    }

    private void WatchBases(List<Notice> news)
    {
        var war = Rules.Escalation;
        foreach (var site in State.Ufos.Where(u => u.Status == UfoStatus.Base).ToList())
        {
            // What an alien base does counts against us every day.
            State.Score -= war.BaseDailyPoints;
            Blame(site.At, war.BaseDailyPoints);
            var seen = State.Craft.Any(c => c.Status != CraftStatus.Home && c.At.DistanceTo(site.At) <= World.CraftSensorRange);
            if (!site.Detected && (seen || _random.Range(1, 100) <= war.BaseFoundPercent))
            {
                site.Detected = true;
                State.Offers.Add(new Offer { Ufo = site.Number, Mission = "alien_base", Seed = _random.NextUInt64() });
                news.Add(new Notice("news.baseFound", "", site.Number));
            }
        }
    }

    /// <summary>With the alien command understood, the last mission can be flown.</summary>
    public bool CanAssaultCore => State.Researched.Contains("alien_command") && !Over && State.Out is null && State.Assault == 0
        && ReadyFlagship is { } flagship && SquadOn(flagship).Count > 0;

    /// <summary>A flagship at home, fuelled and fit to fly: the only craft that can reach their source.</summary>
    private CraftState? ReadyFlagship => State.Craft.FirstOrDefault(c => World.Craft(c.Type).Flagship
        && c.Status == CraftStatus.Home && c.Turnaround == 0 && Stock(Fuel) >= FuelFor(c.Type));

    public bool AssaultCore()
    {
        if (!CanAssaultCore) return false;
        State.Offers.RemoveAll(o => o.Mission == "final");
        State.Offers.Add(new Offer { Mission = "final", Seed = _random.NextUInt64() });
        var flagship = ReadyFlagship!;
        Store(Fuel, -FuelFor(flagship.Type));
        flagship.Status = CraftStatus.Waiting;
        Sync();
        return true;
    }

    // ---- Captives and psi training ----

    public bool InUse(string facility) => State.Facilities.Any(f => f.Id == facility && f.DaysLeft == 0);

    public int Captives => State.Stores.Where(s => s.Key.StartsWith("captive_")).Sum(s => s.Value);

    private void TrainPsi(List<Notice> news)
    {
        if (!InUse("psi_lab")) return;
        var war = Rules.Escalation;
        foreach (var soldier in State.Soldiers)
            soldier.PsiSkill = Math.Min(100, soldier.PsiSkill == 0
                ? _random.Range(war.PsiStartMin, war.PsiStartMax)
                : soldier.PsiSkill + _random.Range(1, war.PsiGainMax));
        news.Add(new Notice("news.psiTrained"));
    }
}
