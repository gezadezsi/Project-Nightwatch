using System.Globalization;
using Nightwatch.Core;

namespace Nightwatch.Game;

/// <summary>Turns notices from the campaign into sentences.</summary>
public static class Texts
{
    public static string Money(int amount) => (amount < 0 ? "-$" : "$") + System.Math.Abs(amount).ToString("#,0", CultureInfo.InvariantCulture);

    public static string Describe(this Localizer text, Notice n)
    {
        var name = n.Key switch
        {
            "news.built" => text.Text($"facility.{n.Id}"),
            "news.arrived" when n.Id is "soldier" or "scientist" or "engineer" => text.Text($"post.{n.Id}"),
            "news.made" or "news.stalled" when n.Id is "shrike" or "petrel" or "albatross" => text.Text($"craft.{n.Id}"),
            "news.arrived" or "news.made" or "news.stalled" => text.Text($"item.{n.Id}"),
            "news.researched" => text.Text($"research.{n.Id}"),
            "news.report" or "news.expired" => text.Text($"mission.{n.Id}"),
            "news.fundingUp" or "news.fundingDown" or "news.pact" => text.Text($"country.{n.Id}"),
            "news.destroyed" or "news.downed" or "news.sank" => text.Text($"ufo.{n.Id}"),
            "news.craftLost" or "news.recalled" => text.Text($"craft.{n.Id}"),
            "fight.hit" => text.Text($"weapon.{n.Id}"),
            _ => "",
        };
        return text.Text(n.Key, name, n.Key == "news.month" ? Money(n.Number) : n.Number);
    }
}
