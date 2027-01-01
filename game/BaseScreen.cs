using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Nightwatch.Core;

namespace Nightwatch.Game;

/// <summary>The base between missions. It shows what the campaign decides and saves after every change.</summary>
public partial class BaseScreen : Control
{
    private static readonly string[] Tabs = ["base", "soldiers", "personnel", "stores", "research", "workshop", "hangar", "countries"];
    private static string _tab = "base";
    /// <summary>The craft being loaded, or 0.</summary>
    private static int _loading;
    private int _selling;

    /// <summary>Opens the base on this craft's loading sheet.</summary>
    public static void Load(int craft) => (_tab, _loading) = ("hangar", craft);

    private Campaign _campaign = null!;
    private Localizer _text = null!;
    private Label _header = null!;
    private Label _news = null!;
    private VBoxContainer _content = null!;
    private readonly Dictionary<string, Button> _tabButtons = new();
    private string? _building;
    private FacilityState? _chosen;

    private CampaignState State => _campaign.State;

    public override void _Ready()
    {
        _campaign = Settings.Campaign!;
        _text = GameFiles.LoadText();
        _text.Use(Settings.Language);
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        Style.Apply();
        Style.Backdrop(this);

        var margin = new MarginContainer();
        margin.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        foreach (var side in new[] { "left", "right", "top", "bottom" }) margin.AddThemeConstantOverride($"margin_{side}", 10);
        AddChild(margin);
        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 6);
        margin.AddChild(column);

        _header = new Label();
        _header.AddThemeFontSizeOverride("font_size", 20);
        _header.AddThemeFontOverride("font", Style.Heading);
        _header.AddThemeColorOverride("font_color", Style.Brass);
        column.AddChild(_header);

        var tabs = new HBoxContainer();
        column.AddChild(tabs);
        foreach (var tab in Tabs)
        {
            var button = new Button { ToggleMode = true, CustomMinimumSize = new Vector2(150, 40) };
            button.Pressed += () => Open(tab);
            tabs.AddChild(button);
            _tabButtons[tab] = button;
            Hint.Show(this, _text, "base", new Vector2(16, 600));
    }

        var scroll = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        var sheet = new PanelContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        sheet.AddChild(scroll);
        column.AddChild(sheet);
        _content = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        scroll.AddChild(_content);

        var bottom = new HBoxContainer();
        column.AddChild(bottom);
        _news = new Label { SizeFlagsHorizontal = SizeFlags.ExpandFill, AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(400, 60) };
        bottom.AddChild(_news);
        Press(bottom, _text.Text("base.world"), () => GetTree().ChangeSceneToFile("res://GlobeScene.tscn"), 200);
        Press(bottom, _text.Text("result.menu"), () => GetTree().ChangeSceneToFile("res://TitleScreen.tscn"), 160);

        Redraw();
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is InputEventKey { Pressed: true, Keycode: Key.Escape }) GetTree().ChangeSceneToFile("res://GlobeScene.tscn");
    }

    private string Item(string id) => _text.Text($"item.{id}");

    /// <summary>Something the workshop makes: goods are items, but craft have their own names and pictures.</summary>
    private string Made(Product product) => _text.Text(product.Craft ? $"craft.{product.Id}" : $"item.{product.Id}");

    private static string Money(int amount) => Texts.Money(amount);

    private void Open(string tab)
    {
        _tab = tab;
        _loading = 0;
        _selling = 0;
        _building = null;
        _chosen = null;
        Redraw();
    }

    private void Redraw()
    {
        Saves.Write();
        _header.Text = _text.Text("base.header", _campaign.Date.ToString("yyyy-MM-dd"), Money(State.Money), Money(_campaign.Grant),
            Money(_campaign.Upkeep + _campaign.Wages + _campaign.CraftRent), State.Score);
        foreach (var (tab, button) in _tabButtons)
        {
            button.Text = _text.Text($"base.{tab}");
            button.SetPressedNoSignal(tab == _tab);
        }

        foreach (var child in _content.GetChildren())
        {
            _content.RemoveChild(child);
            child.QueueFree();
        }

        if (State.Lost is { } reason) Line(_text.Text(reason));

        switch (_tab)
        {
            case "base": DrawBase(); break;
            case "soldiers": DrawSoldiers(); break;
            case "personnel": DrawPersonnel(); break;
            case "stores": DrawStores(); break;
            case "research": DrawResearch(); break;
            case "workshop": DrawWorkshop(); break;
            case "hangar": DrawHangar(); break;
            default: DrawCountries(); break;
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
                }, 138, facility is not null || open);
                button.CustomMinimumSize = new Vector2(138, 72);
                button.ClipText = true;
                button.AddThemeFontSizeOverride("font_size", 12);
                if (facility is not null)
                {
                    Style.Icon(button, $"facility_{facility.Id}", 56, above: true);
                    button.TooltipText = button.Text;
                }
                if (facility is { DaysLeft: > 0 }) button.Modulate = new Color(1, 1, 1, 0.6f);
            }

        var side = new VBoxContainer();
        row.AddChild(side);
        side.AddChild(new Label { Text = _text.Text("base.build") });
        foreach (var type in _campaign.Rules.Facilities.Where(f => !f.Unique && _campaign.Unlocked(f)))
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
        Line(_text.Text("base.squad", _campaign.Squad.Count, _campaign.SoldierPlaces));
        DrawVehicles();
        foreach (var s in State.Soldiers)
        {
            var row = Row();
            row.AddChild(Style.Image($"face_{Style.Soldier(s.Number, _campaign.Rules.Armour[s.Armour])}", 48, 48));
            Cell(row, s.Name.Length > 0 ? s.Name : _text.Text("battle.unit", s.Number), 135);
            Cell(row, _text.Text("equip.stats", s.Tu, s.Health, s.Strength, s.Reactions, s.Firing, s.Throwing, s.Bravery) + (s.PsiSkill > 0 ? "\n" + _text.Text("base.psi", s.PsiStrength, s.PsiSkill) : ""), 610);
            if (s.WoundedDays > 0) Cell(row, _text.Text("base.wounded", s.WoundedDays), 170);
            else
                Do(row, _text.Text(s.Reserve ? "base.stays" : "base.goes"), () => { s.Reserve = !s.Reserve; return true; }, 170);
            // One press changes into the next kind of armour there is, and round to none again.
            var kinds = _campaign.Rules.Armour.Keys.ToList();
            var next = Enumerable.Range(1, kinds.Count - 1).Select(i => kinds[(kinds.IndexOf(s.Armour) + i) % kinds.Count])
                .FirstOrDefault(a => _campaign.CanWear(s, a));
            var spare = kinds.Where(a => a != "none").Sum(_campaign.Stock);
            Do(row, s.Armour != "none" ? Item(s.Armour) : _text.Text("base.noArmour", spare),
                () => next is not null && _campaign.SetArmour(s, next), 200, next is not null);
        }
    }

    private void DrawVehicles(CraftState? craft = null)
    {
        foreach (var vehicle in _campaign.Rules.Vehicles.Types.Where(v => _campaign.Stock(v.Id) > 0))
        {
            var row = Row();
            row.AddChild(Style.Image($"item_{vehicle.Id}", 72, 48));
            Cell(row, Item(vehicle.Id), 260);
            var going = _campaign.VehiclesMarked(vehicle.Id, craft);
            Cell(row, _text.Text("base.vehicles", going, _campaign.Stock(vehicle.Id), _campaign.Rules.Vehicles.Places), 420);
            Do(row, "-1", () => _campaign.TakeVehicle(vehicle.Id, -1, craft), 60, going > 0);
            Do(row, "+1", () => _campaign.TakeVehicle(vehicle.Id, 1, craft), 60,
                going < _campaign.VehiclesFree(vehicle.Id, craft) && _campaign.VehiclesOn(craft).Count < _campaign.Rules.Vehicles.Max);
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
            row.AddChild(Style.Image($"item_{good.Id}", 72, 36));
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
            _content.AddChild(new Label
            {
                Text = _text.Text("base.done", string.Join(", ", State.Researched.Select(id => _text.Text($"research.{id}")))),
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
            });
    }

    private void DrawWorkshop()
    {
        Line(_text.Text("base.engineers", _campaign.IdleEngineers, _campaign.WorkshopUsed, _campaign.WorkshopSpace));
        if (!_campaign.OpenProducts.Any()) Line(_text.Text("base.nothingToMake"));
        foreach (var product in _campaign.OpenProducts)
        {
            var job = State.Jobs.FirstOrDefault(j => j.Id == product.Id);
            var materials = string.Concat((product.Materials ?? new()).Select(m => $" + {Item(m.Key)} x{m.Value} ({_campaign.Stock(m.Key)})"));
            Line(Made(product) + ": " + _text.Text("base.cost", Money(product.Cost), product.Hours, product.Space) + materials);
            var row = Row();
            row.AddChild(Style.Image(product.Craft ? $"craft_{product.Id}" : $"item_{product.Id}", 72, 36));
            Cell(row, _text.Text("base.ordered", job?.Remaining ?? 0), 160);
            Do(row, "-1", () => _campaign.Produce(product.Id, -1), 60, job is not null);
            Do(row, "+1", () => _campaign.Produce(product.Id, 1), 60, (job is not null || _campaign.WorkshopUsed + product.Space <= _campaign.WorkshopSpace)
                && (!product.Craft || State.Craft.Count + _campaign.CraftOnOrder < _campaign.HangarSpace));
            Cell(row, _text.Text("base.working", job?.Engineers ?? 0, (job?.Hours ?? 0) * 100 / product.Hours), 320);
            foreach (var step in new[] { -5, -1, 1, 5 })
                Do(row, step.ToString("+0;-0"), () => _campaign.Staff(product.Id, step), 60,
                    job is not null && (step < 0 ? job.Engineers >= -step
                        : step <= _campaign.IdleEngineers && _campaign.WorkshopUsed + step <= _campaign.WorkshopSpace));
        }
    }

    private void DrawHangar()
    {
        if (State.Craft.FirstOrDefault(c => c.Number == _loading) is { } loading)
        {
            DrawLoading(loading);
            return;
        }

        Line(_text.Text("base.hangars", State.Craft.Count, _campaign.HangarSpace));
        if (_campaign.Stock(Campaign.Fuel) > 0 || State.Craft.Any(c => _campaign.FuelFor(c.Type) > 0))
            Line(_text.Text("base.fuel", _campaign.Stock(Campaign.Fuel)));
        foreach (var craft in State.Craft)
        {
            var row = Row();
            row.AddChild(Style.Image($"craft_{craft.Type}", 120, 75));
            Cell(row, _text.Text($"craft.{craft.Type}") + " " + craft.Number, 170);
            Cell(row, _text.Text($"craftStatus.{craft.Status.ToString().ToLowerInvariant()}"), 140);
            Cell(row, _text.Text("base.damage", craft.Damage * 100 / _campaign.World.Craft(craft.Type).Hull), 130);
            DrawPods(row, craft);
            var number = craft.Number;
            var orders = new VBoxContainer();
            row.AddChild(orders);
            if (_campaign.World.Craft(craft.Type).Seats > 0)
                Press(orders, _text.Text("craft.equip"), () =>
                {
                    _loading = number;
                    Redraw();
                }, 210);
            // Selling cannot be undone, so it takes a second press.
            var sold = craft;
            Press(orders, _text.Text(_selling == number ? "craft.sellSure" : "craft.sell"), () =>
            {
                if (_selling == number) _campaign.SellCraft(sold);
                _selling = _selling == number ? 0 : number;
                Redraw();
            }, 210, _campaign.CanSellCraft(craft));
        }

        if (State.Craft.Count > 0) Line(_text.Text("craft.sellNote"));

        foreach (var type in _campaign.World.Crafts.Where(c => c.Price > 0))
            Do(Row(), _text.Text("base.buyCraft", _text.Text($"craft.{type.Id}"), Money(type.Price), Money(type.Monthly)),
                () => _campaign.BuyCraft(type.Id), 520, _campaign.CanBuyCraft(type.Id));
    }

    private void DrawPods(HBoxContainer row, CraftState craft)
    {
        for (int i = 0; i < craft.Pods.Count; i++)
        {
            var pod = i;
            Do(row, _text.Text($"weapon.{craft.Pods[i]}"), () => _campaign.NextWeapon(craft, pod), 160, craft.Status == CraftStatus.Home);
        }
    }

    private void Heading(string text) => _content.AddChild(Style.Title(text, 16));

    /// <summary>Crew, tanks, equipment and weapons of a craft that carries a squad.</summary>
    private void DrawLoading(CraftState craft)
    {
        var top = Row();
        top.AddChild(Style.Image($"craft_{craft.Type}", 120, 75));
        Cell(top, _text.Text($"craft.{craft.Type}") + " " + craft.Number, 220);
        DrawPods(top, craft);
        Press(top, _text.Text("craft.back"), () =>
        {
            _loading = 0;
            Redraw();
        }, 260);
        if (!_campaign.IsFirstTransport(craft)) Line(_text.Text("craft.ownLoad"));

        var going = _campaign.SquadOn(craft).ToHashSet();
        var places = _campaign.PlacesOn(craft);
        Heading(_text.Text("craft.crew", going.Count, places));
        var crew = new GridContainer { Columns = 4 };
        _content.AddChild(crew);
        foreach (var soldier in State.Soldiers)
        {
            var aboard = going.Contains(soldier.Number);
            var name = soldier.Name.Length > 0 ? soldier.Name : _text.Text("battle.unit", soldier.Number);
            var elsewhere = _campaign.Transports.FirstOrDefault(c => c != craft && _campaign.SquadOn(c).Contains(soldier.Number));
            var note = soldier.WoundedDays > 0 ? _text.Text("base.wounded", soldier.WoundedDays)
                : aboard ? _text.Text("craft.aboard")
                : elsewhere is not null ? _text.Text("craft.onOther", _text.Text($"craft.{elsewhere.Type}") + " " + elsewhere.Number)
                : _text.Text("craft.atBase");
            var button = Press(crew, $"{name}\n{note}", () =>
            {
                _campaign.SetAboard(soldier, !aboard, craft);
                Redraw();
            }, 300, soldier.WoundedDays == 0 && (aboard || going.Count < places));
            button.CustomMinimumSize = new Vector2(300, 56);
            button.ToggleMode = true;
            button.SetPressedNoSignal(aboard);
            Style.Icon(button, $"face_{Style.Soldier(soldier.Number, _campaign.Rules.Armour[soldier.Armour])}", 44);
        }

        Heading(_text.Text("craft.tanks"));
        if (_campaign.Rules.Vehicles.Types.Any(v => _campaign.Stock(v.Id) > 0)) DrawVehicles(craft);
        else Line(_text.Text("craft.noTanks"));

        var items = GameFiles.LoadArmory().Items.Items.Select(i => i.Id).Where(id => _campaign.Stock(id) > 0).ToList();
        Heading(_text.Text("craft.cargo"));
        var all = Row();
        Do(all, _text.Text("craft.all"), () =>
        {
            foreach (var id in items) _campaign.ChangeCargo(id, _campaign.Stock(id), craft);
            return true;
        }, 240);
        Do(all, _text.Text("craft.none"), () =>
        {
            foreach (var id in items) _campaign.ChangeCargo(id, -_campaign.Stock(id), craft);
            return true;
        }, 240);
        foreach (var id in items)
        {
            var (stock, loaded, room) = (_campaign.Stock(id), _campaign.CargoCount(id, craft), _campaign.CargoRoom(id, craft));
            var others = _campaign.Transports.Where(c => c != craft).Sum(c => _campaign.CargoCount(id, c));
            var row = Row();
            row.AddChild(Style.Image($"item_{id}", 72, 36));
            Cell(row, Item(id), 220);
            Cell(row, _text.Text("craft.loaded", loaded, others, stock - loaded - others), 420);
            Do(row, "-5", () => { _campaign.ChangeCargo(id, -5, craft); return true; }, 60, loaded > 0);
            Do(row, "-1", () => { _campaign.ChangeCargo(id, -1, craft); return true; }, 60, loaded > 0);
            Do(row, "+1", () => { _campaign.ChangeCargo(id, 1, craft); return true; }, 60, loaded < room);
            Do(row, "+5", () => { _campaign.ChangeCargo(id, 5, craft); return true; }, 60, loaded < room);
        }
    }

    private void DrawCountries()
    {
        Line(_text.Text("base.fundingHint"));
        foreach (var country in State.Countries.OrderByDescending(c => c.Funding))
        {
            var row = Row();
            Cell(row, _text.Text($"country.{country.Id}"), 260);
            Cell(row, country.Pact ? _text.Text("base.pact") : Money(country.Funding), 180);
            Cell(row, _text.Text("base.countryScore", country.Score), 220);
        }
    }
}
