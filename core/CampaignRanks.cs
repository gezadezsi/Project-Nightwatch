using System;
using System.Collections.Generic;

namespace Nightwatch.Core;

/// <summary>Ranks and medals, handed out to those who come back from a battle.</summary>
public sealed partial class Campaign
{
    private void Decorate(SoldierState soldier, Unit unit, List<Honour> honours)
    {
        soldier.Kills += unit.Kills;
        var rules = Rules.Promotion;
        while (soldier.Rank < rules.Kills.Length && soldier.Kills >= rules.Kills[soldier.Rank])
        {
            soldier.Rank++;
            var points = _random.Range(rules.MinBonus, rules.MaxBonus);
            var stat = rules.Stats[_random.Range(0, rules.Stats.Count - 1)];
            switch (stat)
            {
                case "tu": soldier.Tu += points; break;
                case "energy": soldier.Energy += points; break;
                case "health": soldier.Health += points; break;
                case "reactions": soldier.Reactions += points; break;
                case "firing": soldier.Firing += points; break;
                case "strength": soldier.Strength += points; break;
                case "throwing": soldier.Throwing += points; break;
                default: throw new InvalidOperationException($"No stat called {stat}.");
            }

            honours.Add(new Honour(soldier.Name, soldier.Rank, stat, points));
        }

        if (unit.Wounded && !soldier.PurpleHeart)
        {
            soldier.PurpleHeart = true;
            honours.Add(new Honour(soldier.Name, soldier.Rank));
        }
    }
}
