using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Nightwatch.Core;

namespace Nightwatch.Game;

/// <summary>The world map: a turning globe, the clock, and what flies over it.</summary>
public partial class GlobeScene : Node3D
{
    private const float Radius = 5;
    private static readonly int[] Speeds = [0, 5, 30, 180, 720];
    private readonly ShaderMaterial _surface = new() { Shader = GD.Load<Shader>("res://globe.gdshader") };
    private readonly ShaderMaterial _glow = new() { Shader = GD.Load<Shader>("res://globe_glow.gdshader") };

    private Campaign _campaign = null!;
    private Localizer _text = null!;
    private Camera3D _camera = null!;
    private float _yaw, _pitch, _distance = 13;
    private CanvasLayer _layer = null!;
    private Control _overlay = null!;
    private Label _clock = null!;
    private Label _news = null!;
    private VBoxContainer _list = null!;
    private Button _final = null!;
    private readonly List<Button> _speedButtons = new();
    private int _speed;
    private double _owed, _fightClock;
    private readonly List<string> _log = new();
    private readonly Queue<string> _articles = new();
    private IReadOnlyList<Honour> _honours = [];
    private Control? _popup;
    private Label? _fightLabel, _fightNews;
    private readonly List<Button> _modeButtons = new();
    private Button? _holdButton;
    private bool _fightHeld;
    private readonly List<string> _fightLog = new();
    private bool _dragged;
    private string _listShows = "";

    private CampaignState State => _campaign.State;

    public override void _Ready()
    {
        _campaign = Settings.Campaign!;
        _text = GameFiles.LoadText();
        _text.Use(Settings.Language);
        Style.Apply();

        AddChild(new WorldEnvironment
        {
            Environment = new Godot.Environment { BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = new Color("05080c") },
        });
        AddChild(Stars());
        AddChild(Air());
        AddChild(new MeshInstance3D { Mesh = Globe() });
        _camera = new Camera3D { Fov = 50 };
        AddChild(_camera);
        _yaw = (float)Mathf.DegToRad(State.BaseLon);
        _pitch = (float)Mathf.DegToRad(State.BaseLat) * 0.8f;
        Aim();

        _layer = new CanvasLayer();
        AddChild(_layer);
        _overlay = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
        _layer.AddChild(_overlay);
        _overlay.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _overlay.Draw += DrawMarkers;

        var frame = new PanelContainer { Position = new Vector2(802, 8), CustomMinimumSize = new Vector2(470, 704) };
        _layer.AddChild(frame);
        var panel = new VBoxContainer();
        frame.AddChild(panel);
        _clock = Style.Title("", 14);
        _clock.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _clock.CustomMinimumSize = new Vector2(434, 0);
        panel.AddChild(_clock);
        var speeds = new HBoxContainer();
        panel.AddChild(speeds);
        var names = new[] { "globe.pause", "globe.speed1", "globe.speed2", "globe.speed3", "globe.speed4" };
        for (int i = 0; i < names.Length; i++)
        {
            var index = i;
            var button = Press(speeds, _text.Text(names[i]), () => SetSpeed(index), 82);
            button.ToggleMode = true;
            _speedButtons.Add(button);
        }

        var buttons = new HBoxContainer();
        panel.AddChild(buttons);
        Press(buttons, _text.Text("base.base"), () => Leave("res://BaseScreen.tscn"), 140);
        Press(buttons, _text.Text("history.title"), () =>
        {
            Saves.Write();
            HistoryScreen.Open(GetTree(), "res://GlobeScene.tscn");
        }, 140);
        Press(buttons, _text.Text("result.menu"), () => Leave("res://TitleScreen.tscn"), 140);
        _final = Press(panel, _text.Text("globe.final"), () =>
        {
            if (_campaign.AssaultCore()) ShowList(force: true);
        }, 438);
        var scroll = new ScrollContainer { CustomMinimumSize = new Vector2(434, 0), SizeFlagsVertical = Control.SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        panel.AddChild(scroll);
        _list = new VBoxContainer { CustomMinimumSize = new Vector2(420, 0) };
        scroll.AddChild(_list);

        _news = new Label { CustomMinimumSize = new Vector2(760, 0), AutowrapMode = TextServer.AutowrapMode.WordSmart };
        var ticker = new PanelContainer { Position = new Vector2(12, 708), GrowVertical = Control.GrowDirection.Begin, Visible = false };
        ticker.AddChild(_news);
        _layer.AddChild(ticker);

        if (Settings.Outcome is { } outcome)
        {
            Settings.Outcome = null;
            var loot = string.Join(", ", outcome.Loot.Select(l => $"{_text.Text($"item.{l.Key}")} x{l.Value}"));
            Log(_text.Text(outcome.Won ? "base.won" : "base.lost", outcome.Score, outcome.Returned, outcome.Lost));
            if (loot.Length > 0) Log(_text.Text("base.loot", loot));
            _honours = outcome.Honours;
        }

        if (_campaign.CanPlaceBase) Log(_text.Text("globe.placeBase"));
        Hint.Show(_layer, _text, "globe", new Vector2(16, 16));
        SetSpeed(0);
    }

    private static Button Press(Container parent, string text, Action action, int width, bool enabled = true)
    {
        // No keyboard focus, so that the space bar only stops the clock.
        var button = new Button { Text = text, CustomMinimumSize = new Vector2(width, 36), Disabled = !enabled, FocusMode = Control.FocusModeEnum.None };
        button.Pressed += () => action();
        parent.AddChild(button);
        return button;
    }

    private void Leave(string scene)
    {
        Saves.Write();
        GetTree().ChangeSceneToFile(scene);
    }

    private void SetSpeed(int speed)
    {
        _speed = speed;
        _owed = 0;
        for (int i = 0; i < _speedButtons.Count; i++) _speedButtons[i].SetPressedNoSignal(i == speed);
        Saves.Write();
        ShowList(force: true);
    }

    private void Log(string line)
    {
        _log.Add(line);
        if (_log.Count > 5) _log.RemoveAt(0);
        _news.Text = string.Join("\n", _log);
        _news.GetParent<Control>().Visible = true;
    }

    public override void _Process(double delta)
    {
        if (State.Fight is not null) RunFight(delta);
        else if (_popup is null && _honours.Count > 0) ShowHonours();
        else if (_popup is null && _articles.Count > 0) ShowArticle(_articles.Dequeue());
        else if (_popup is null && _campaign.SiteReached is { } site) AskToLand(site);
        else if (_popup is null && _speed > 0) RunClock(delta);

        _clock.Text = _text.Text("globe.clock", _campaign.Date.ToString("yyyy-MM-dd"), $"{State.Minute / 60:00}:{State.Minute % 60:00}",
            Texts.Money(State.Money), State.Score)
            + (State.Lost is { } lost ? "\n" + _text.Text(lost) : State.Won ? "\n" + _text.Text("won.final") : "");
        _final.Visible = _campaign.CanAssaultCore;
        ShowList(force: false);
        Light();
        _overlay.QueueRedraw();
    }

    private void RunClock(double delta)
    {
        _owed += delta * Speeds[_speed];
        var minutes = (int)Math.Min(_owed, Speeds[_speed]);
        if (minutes <= 0) return;

        _owed -= minutes;
        var day = State.Day;
        var news = _campaign.Advance(minutes);
        foreach (var notice in news) Log(_text.Describe(notice));
        foreach (var notice in news.Where(n => n.Key == "news.researched")) _articles.Enqueue(notice.Id);
        // Something happened: stop the clock so it can be dealt with.
        if (news.Any(n => n.Key is not ("news.stalled" or "news.contactLost" or "news.arrived")))
        {
            SetSpeed(0);
            Sound.Play("alert");
        }
        else if (State.Day != day) Saves.Write();
    }

    // ---- The list of contacts and craft ----

    private void ShowList(bool force)
    {
        // Rebuilt only when something in it has changed, so that buttons can be clicked.
        var shows = string.Join(";", State.Ufos.Where(u => u.Detected).Select(u => $"{u.Number}{u.Status}"))
            + "|" + string.Join(";", State.Craft.Select(c => $"{c.Number}{c.Status}{c.Target}{c.Turnaround > 0}{c.Damage}"))
            + "|" + State.Offers.Count;
        if (!force && shows == _listShows) return;
        _listShows = shows;

        foreach (var child in _list.GetChildren())
        {
            _list.RemoveChild(child);
            child.QueueFree();
        }

        _list.AddChild(Style.Title(_text.Text("globe.contacts"), 16));
        var contacts = State.Ufos.Where(u => u.Detected).ToList();
        if (contacts.Count == 0) _list.AddChild(new Label { Text = _text.Text("globe.noContacts") });
        foreach (var ufo in contacts)
        {
            var country = _campaign.World.CountryAt(ufo.At);
            var where = country is not null ? _text.Text($"country.{country.Id}") : _text.Text(_campaign.Map.IsLand(ufo.At) ? "globe.land" : "globe.sea");
            var sighting = new HBoxContainer();
            _list.AddChild(sighting);
            sighting.AddChild(Style.Image($"craft_{ufo.Type}", 72, 44));
            sighting.AddChild(new Label
            {
                Text = _text.Text("globe.ufo", ufo.Number, _text.Text($"ufo.{ufo.Type}"), _text.Text($"ufoStatus.{ufo.Status.ToString().ToLowerInvariant()}"), where),
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
                CustomMinimumSize = new Vector2(330, 0),
                VerticalAlignment = VerticalAlignment.Center,
            });
            var row = new HBoxContainer();
            _list.AddChild(row);
            foreach (var craft in State.Craft)
            {
                if (!_campaign.CanSend(craft, ufo) || (craft.Target == ufo.Number && craft.Status == CraftStatus.Out)) continue;
                // A craft with guns goes after what flies; otherwise it takes the squad.
                var seats = _campaign.World.Craft(craft.Type).Pods == 0 || ufo.Status != UfoStatus.Flying;
                Press(row, _text.Text(seats ? "globe.sendSquad" : "globe.intercept", craft.Number, _campaign.SquadOn(craft).Count), () =>
                {
                    _campaign.Send(craft, ufo);
                    ShowList(force: true);
                }, 205);
            }
        }

        _list.AddChild(new HSeparator());
        _list.AddChild(Style.Title(_text.Text("globe.craft"), 16));
        foreach (var craft in State.Craft)
        {
            var row = new HBoxContainer();
            _list.AddChild(row);
            var status = craft.Turnaround > 0 ? _text.Text("craftStatus.turnaround")
                : _text.Text($"craftStatus.{craft.Status.ToString().ToLowerInvariant()}");
            row.AddChild(Style.Image($"craft_{craft.Type}", 72, 44));
            row.AddChild(new Label
            {
                Text = $"{_text.Text($"craft.{craft.Type}")} {craft.Number}: {status}",
                CustomMinimumSize = new Vector2(230, 32),
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
                VerticalAlignment = VerticalAlignment.Center,
            });
            var number = craft.Number;
            if (craft.Status == CraftStatus.Home && _campaign.World.Craft(craft.Type).Seats > 0)
                Press(row, _text.Text("craft.equipShort"), () =>
                {
                    BaseScreen.Load(number);
                    Leave("res://BaseScreen.tscn");
                }, 110);
            if (craft.Status == CraftStatus.Out)
                Press(row, _text.Text("globe.recall"), () => _campaign.Recall(craft), 110);
        }
    }

    // ---- Pop-ups ----

    /// <summary>Promotions and medals won in the battle just fought.</summary>
    private void ShowHonours()
    {
        var column = OpenPopup();
        column.AddChild(Style.Title(_text.Text("rank.honours"), 24));
        var scroll = new ScrollContainer { CustomMinimumSize = new Vector2(560, Math.Min(260, _honours.Count * 30)) };
        column.AddChild(scroll);
        var lines = new VBoxContainer();
        scroll.AddChild(lines);
        foreach (var h in _honours)
        {
            var row = new HBoxContainer();
            lines.AddChild(row);
            if (h.Stat.Length == 0) row.AddChild(new PurpleHeart());
            row.AddChild(new Label
            {
                Text = h.Stat.Length == 0 ? _text.Text("history.heart", h.Name)
                    : _text.Text("rank.raised", _text.Text($"history.rank{h.Rank}", h.Name), _text.Text($"stat.{h.Stat}"), h.Points),
            });
        }

        Press(column, _text.Text("research.continue"), () =>
        {
            _honours = [];
            ClosePopup();
        }, 300);
    }

    /// <summary>What has just been researched, and what it is good for.</summary>
    private void ShowArticle(string topic)
    {
        var column = OpenPopup();
        column.AddChild(new Label { Text = _text.Text("research.complete") });
        column.AddChild(_text.Article(_campaign, topic, 560));
        Press(column, _text.Text("research.continue"), ClosePopup, 300);
    }

    private VBoxContainer OpenPopup()
    {
        ClosePopup();
        var box = new PanelContainer { Position = new Vector2(140, 200), CustomMinimumSize = new Vector2(560, 220) };
        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 12);
        box.AddChild(column);
        _layer.AddChild(box);
        _popup = box;
        return column;
    }

    private void ClosePopup()
    {
        _popup?.QueueFree();
        _popup = null;
        _fightLabel = null;
        _fightNews = null;
        _holdButton = null;
        _modeButtons.Clear();
    }

    private void AskToLand(Offer site)
    {
        SetSpeed(0);
        var column = OpenPopup();
        column.AddChild(new Label
        {
            Text = _text.Text("equip.briefing", _text.Text($"mission.{site.Mission}"), _text.Text(site.Night ? "time.night" : "time.day")),
        });
        Press(column, _text.Text("globe.deploy"), () =>
        {
            Settings.Battle = GameFiles.Deploy(_campaign, site);
            if (Settings.Battle is not null) GetTree().ChangeSceneToFile("res://EquipScreen.tscn");
        }, 300, _campaign.SquadFor(site).Count > 0);
        if (site.Mission == "base_defence" && _campaign.SquadFor(site).Count == 0)
            Press(column, _text.Text("globe.overrun"), () =>
            {
                _campaign.Overrun();
                Saves.Write();
                GetTree().ReloadCurrentScene();
            }, 300);
        // The base has to be defended: there is nowhere to fall back to.
        if (site.Mission == "base_defence") return;
        Press(column, _text.Text("globe.return"), () =>
        {
            foreach (var craft in State.Craft.Where(c => c.Status == CraftStatus.Waiting)) _campaign.Recall(craft);
            ClosePopup();
        }, 300);
    }

    private void RunFight(double delta)
    {
        if (_fightLabel is null)
        {
            SetSpeed(0);
            var column = OpenPopup();
            var meeting = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
            column.AddChild(meeting);
            meeting.AddChild(Style.Image($"craft_{_campaign.FightCraft.Type}", 200, 125));
            meeting.AddChild(Style.Image($"craft_{_campaign.FightUfo.Type}", 200, 125));
            _fightLabel = new Label();
            column.AddChild(_fightLabel);
            _fightNews = new Label { CustomMinimumSize = new Vector2(540, 74) };
            column.AddChild(_fightNews);
            var modes = new HBoxContainer();
            column.AddChild(modes);
            foreach (var mode in Enum.GetValues<CombatMode>())
            {
                var button = Press(modes, _text.Text($"mode.{mode.ToString().ToLowerInvariant()}"), () =>
                {
                    if (State.Fight is not { } running) return;
                    running.Mode = mode;
                    _fightHeld = false;
                }, 108);
                button.ToggleMode = true;
                _modeButtons.Add(button);
            }

            _holdButton = Press(column, "", () => _fightHeld = !_fightHeld, 300);
            // Nothing happens until the pilot has had time to choose.
            _fightHeld = true;
            _fightClock = 0;
            _fightLog.Clear();
        }

        var step = _campaign.World.FightStepMs / 1000.0;
        if (!_fightHeld) _fightClock += delta;
        while (_fightClock >= step && State.Fight is not null)
        {
            _fightClock -= step;
            if (_campaign.FightTick() is not { } notice) continue;
            var line = _text.Describe(notice);
            Log(line);
            _fightLog.Add(line);
            if (_fightLog.Count > 3) _fightLog.RemoveAt(0);
        }

        if (State.Fight is not { } fight)
        {
            ClosePopup();
            Saves.Write();
            return;
        }

        var (craft, ufo) = (_campaign.FightCraft, _campaign.FightUfo);
        var shots = string.Join("   ", craft.Pods.Select((p, i) => $"{_text.Text($"weapon.{p}")}: {fight.Shots[i]}"));
        _fightLabel.Text = _text.Text("fight.status", _text.Text($"ufo.{ufo.Type}"), fight.Distance,
            ufo.Damage * 100 / _campaign.World.Ufo(ufo.Type).Hull, craft.Damage * 100 / _campaign.World.Craft(craft.Type).Hull,
            _text.Text($"mode.{fight.Mode.ToString().ToLowerInvariant()}")) + "\n" + shots;
        _fightNews!.Text = _fightHeld && fight.Ticks == 0 ? _text.Text("fight.choose") : string.Join("\n", _fightLog);
        _holdButton!.Text = _text.Text(_fightHeld ? "fight.go" : "fight.hold");
        for (int i = 0; i < _modeButtons.Count; i++) _modeButtons[i].SetPressedNoSignal(i == (int)fight.Mode);
    }

    // ---- The globe ----

    private static Vector3 OnGlobe(GeoPoint p)
    {
        var (lat, lon) = ((float)Mathf.DegToRad(p.Lat), (float)Mathf.DegToRad(p.Lon));
        return new Vector3(Mathf.Cos(lat) * Mathf.Sin(lon), Mathf.Sin(lat), Mathf.Cos(lat) * Mathf.Cos(lon)) * Radius;
    }

    private Mesh Globe()
    {
        var tool = new SurfaceTool();
        tool.Begin(Mesh.PrimitiveType.Triangles);
        const int rows = 60, columns = 120;
        for (int row = 0; row <= rows; row++)
            for (int column = 0; column <= columns; column++)
            {
                tool.SetUV(new Vector2((float)column / columns, (float)row / rows));
                tool.AddVertex(OnGlobe(new GeoPoint(90 - 180.0 * row / rows, 360.0 * column / columns - 180)));
            }

        for (int row = 0; row < rows; row++)
            for (int column = 0; column < columns; column++)
            {
                int a = row * (columns + 1) + column, b = a + columns + 1;
                foreach (var index in new[] { a, a + 1, b, a + 1, b + 1, b }) tool.AddIndex(index);
            }

        _surface.SetShaderParameter("relief", GD.Load<Texture2D>("res://assets/globe/relief.jpg"));
        _surface.SetShaderParameter("land", GD.Load<Texture2D>("res://assets/globe/land.png"));
        tool.SetMaterial(_surface);
        return tool.Commit();
    }

    private static MeshInstance3D Stars()
    {
        var random = new Random(5);
        var tool = new SurfaceTool();
        tool.Begin(Mesh.PrimitiveType.Points);
        for (int i = 0; i < 1400; i++)
        {
            var at = new Vector3((float)random.NextDouble() - 0.5f, (float)random.NextDouble() - 0.5f, (float)random.NextDouble() - 0.5f);
            if (at.LengthSquared() is > 0.25f or < 0.01f) continue;
            var glow = 0.3f + 0.7f * (float)random.NextDouble();
            tool.SetColor(new Color(glow, glow, glow));
            tool.AddVertex(at.Normalized() * 200);
        }

        tool.SetMaterial(new StandardMaterial3D
        {
            VertexColorUseAsAlbedo = true, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, UsePointSize = true, PointSize = 2,
        });
        return new MeshInstance3D { Mesh = tool.Commit() };
    }

    /// <summary>A thin glow round the rim of the world.</summary>
    private MeshInstance3D Air() => new()
    {
        Mesh = new SphereMesh { Radius = Radius * 1.1f, Height = Radius * 2.2f, RadialSegments = 128, Rings = 64, Material = _glow },
    };

    /// <summary>Puts day and night where the game clock says they are.</summary>
    private void Light()
    {
        var latitude = -23.44 * Math.Cos((_campaign.Date.DayOfYear + 10) * Math.PI * 2 / 365);
        var sun = OnGlobe(new GeoPoint(latitude, 180 - State.Minute / 4.0)).Normalized();
        _surface.SetShaderParameter("sun", sun);
        _glow.SetShaderParameter("sun", sun);
    }

    private void Aim()
    {
        _pitch = Mathf.Clamp(_pitch, -1.4f, 1.4f);
        _distance = Mathf.Clamp(_distance, 7.5f, 18);
        _camera.Position = new Vector3(Mathf.Cos(_pitch) * Mathf.Sin(_yaw), Mathf.Sin(_pitch), Mathf.Cos(_pitch) * Mathf.Cos(_yaw)) * _distance;
        _camera.LookAt(Vector3.Zero, Vector3.Up);
        // Keeps the globe left of the side panel at any zoom.
        _camera.HOffset = _distance * 0.14f;
    }

    /// <summary>Where a place is on screen, or null when it is round the back.</summary>
    private Vector2? OnScreen(GeoPoint p)
    {
        var at = OnGlobe(p);
        return at.Dot(_camera.GlobalPosition) > Radius * Radius ? _camera.UnprojectPosition(at) : null;
    }

    private void DrawMarkers()
    {
        var font = ThemeDB.FallbackFont;
        void Ring(GeoPoint centre, double miles, Color color)
        {
            var from = Mathf.DegToRad(centre.Lat);
            var angle = miles / 3440;
            Vector2? last = null;
            for (int i = 0; i <= 90; i++)
            {
                // The point at this distance and bearing.
                var bearing = i * Math.PI / 45;
                var lat = Math.Asin(Math.Sin(from) * Math.Cos(angle) + Math.Cos(from) * Math.Sin(angle) * Math.Cos(bearing));
                var lon = Math.Atan2(Math.Sin(bearing) * Math.Sin(angle) * Math.Cos(from), Math.Cos(angle) - Math.Sin(from) * Math.Sin(lat));
                var next = OnScreen(new GeoPoint(Mathf.RadToDeg(lat), centre.Lon + Mathf.RadToDeg(lon)));
                if (last is { } a && next is { } b) _overlay.DrawLine(a, b, color, 1.5f, true);
                last = next;
            }
        }

        foreach (var (id, radar) in _campaign.World.Radar)
            if (State.Facilities.Any(f => f.Id == id && f.DaysLeft == 0))
                Ring(_campaign.Base, radar.Range, new Color(1, 1, 1, 0.35f));

        if (OnScreen(_campaign.Base) is { } home)
        {
            _overlay.DrawRect(new Rect2(home - new Vector2(6, 6), new Vector2(12, 12)), new Color("ffd34d"));
            _overlay.DrawString(font, home + new Vector2(10, 5), _text.Text("globe.base"), fontSize: 14);
        }

        foreach (var ufo in State.Ufos.Where(u => u.Detected))
            if (OnScreen(ufo.At) is { } p)
            {
                var color = ufo.Status switch
                {
                    UfoStatus.Flying => new Color("ff5a4d"),
                    UfoStatus.Crashed => new Color("ff9d3d"),
                    UfoStatus.Landed => new Color("d07bff"),
                    UfoStatus.Base => new Color("ffffff"),
                    _ => new Color("ff2fa0"),
                };
                _overlay.DrawColoredPolygon([p + new Vector2(0, -8), p + new Vector2(8, 0), p + new Vector2(0, 8), p + new Vector2(-8, 0)], color);
                _overlay.DrawString(font, p + new Vector2(10, 5), ufo.Number.ToString(), fontSize: 14);
            }

        foreach (var craft in State.Craft.Where(c => c.Status != CraftStatus.Home))
            if (OnScreen(craft.At) is { } p)
            {
                _overlay.DrawColoredPolygon([p + new Vector2(0, -8), p + new Vector2(7, 6), p + new Vector2(-7, 6)], new Color("6dff8a"));
                _overlay.DrawString(font, p + new Vector2(-4, 20), craft.Number.ToString(), fontSize: 14);
            }
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        switch (@event)
        {
            case InputEventMouseMotion motion when (motion.ButtonMask & (MouseButtonMask.Left | MouseButtonMask.Right)) != 0:
                _dragged |= motion.Relative.Length() > 2;
                _yaw -= motion.Relative.X * 0.006f;
                _pitch += motion.Relative.Y * 0.006f;
                Aim();
                break;
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelUp }:
                _distance -= 0.8f;
                Aim();
                break;
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelDown }:
                _distance += 0.8f;
                Aim();
                break;
            case InputEventMouseButton { ButtonIndex: MouseButton.Left } click:
                if (click.Pressed) _dragged = false;
                else if (!_dragged && _campaign.CanPlaceBase && Pick(click.Position) is { } spot && _campaign.Map.IsLand(spot))
                {
                    _campaign.PlaceBase(spot);
                    Saves.Write();
                }

                break;
            case InputEventKey { Pressed: true, Echo: false, Keycode: Key.Space }:
                if (State.Fight is not null)
                {
                    _fightHeld = !_fightHeld;
                    break;
                }

                SetSpeed(_speed == 0 ? 1 : 0);
                break;
            case InputEventKey { Pressed: true, Echo: false, Keycode: Key.Escape }:
                Leave("res://TitleScreen.tscn");
                break;
        }
    }

    /// <summary>The place on the globe under the mouse.</summary>
    private GeoPoint? Pick(Vector2 mouse)
    {
        var from = _camera.ProjectRayOrigin(mouse);
        var direction = _camera.ProjectRayNormal(mouse);
        var b = from.Dot(direction);
        var inside = b * b - (from.LengthSquared() - Radius * Radius);
        if (inside < 0) return null;
        var hit = from + direction * (-b - Mathf.Sqrt(inside));
        return new GeoPoint(Mathf.RadToDeg(Mathf.Asin(hit.Y / Radius)), Mathf.RadToDeg(Mathf.Atan2(hit.X, hit.Z)));
    }
}
