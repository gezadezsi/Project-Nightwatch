using System;
using System.Collections.Generic;
using System.Linq;

namespace Nightwatch.Core;

public sealed partial class Campaign
{
    public WorldRules World { get; }

    public GeoPoint Base => new(State.BaseLat, State.BaseLon);

    /// <summary>What the countries pay between them each month.</summary>
    public int Grant => State.Countries.Where(c => !c.Pact).Sum(c => c.Funding);

    /// <summary>The base can be moved until the first minute has passed.</summary>
    public bool CanPlaceBase => State.Day == 0 && State.Minute == 0;

    public void PlaceBase(GeoPoint at)
    {
        if (!CanPlaceBase) return;
        (State.BaseLat, State.BaseLon) = (at.Lat, at.Lon);
        foreach (var craft in State.Craft) craft.At = at;
    }

    private void FoundWorld()
    {
        State.BaseLat = World.StartBase[0];
        State.BaseLon = World.StartBase[1];
        foreach (var country in World.Countries)
            State.Countries.Add(new CountryState { Id = country.Id, Funding = _random.Range(country.Funding[0], country.Funding[1]) * 1000 });
        AddCraft("interceptor");
        AddCraft("transport");
    }

    private void AddCraft(string type)
    {
        State.Craft.Add(new CraftState
        {
            Number = State.NextNumber++,
            Type = type,
            At = Base,
            Pods = World.Loadout.Take(World.Craft(type).Pods).ToList(),
        });
    }

    public int HangarSpace => State.Facilities.Count(f => f.DaysLeft == 0 && f.Id == "hangar");

    public bool CanBuyCraft(string type) => World.Craft(type).Price > 0 && State.Money >= World.Craft(type).Price
        && State.Craft.Count + CraftOnOrder < HangarSpace;

    public bool BuyCraft(string type)
    {
        if (!CanBuyCraft(type)) return false;
        State.Money -= World.Craft(type).Price;
        AddCraft(type);
        Record(new Notice("history.bought", type));
        return true;
    }

    public bool CanSellCraft(CraftState craft) => craft.Status == CraftStatus.Home && State.Craft.Contains(craft);

    /// <summary>
    /// Gets rid of a craft at home. It pays nothing, as in the original, but its monthly fee stops. Weapons of
    /// our own making go back to the stores; its crew and load stay at base.
    /// </summary>
    public bool SellCraft(CraftState craft)
    {
        if (!CanSellCraft(craft)) return false;
        foreach (var pod in craft.Pods)
            if (World.Weapons.First(w => w.Id == pod).Item is { } item) Store(item, 1);

        var first = World.Craft(craft.Type).Seats > 0 && IsFirstTransport(craft);
        // With another transport left, this crew stands down: they are not moved over to it unasked.
        if (World.Craft(craft.Type).Seats > 0 && Transports.Count() > 1)
            foreach (var soldier in State.Soldiers.Where(s => SquadOn(craft).Contains(s.Number)).ToList())
            {
                soldier.Reserve = true;
                soldier.Craft = 0;
            }

        State.Craft.Remove(craft);
        Record(new Notice("history.sold", craft.Type));
        if (first && Transports.FirstOrDefault() is { } next)
        {
            // The next one is now the first: it keeps its tanks and takes what is spare.
            State.Vehicles = next.Vehicles;
            next.Vehicles = new();
            next.Cargo.Clear();
            State.Cargo.Clear();
        }

        return true;
    }

    /// <summary>
    /// Swaps what hangs on a pod while the craft is at home, for the next weapon there is one of. Weapons of
    /// our own making come out of the stores and go back there.
    /// </summary>
    public bool NextWeapon(CraftState craft, int pod)
    {
        if (craft.Status != CraftStatus.Home || pod >= craft.Pods.Count) return false;
        var at = World.Weapons.FindIndex(w => w.Id == craft.Pods[pod]);
        var old = World.Weapons[at];
        for (int step = 1; step < World.Weapons.Count; step++)
        {
            var next = World.Weapons[(at + step) % World.Weapons.Count];
            if (next.Item is not null && Stock(next.Item) <= 0) continue;
            if (old.Item is not null) Store(old.Item, 1);
            if (next.Item is not null) Store(next.Item, -1);
            craft.Pods[pod] = next.Id;
            return true;
        }

        return false;
    }

    /// <summary>The alien fuel that the craft of our own building burn.</summary>
    public const string Fuel = "umbrite";

    public int FuelFor(string craft) => Rules.CraftFuel.GetValueOrDefault(craft);

    // ---- Time ----

    /// <summary>
    /// Lets up to so many minutes pass. It stops early when something needs the player, and says what happened.
    /// </summary>
    public IReadOnlyList<Notice> Advance(int minutes)
    {
        var news = new List<Notice>();
        for (int i = 0; i < minutes; i++)
        {
            if (Over || State.Out is not null || State.Fight is not null || State.Assault != 0) break;
            Minute(news);
            if (news.Any(n => n.Key != "news.stalled") || State.Craft.Any(c => c.Status == CraftStatus.Waiting)) break;
        }

        Sync();
        return news;
    }

    /// <summary>Lets a whole day pass, whatever happens on the way.</summary>
    public IReadOnlyList<Notice> NextDay()
    {
        var news = new List<Notice>();
        var day = State.Day + 1;
        while (State.Day < day && !Over && State.Out is null)
        {
            // Nobody is at the controls, so air fights are broken off.
            if (State.Fight is not null) EndFight(news);
            foreach (var craft in State.Craft.Where(c => c.Status == CraftStatus.Waiting)) craft.Status = CraftStatus.Returning;
            // An attack nobody answers passes by; this is only used to skip time.
            if (UfoNumbered(State.Assault) is { } raider) Remove(raider);
            State.Assault = 0;
            Minute(news);
        }

        Sync();
        return news;
    }

    private void Minute(List<Notice> news)
    {
        var known = news.Count;
        Live(news);
        Record(news.Skip(known));
    }

    private void Live(List<Notice> news)
    {
        State.Minute++;
        MoveUfos(news);
        MoveCraft(news);
        if (State.Minute % 30 == 0)
        {
            SpawnUfo();
            Scan(news);
        }

        if (State.Minute < 1440) return;
        State.Minute = 0;
        DayPasses(news);
    }

    // ---- UFOs ----

    private T Weighted<T>(IReadOnlyDictionary<T, int> weights) where T : notnull
    {
        var roll = _random.Range(1, weights.Values.Sum());
        return weights.First(w => (roll -= w.Value) <= 0).Key;
    }

    /// <summary>A spot in or near one of the funding countries.</summary>
    private GeoPoint SomePlace()
    {
        var near = _random.Range(1, 100) <= World.NearBasePercent;
        var choice = World.Countries.Where(c => !near || Base.DistanceTo(new GeoPoint(c.Lat, c.Lon)) <= World.NearBaseDistance).ToList();
        var country = choice.Count > 0
            ? choice[_random.Range(0, choice.Count - 1)]
            : World.Countries[_random.Range(0, World.Countries.Count - 1)];
        var spread = country.Radius / 120;
        return new GeoPoint(
            Math.Clamp(country.Lat + _random.Range(-100, 100) / 100.0 * spread, -70, 70),
            country.Lon + _random.Range(-100, 100) / 100.0 * spread);
    }

    private void SpawnUfo()
    {
        // The chance is given per day and rolled every half hour.
        if (_random.Range(1, 48 * 100) > World.SpawnPerDayPercent) return;
        Launch(Weighted(World.TypeWeights), Weighted(World.MissionWeights));
    }

    public UfoState Launch(string type, string mission)
    {
        var goal = SomePlace();
        var from = new GeoPoint(Math.Clamp(goal.Lat + _random.Range(-25, 25), -70, 70), goal.Lon + _random.Range(20, 45) * (_random.Range(0, 1) * 2 - 1));
        var ufo = new UfoState
        {
            Number = State.NextNumber++,
            Type = type,
            Mission = mission,
            At = from,
            Route = [goal, SomePlace()],
            Speed = World.Ufo(type).Speed * World.CruisePercent.Roll(_random) / 100,
        };
        State.Ufos.Add(ufo);
        return ufo;
    }

    private void MoveUfos(List<Notice> news)
    {
        foreach (var ufo in State.Ufos.ToList())
        {
            if (ufo.Status == UfoStatus.Base || ufo.Number == State.Assault) continue;

            if (ufo.Status != UfoStatus.Flying)
            {
                if (--ufo.Minutes > 0) continue;
                switch (ufo.Status)
                {
                    case UfoStatus.Landed:
                        TakeOff(ufo, news);
                        break;
                    case UfoStatus.Terror:
                        State.Score -= Rules.Score.TerrorIgnored;
                        Blame(ufo.At, Rules.Score.TerrorIgnored);
                        Remove(ufo);
                        news.Add(new Notice("news.expired", "terror"));
                        break;
                    default:
                        Remove(ufo);
                        break;
                }

                continue;
            }

            ufo.At = ufo.At.Toward(ufo.Route[0], ufo.Speed / 60.0);
            if (ufo.At != ufo.Route[0]) continue;

            ufo.Route.RemoveAt(0);
            if (ufo.Mission == "assault")
            {
                Arrive(ufo, news);
                continue;
            }

            var arrived = ufo.Route.Count == 1;
            if (arrived && ufo.Mission == "terror")
                Ground(ufo, UfoStatus.Terror, World.TerrorHours, "terror", news);
            else if (arrived && ufo.Mission == "harvest" && _random.Range(1, 100) <= World.LandPercent)
                Ground(ufo, UfoStatus.Landed, World.LandedHours, "landed", news);
            else if (ufo.Route.Count == 0)
                Leave(ufo);
        }
    }

    private void TakeOff(UfoState ufo, List<Notice> news)
    {
        ufo.Status = UfoStatus.Flying;
        State.Offers.RemoveAll(o => o.Ufo == ufo.Number);
        if (ufo.Detected) news.Add(new Notice("news.tookOff", "", ufo.Number));
    }

    private void Leave(UfoState ufo)
    {
        // It did what it came for.
        var points = World.Ufo(ufo.Type).Activity;
        State.Score -= points;
        Blame(ufo.At, points);
        Remove(ufo);
    }

    private void Blame(GeoPoint at, int points) => Credit(at, -points);

    private void Credit(GeoPoint at, int points)
    {
        if (World.CountryAt(at) is { } country)
            State.Countries.First(c => c.Id == country.Id).Score += points;
    }

    private void Ground(UfoState ufo, UfoStatus status, Range hours, string mission, List<Notice> news)
    {
        ufo.Status = status;
        ufo.Minutes = hours.Roll(_random) * 60;
        // A terror attack is news everywhere; a landing is only known if the craft was tracked.
        if (status == UfoStatus.Terror) ufo.Detected = true;
        if (!ufo.Detected) return;
        Report(ufo, mission);
        news.Add(new Notice("news.report", mission, ufo.Number));
    }

    private void Report(UfoState ufo, string mission)
    {
        if (State.Offers.Any(o => o.Ufo == ufo.Number)) return;
        State.Offers.Add(new Offer { Ufo = ufo.Number, Mission = mission, Craft = ufo.Type, Seed = _random.NextUInt64() });
    }

    private void Remove(UfoState ufo)
    {
        State.Ufos.Remove(ufo);
        State.Offers.RemoveAll(o => o.Ufo == ufo.Number);
    }

    // ---- Radar ----

    private void Scan(List<Notice> news)
    {
        var radars = State.Facilities.Where(f => f.DaysLeft == 0 && World.Radar.ContainsKey(f.Id)).Select(f => f.Id).Distinct()
            .Select(id => World.Radar[id]).ToList();
        foreach (var ufo in State.Ufos.ToList())
        {
            var distance = Base.DistanceTo(ufo.At);
            var nearCraft = State.Craft.Any(c => c.Status != CraftStatus.Home && c.At.DistanceTo(ufo.At) <= World.CraftSensorRange);
            if (ufo.Status == UfoStatus.Base) continue;
            var inRange = radars.Where(r => distance <= r.Range).ToList();
            if (ufo.Detected)
            {
                // Sites once found stay on the map; a flying craft is lost when it leaves every sensor.
                if (ufo.Status == UfoStatus.Flying && !nearCraft && inRange.Count == 0)
                {
                    ufo.Detected = false;
                    news.Add(new Notice("news.contactLost", "", ufo.Number));
                }

                continue;
            }

            if (!nearCraft && !(inRange.Count > 0 && _random.Range(1, 100) <= inRange.Sum(r => r.Chance))) continue;
            ufo.Detected = true;
            news.Add(new Notice("news.contact", "", ufo.Number));
            if (ufo.Status == UfoStatus.Landed) Report(ufo, "landed");
        }
    }

    // ---- Craft ----

    public UfoState? UfoNumbered(int number) => State.Ufos.FirstOrDefault(u => u.Number == number);

    /// <summary>Sends a craft after a detected UFO. Interceptors chase flying ones; transports visit sites.</summary>
    public bool CanSend(CraftState craft, UfoState ufo)
    {
        if (!ufo.Detected || craft.Turnaround > 0 || craft.Status == CraftStatus.Waiting) return false;
        // Fuel is taken on leaving the hangar.
        if (craft.Status == CraftStatus.Home && Stock(Fuel) < FuelFor(craft.Type)) return false;
        var type = World.Craft(craft.Type);
        if (type.Pods > 0 && ufo.Status == UfoStatus.Flying) return craft.Damage < type.Hull / 2;
        return type.Seats > 0 && SquadOn(craft).Count > 0 && State.Offers.Any(o => o.Ufo == ufo.Number);
    }

    public bool Send(CraftState craft, UfoState ufo)
    {
        if (!CanSend(craft, ufo)) return false;
        if (craft.Status == CraftStatus.Home) Store(Fuel, -FuelFor(craft.Type));
        craft.Status = CraftStatus.Out;
        craft.Target = ufo.Number;
        return true;
    }

    public void Recall(CraftState craft)
    {
        if (craft.Status is CraftStatus.Out or CraftStatus.Waiting) craft.Status = CraftStatus.Returning;
    }

    private void MoveCraft(List<Notice> news)
    {
        foreach (var craft in State.Craft)
        {
            var type = World.Craft(craft.Type);
            if (craft.Turnaround > 0) craft.Turnaround--;
            if (craft.Status == CraftStatus.Home && craft.Damage > 0 && State.Minute % 60 == 0)
                craft.Damage = Math.Max(0, craft.Damage - World.RepairPerHour);

            if (craft.Status == CraftStatus.Returning)
            {
                craft.At = craft.At.Toward(Base, type.Speed / 60.0);
                if (craft.At != Base) continue;
                craft.Status = CraftStatus.Home;
                craft.Turnaround = (World.RefuelHours + (type.Pods > 0 ? World.RearmHours : 0)) * 60;
                continue;
            }

            if (craft.Status != CraftStatus.Out) continue;

            var ufo = UfoNumbered(craft.Target);
            if (ufo is null || !ufo.Detected || (type.Seats == 0 && ufo.Status != UfoStatus.Flying))
            {
                craft.Status = CraftStatus.Returning;
                news.Add(new Notice("news.recalled", craft.Type, craft.Target));
                continue;
            }

            craft.At = craft.At.Toward(ufo.At, type.Speed / 60.0);
            var distance = craft.At.DistanceTo(ufo.At);
            if (type.Seats > 0 && !(type.Pods > 0 && ufo.Status == UfoStatus.Flying))
            {
                if (distance > 1) continue;
                if (State.Offers.Any(o => o.Ufo == ufo.Number))
                {
                    craft.Status = CraftStatus.Waiting;
                    news.Add(new Notice("news.onSite", "", ufo.Number));
                }
                else craft.Status = CraftStatus.Returning;
            }
            else if (distance <= World.EngageDistance)
            {
                StartFight(craft, ufo);
                news.Add(new Notice("news.engage", "", ufo.Number));
                return;
            }
        }
    }

    /// <summary>The mission the waiting transport has arrived at, ready for Deploy.</summary>
    public Offer? SiteReached
    {
        get
        {
            // An attack on the base needs no transport; the last mission has no place on the map.
            if (State.Assault != 0 && State.Offers.FirstOrDefault(o => o.Ufo == State.Assault) is { } defence)
            {
                defence.Night = Base.IsNight(State.Minute);
                return defence;
            }

            if (State.Offers.FirstOrDefault(o => o.Mission == "final") is { } final && State.Craft.Any(c => c.Status == CraftStatus.Waiting))
                return final;

            var craft = State.Craft.FirstOrDefault(c => c.Status == CraftStatus.Waiting);
            var offer = craft is null ? null : State.Offers.FirstOrDefault(o => o.Ufo == craft.Target);
            if (offer is null) return null;
            offer.Night = UfoNumbered(offer.Ufo)!.At.IsNight(State.Minute);
            return offer;
        }
    }

    /// <summary>After the battle the site is gone and the transport flies home.</summary>
    private void CloseSite(Offer offer, int score, bool won)
    {
        if (offer.Mission == "final")
        {
            if (won) State.Won = true;
            else State.Lost = "lost.final";
        }

        if (offer.Mission == "base_defence")
        {
            State.Assault = 0;
            if (!won) State.Lost = "lost.base";
        }

        if (UfoNumbered(offer.Ufo) is { } ufo)
        {
            // An alien base stands until it is taken.
            if (ufo.Status != UfoStatus.Base || won)
            {
                if (ufo.Status == UfoStatus.Base) score += Rules.Escalation.BaseDestroyed;
                Credit(ufo.At, score);
                Remove(ufo);
            }
        }

        foreach (var craft in State.Craft.Where(c => c.Status == CraftStatus.Waiting)) craft.Status = CraftStatus.Returning;
    }

    // ---- Countries ----

    private void ReviewCountries(List<Notice> news)
    {
        foreach (var country in State.Countries.Where(c => !c.Pact))
        {
            var mood = country.Score > World.CountryHappy ? 1 : country.Score < World.CountryUnhappy ? -1 : 0;
            // The council's overall view counts where nothing happened locally.
            if (mood == 0 && _random.Range(1, 100) <= 50)
                mood = State.Score > Rules.Score.Good ? 1 : State.Score < Rules.Score.Poor ? -1 : 0;
            country.Funding += mood * (country.Funding * Rules.GrantChange.Roll(_random) / 100);
            // A government with an alien base on its land may make its own peace.
            if (country.Score < 0 && State.Ufos.Any(u => u.Status == UfoStatus.Base && World.CountryAt(u.At)?.Id == country.Id)
                && _random.Range(1, 100) <= Rules.Escalation.PactPercent)
            {
                country.Pact = true;
                news.Add(new Notice("news.pact", country.Id));
            }

            country.Score = 0;
            if (mood != 0) news.Add(new Notice(mood > 0 ? "news.fundingUp" : "news.fundingDown", country.Id));
        }
    }
}
