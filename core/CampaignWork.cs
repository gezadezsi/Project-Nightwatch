using System;
using System.Collections.Generic;
using System.Linq;

namespace Nightwatch.Core;

public sealed partial class Campaign
{
    // ---- Research ----

    public int ScientistsAtWork => State.Projects.Sum(p => p.Scientists);
    public int IdleScientists => State.Scientists - ScientistsAtWork;

    /// <summary>Topics that can be worked on: not done, prerequisites met and any specimen in stores or already started.</summary>
    public IEnumerable<ResearchTopic> OpenTopics => Rules.Research.Where(t =>
        !State.Researched.Contains(t.Id)
        && (t.Requires ?? []).All(State.Researched.Contains)
        && (t.RequiresAny is null || t.RequiresAny.Any(State.Researched.Contains))
        && (State.Projects.Any(p => p.Id == t.Id)
            || ((t.Needs is null || Stock(t.Needs) > 0) && (t.NeedsAny is null || t.NeedsAny.Any(n => Stock(n) > 0)))));

    /// <summary>
    /// What a finished topic has given so far: products now ready, facilities, and topics now open. What still
    /// waits for something else is left out, so nothing is given away.
    /// </summary>
    public (List<Product> Products, List<string> Facilities, List<string> Topics) Unlocks(string topic) => (
        OpenProducts.Where(p => p.Research == topic || (p.Also?.Contains(topic) ?? false)).ToList(),
        Rules.Facilities.Where(f => f.Requires == topic).Select(f => f.Id).ToList(),
        OpenTopics.Where(t => (t.Requires?.Contains(topic) ?? false) || (t.RequiresAny?.Contains(topic) ?? false))
            .Select(t => t.Id).ToList());

    /// <summary>Puts one more scientist on a topic, or takes one off.</summary>
    public bool Assign(string topic, int change)
    {
        var project = State.Projects.FirstOrDefault(p => p.Id == topic);
        if (change > 0)
        {
            var type = OpenTopics.FirstOrDefault(t => t.Id == topic);
            if (type is null || change > IdleScientists || ScientistsAtWork + change > LabSpace) return false;
            if (project is null)
            {
                var spread = type.Days * Rules.ResearchVariancePercent / 100;
                State.Projects.Add(project = new Project { Id = topic, Cost = type.Days + _random.Range(-spread, spread) });
                Sync();
            }
        }
        else if (project is null || project.Scientists + change < 0)
        {
            return false;
        }

        // Progress is kept when everyone is taken off.
        project.Scientists += change;
        return true;
    }

    private void DoResearch(List<Notice> news)
    {
        foreach (var project in State.Projects.ToList())
        {
            project.Progress += project.Scientists;
            if (project.Progress < project.Cost) continue;
            State.Projects.Remove(project);
            State.Researched.Add(project.Id);
            news.Add(new Notice("news.researched", project.Id));
        }
    }

    // ---- Manufacturing ----

    public int EngineersAtWork => State.Jobs.Sum(j => j.Engineers);
    public int IdleEngineers => State.Engineers - EngineersAtWork;

    /// <summary>Workshop space taken by the items being built and the engineers building them.</summary>
    public int WorkshopUsed => State.Jobs.Sum(j => Product(j.Id).Space + j.Engineers);

    public Product Product(string id) => Rules.Manufacture.First(p => p.Id == id);

    public IEnumerable<Product> OpenProducts => Rules.Manufacture.Where(p =>
        State.Researched.Contains(p.Research) && (p.Also ?? []).All(State.Researched.Contains));

    /// <summary>Craft being built each need a hangar kept free.</summary>
    public int CraftOnOrder => State.Jobs.Where(j => Product(j.Id).Craft).Sum(j => j.Remaining);

    /// <summary>Orders one more, or one fewer, of a product.</summary>
    public bool Produce(string id, int change)
    {
        var job = State.Jobs.FirstOrDefault(j => j.Id == id);
        if (change > 0)
        {
            if (OpenProducts.All(p => p.Id != id)) return false;
            if (Product(id).Craft && State.Craft.Count + CraftOnOrder >= HangarSpace) return false;
            if (job is null)
            {
                if (WorkshopUsed + Product(id).Space > WorkshopSpace) return false;
                State.Jobs.Add(job = new Job { Id = id });
            }
        }
        else if (job is null)
        {
            return false;
        }

        job.Remaining = Math.Max(0, job.Remaining + change);
        if (job.Remaining == 0) State.Jobs.Remove(job);
        return true;
    }

    public bool Staff(string id, int change)
    {
        var job = State.Jobs.FirstOrDefault(j => j.Id == id);
        if (job is null || job.Engineers + change < 0) return false;
        if (change > 0 && (change > IdleEngineers || WorkshopUsed + change > WorkshopSpace)) return false;
        job.Engineers += change;
        return true;
    }

    private void DoManufacturing(List<Notice> news)
    {
        foreach (var job in State.Jobs.ToList())
        {
            var product = Product(job.Id);
            var hours = job.Engineers * 24;
            var made = 0;
            while (hours > 0 && job.Remaining > 0)
            {
                // Money and materials are taken when a unit is started.
                if (!job.Started)
                {
                    var materials = product.Materials ?? new();
                    if (State.Money < product.Cost || materials.Any(m => Stock(m.Key) < m.Value))
                    {
                        news.Add(new Notice("news.stalled", job.Id));
                        break;
                    }

                    State.Money -= product.Cost;
                    foreach (var (material, count) in materials) Store(material, -count);
                    job.Started = true;
                }

                var used = Math.Min(hours, product.Hours - job.Hours);
                job.Hours += used;
                hours -= used;
                if (job.Hours < product.Hours) break;

                job.Hours = 0;
                job.Started = false;
                job.Remaining--;
                made++;
                if (product.Craft) AddCraft(job.Id);
                else Store(job.Id, 1);
            }

            if (made > 0) news.Add(new Notice("news.made", job.Id, made));
            if (job.Remaining == 0) State.Jobs.Remove(job);
        }
    }
}
