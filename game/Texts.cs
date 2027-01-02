using System.Globalization;
using System.Linq;
using Godot;
using Nightwatch.Core;

namespace Nightwatch.Game;

/// <summary>Turns notices from the campaign into sentences.</summary>
public static class Texts
{
    public static string Money(int amount) => (amount < 0 ? "-$" : "$") + System.Math.Abs(amount).ToString("#,0", CultureInfo.InvariantCulture);

    /// <summary>The article on a finished topic: its name, what it is good for, and what it has opened.</summary>
    public static VBoxContainer Article(this Localizer text, Campaign campaign, string topic, float width)
    {
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 10);
        box.AddChild(Style.Title(text.Text($"research.{topic}"), 24));
        Label Line(string line, Color colour)
        {
            var label = new Label { Text = line, AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(width, 0) };
            label.AddThemeColorOverride("font_color", colour);
            box.AddChild(label);
            return label;
        }

        Line(text.Text($"about.{topic}"), Style.Text);
        var (products, facilities, topics) = campaign.Unlocks(topic);
        if (products.Count > 0)
            Line(text.Text("research.canMake", string.Join(", ", products.Select(p => text.Text(p.Craft ? $"craft.{p.Id}" : $"item.{p.Id}")))), Style.Brass);
        if (facilities.Count > 0)
            Line(text.Text("research.canBuild", string.Join(", ", facilities.Select(f => text.Text($"facility.{f}")))), Style.Brass);
        if (topics.Count > 0)
            Line(text.Text("research.canStudy", string.Join(", ", topics.Select(t => text.Text($"research.{t}")))), Style.Brass);
        return box;
    }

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
            "history.won" or "history.lost" => text.Text($"mission.{n.Id}"),
            "history.heart" or "history.rank1" or "history.rank2" or "history.rank3" or "history.rank4" => n.Id,
            "history.bought" or "history.sold" => text.Text($"craft.{n.Id}"),
            "fight.hit" => text.Text($"weapon.{n.Id}"),
            _ => "",
        };
        return text.Text(n.Key, name, n.Key == "news.month" ? Money(n.Number) : n.Number);
    }
}
