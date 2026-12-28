using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Nightwatch.Core;

namespace Nightwatch.Game;

/// <summary>The base between missions. It shows what the campaign decides and saves after every change.</summary>
public partial class BaseScreen : Control
{
    private static readonly string[] Tabs = ["base", "soldiers", "personnel", "stores", "research", "workshop", "reports"];
    private static string _tab = "base";

    private Campaign _campaign = null!;
    private Localizer _text = null!;
    private Label _header = null!;
    private Label _news = null!;
    private VBoxContainer _content = null!;
    private readonly Dictionary<string, Button> _tabButtons = new();
    private Button _next = null!;
    private Button _wait = null!;
    private string? _building;
    private FacilityState? _chosen;

    private CampaignState State => _campaign.State;

    public override void _Ready()
    {
        _campaign = Settings.Campaign!;
        _text = GameFiles.LoadText();
        _text.Use(Settings.Language);
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        var background = new ColorRect { Color = new Color("101a33") };
        background.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(background);

        var margin = new MarginContainer();
        margin.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        foreach (var side in new[] { "left", "right", "top", "bottom" }) margin.AddThemeConstantOverride($"margin_{side}", 16);
        AddChild(margin);
        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 10);
        margin.AddChild(column);

        _header = new Label();
        _header.AddThemeFontSizeOverride("font_size", 24);
        column.AddChild(_header);

        var tabs = new HBoxContainer();
        column.AddChild(tabs);
        foreach (var tab in Tabs)
        {
            var button = new Button { ToggleMode = true, CustomMinimumSize = new Vector2(150, 40) };
            button.Pressed += () => Open(tab);
            tabs.AddChild(button);
            _tabButtons[tab] = button;
        }

        var scroll = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        column.AddChild(scroll);
        _content = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        scroll.AddChild(_content);

        var bottom = new HBoxContainer();
        column.AddChild(bottom);
        _news = new Label { SizeFlagsHorizontal = SizeFlags.ExpandFill, AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(400, 72) };
        bottom.AddChild(_news);
        _next = Press(bottom, _text.Text("base.nextDay"), () => Advance(untilNews: false), 160);
        _wait = Press(bottom, _text.Text("base.wait"), () => Advance(untilNews: true), 200);
        Press(bottom, _text.Text("result.menu"), () => GetTree().ChangeSceneToFile("res://TitleScreen.tscn"), 160);

        if (Settings.Outcome is { } outcome)
        {
            Settings.Outcome = null;
            var loot = string.Join(", ", outcome.Loot.Select(l => $"{Item(l.Key)} x{l.Value}"));
            _news.Text = _text.Text(outcome.Won ? "base.won" : "base.lost", outcome.Score, outcome.Returned, outcome.Lost)
                + (loot.Length > 0 ? "\n" + _text.Text("base.loot", loot) : "");
        }

        Redraw();
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is InputEventKey { Pressed: true, Keycode: Key.Escape }) GetTree().ChangeSceneToFile("res://TitleScreen.tscn");
    }

    private string Item(string id) => _text.Text($"item.{id}");

    private static string Money(int amount) => (amount < 0 ? "-$" : "$") + Math.Abs(amount).ToString("#,0", System.Globalization.CultureInfo.InvariantCulture);

    private void Open(string tab)
    {
        _tab = tab;
        _building = null;
        _chosen = null;
        Redraw();
    }

    private void Advance(bool untilNews)
    {
        var news = new List<Notice>();
        for (int day = 0; day < (untilNews ? 60 : 1); day++)
        {
            news.AddRange(_campaign.NextDay());
            // A stalled workshop repeats every day and is no reason to stop waiting.
            if (news.Any(n => n.Key != "news.stalled") || State.Lost is not null) break;
        }

        _news.Text = string.Join("   ", news.Select(Describe));
        if (news.Any(n => n.Key == "news.report")) _tab = "reports";
        Redraw();
    }

    private string Describe(Notice n)
    {
        var name = n.Key switch
        {
            "news.built" => _text.Text($"facility.{n.Id}"),
            "news.arrived" when n.Id is "soldier" or "scientist" or "engineer" => _text.Text($"post.{n.Id}"),
            "news.arrived" or "news.made" or "news.stalled" => Item(n.Id),
            "news.researched" => _text.Text($"research.{n.Id}"),
            "news.report" or "news.expired" => _text.Text($"mission.{n.Id}"),
            _ => "",
        };
        return _text.Text(n.Key, name, n.Key == "news.month" ? Money(n.Number) : n.Number);
    }

    private void Redraw()
    {
        Saves.Write();
        _header.Text = _text.Text("base.header", _campaign.Date.ToString("yyyy-MM-dd"), Money(State.Money), Money(State.Grant),
            Money(_campaign.Upkeep + _campaign.Wages), State.Score);
        foreach (var (tab, button) in _tabButtons)
        {
            button.Text = tab == "reports" ? _text.Text("base.reportsTab", State.Offers.Count) : _text.Text($"base.{tab}");
            button.SetPressedNoSignal(tab == _tab);
        }

        foreach (var child in _content.GetChildren())
        {
            _content.RemoveChild(child);
            child.QueueFree();
        }

        _next.Disabled = _wait.Disabled = State.Lost is not null;
        if (State.Lost is { } reason) Line(_text.Text(reason));

        switch (_tab)
        {
            case "base": DrawBase(); break;
            case "soldiers": DrawSoldiers(); break;
            case "personnel": DrawPersonnel(); break;
            case "stores": DrawStores(); break;
            case "research": DrawResearch(); break;
            case "workshop": DrawWorkshop(); break;
            default: DrawReports(); break;
        }
    }

    // ---- Building blocks ----

    private void Line(string text) => _content.AddChild(new Label { Text = text });

    private HBoxContainer Row()
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 8);
        _content.AddChild(row);
        return row;
    }

    private static void Cell(Container row, string text, int width) =>
        row.AddChild(new Label { Text = text, CustomMinimumSize = new Vector2(width, 32), VerticalAlignment = VerticalAlignment.Center });

    private static Button Press(Container parent, string text, Action action, int width, bool enabled = true)
    {
        var button = new Button { Text = text, CustomMinimumSize = new Vector2(width, 36), Disabled = !enabled };
        button.Pressed += () => action();
        parent.AddChild(button);
        return button;
    }

    /// <summary>A button that changes the campaign and redraws.</summary>
    private void Do(Container parent, string text, Func<bool> action, int width, bool enabled = true) =>
        Press(parent, text, () =>
        {
            action();
            Redraw();
        }, width, enabled);

    // ---- Tabs ----

    private void DrawBase()
    {
        Line(_text.Text("base.space", _campaign.People, _campaign.QuartersSpace, _campaign.ScientistsAtWork, _campaign.LabSpace,
            _campaign.WorkshopUsed, _campaign.WorkshopSpace, _campaign.StoreUsed.ToString("0.#"), _campaign.StoreSpace));
        var row = Row();
        row.AddThemeConstantOverride("separation", 32);

        var grid = new GridContainer { Columns = _campaign.Rules.BaseSize };
        row.AddChild(grid);
        for (int y = 0; y < _campaign.Rules.BaseSize; y++)
            for (int x = 0; x < _campaign.Rules.BaseSize; x++)
            {
                var (cx, cy) = (x, y);
                var facility = _campaign.FacilityAt(x, y);
                var open = _building is not null && _campaign.CanBuild(_building, x, y);
                var label = facility is null ? (open ? "+" : "")
                    : _text.Text($"facility.{facility.Id}") + (facility.DaysLeft > 0 ? "\n" + _text.Text("base.days", facility.DaysLeft) : "");
                var button = Press(grid, label, () =>
                {
                    if (facility is not null) _chosen = facility;
                    else if (_building is not null && _campaign.Build(_building, cx, cy)) _building = null;
                    Redraw();
                }, 130, facility is not null || open);
                button.CustomMinimumSize = new Vector2(130, 70);
                button.AutowrapMode = TextServer.AutowrapMode.WordSmart;
                if (facility is { DaysLeft: > 0 }) button.Modulate = new Color(1, 1, 1, 0.6f);
            }

        var side = new VBoxContainer();
        row.AddChild(side);
        side.AddChild(new Label { Text = _text.Text("base.build") });
        foreach (var type in _campaign.Rules.Facilities.Where(f => !f.Unique))
        {
            var button = Press(side, _text.Text("base.facility", _text.Text($"facility.{type.Id}"), Money(type.Cost), type.Days), () =>
            {
                _building = _building == type.Id ? null : type.Id;
                Redraw();
            }, 340, State.Money >= type.Cost && State.Lost is null);
            button.ToggleMode = true;
            button.SetPressedNoSignal(_building == type.Id);
        }

        if (_chosen is { } chosen && State.Facilities.Contains(chosen))
            Do(side, _text.Text("base.dismantle", _text.Text($"facility.{chosen.Id}")), () => _campaign.Dismantle(chosen), 340,
                _campaign.CanDismantle(chosen));
    }

    private void DrawSoldiers()
    {
        Line(_text.Text("base.squad", _campaign.Squad.Count, _campaign.Rules.Personnel.MaxSquad));
        foreach (var s in State.Soldiers)
        {
            var row = Row();
            Cell(row, _text.Text("battle.unit", s.Number), 130);
            Cell(row, _text.Text("equip.stats", s.Tu, s.Health, s.Strength, s.Reactions, s.Firing, s.Throwing, s.Bravery), 700);
            if (s.WoundedDays > 0) Cell(row, _text.Text("base.wounded", s.WoundedDays), 170);
            else
                Do(row, _text.Text(s.Reserve ? "base.stays" : "base.goes"), () => { s.Reserve = !s.Reserve; return true; }, 170);
            var armoured = s.Armour != "none";
            Do(row, armoured ? Item(s.Armour) : _text.Text("base.noArmour", _campaign.Stock("personal_armour")),
                () => _campaign.SetArmour(s, armoured ? "none" : "personal_armour"), 210, _campaign.CanWear(s, armoured ? "none" : "personal_armour"));
        }
    }

    private void DrawPersonnel()
    {
        foreach (var (post, count) in new[] { ("soldier", State.Soldiers.Count), ("scientist", State.Scientists), ("engineer", State.Engineers) })
        {
            var row = Row();
            var coming = State.Arrivals.Where(a => a.Id == post).Sum(a => a.Count);
            Cell(row, _text.Text("base.people", _text.Text($"post.{post}"), count, coming), 360);
            var terms = _campaign.PostOf(post);
            Do(row, _text.Text("base.hire", Money(terms.Hire), Money(terms.Wage)), () => _campaign.Hire(post), 340, _campaign.CanHire(post));
            if (post != "soldier")
                Do(row, _text.Text("base.sack"), () => _campaign.Sack(post), 160,
                    (post == "scientist" ? _campaign.IdleScientists : _campaign.IdleEngineers) > 0);
        }

        Line(_text.Text("base.quarters", _campaign.People, _campaign.QuartersSpace));
    }

    private void DrawStores()
    {
        Line(_text.Text("base.storeSpace", _campaign.StoreUsed.ToString("0.#"), _campaign.StoreSpace));
        foreach (var good in _campaign.Rules.Goods)
        {
            var stock = _campaign.Stock(good.Id);
            var coming = State.Arrivals.Where(a => a.Id == good.Id).Sum(a => a.Count);
            if (good.Buy == 0 && stock == 0) continue;
            var row = Row();
            Cell(row, Item(good.Id), 260);
            Cell(row, _text.Text("base.stock", stock, coming), 220);
            if (good.Buy > 0) Do(row, _text.Text("base.buy", Money(good.Buy)), () => _campaign.Buy(good.Id), 200, _campaign.CanBuy(good.Id));
            else Cell(row, "", 200);
            Do(row, _text.Text("base.sell", Money(good.Sell)), () => _campaign.Sell(good.Id), 200, stock > 0);
        }
    }

    private void DrawResearch()
    {
        Line(_text.Text("base.scientists", _campaign.IdleScientists, _campaign.ScientistsAtWork, _campaign.LabSpace));
        foreach (var topic in _campaign.OpenTopics.ToList())
        {
            var project = State.Projects.FirstOrDefault(p => p.Id == topic.Id);
            var row = Row();
            Cell(row, _text.Text($"research.{topic.Id}"), 300);
            Cell(row, _text.Text("base.assigned", project?.Scientists ?? 0, project is null ? 0 : project.Progress * 100 / project.Cost), 320);
            foreach (var step in new[] { -5, -1, 1, 5 })
                Do(row, step.ToString("+0;-0"), () => _campaign.Assign(topic.Id, step), 60,
                    step < 0 ? (project?.Scientists ?? 0) >= -step
                        : step <= _campaign.IdleScientists && _campaign.ScientistsAtWork + step <= _campaign.LabSpace);
        }

        if (!_campaign.OpenTopics.Any()) Line(_text.Text("base.nothingToResearch"));
        if (State.Researched.Count > 0)
            Line(_text.Text("base.done", string.Join(", ", State.Researched.Select(id => _text.Text($"research.{id}")))));
    }

    private void DrawWorkshop()
    {
        Line(_text.Text("base.engineers", _campaign.IdleEngineers, _campaign.WorkshopUsed, _campaign.WorkshopSpace));
        if (!_campaign.OpenProducts.Any()) Line(_text.Text("base.nothingToMake"));
        foreach (var product in _campaign.OpenProducts)
        {
            var job = State.Jobs.FirstOrDefault(j => j.Id == product.Id);
            var materials = string.Concat((product.Materials ?? new()).Select(m => $" + {Item(m.Key)} x{m.Value} ({_campaign.Stock(m.Key)})"));
            Line(Item(product.Id) + ": " + _text.Text("base.cost", Money(product.Cost), product.Hours, product.Space) + materials);
            var row = Row();
            Cell(row, _text.Text("base.ordered", job?.Remaining ?? 0), 160);
            Do(row, "-1", () => _campaign.Produce(product.Id, -1), 60, job is not null);
            Do(row, "+1", () => _campaign.Produce(product.Id, 1), 60, job is not null || _campaign.WorkshopUsed + product.Space <= _campaign.WorkshopSpace);
            Cell(row, _text.Text("base.working", job?.Engineers ?? 0, (job?.Hours ?? 0) * 100 / product.Hours), 320);
            foreach (var step in new[] { -5, -1, 1, 5 })
                Do(row, step.ToString("+0;-0"), () => _campaign.Staff(product.Id, step), 60,
                    job is not null && (step < 0 ? job.Engineers >= -step
                        : step <= _campaign.IdleEngineers && _campaign.WorkshopUsed + step <= _campaign.WorkshopSpace));
        }
    }

    private void DrawReports()
    {
        if (State.Offers.Count == 0) Line(_text.Text("base.noReports"));
        var squad = _campaign.Squad.Count;
        foreach (var offer in State.Offers.ToList())
        {
            var row = Row();
            Cell(row, _text.Text($"mission.{offer.Mission}"), 260);
            Cell(row, _text.Text(offer.Night ? "time.night" : "time.day"), 120);
            Cell(row, _text.Text("base.left", offer.DaysLeft), 200);
            Press(row, _text.Text("base.send", squad), () =>
            {
                Settings.Battle = GameFiles.Deploy(_campaign, offer);
                if (Settings.Battle is not null) GetTree().ChangeSceneToFile("res://EquipScreen.tscn");
            }, 240, squad > 0 && State.Lost is null);
        }
    }
}
